using EnvDesk;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Runtime.CompilerServices;

int failures = 0, count = 0;
void Check(string name, Action test)
{
    count++;
    try { test(); Console.WriteLine("PASS " + name); }
    catch (Exception ex) { failures++; Console.WriteLine($"FAIL {name} {ex}"); }
}
void Equal<T>(T expected, T actual, [CallerArgumentExpression(nameof(actual))] string expr = "")
{
    if (!Equals(expected, actual)) throw new Exception($"{expr} expected [{expected}] got [{actual}]");
}
void Rejected(Action a)
{
    try { a(); } catch (InvalidDataException) { return; }
    throw new Exception("Expected rejection");
}
var tmp = Directory.CreateTempSubdirectory("envdesk-tests-").FullName;
try
{
    Directory.CreateDirectory("build");
    UpdateTests.Run(tmp, Check);
    McpTests.Run(tmp, Check);
    Check("MCP stdio protocol", () => McpHostTests.Protocol(tmp));
    Check("MCP secret window", McpHostTests.Window);
    Check("tray close, reopen, privacy and explicit exit", () => Ui.Tray(tmp));
    Check("desktop update preferences, check, download and badge", () => Ui.UpdateWorkflow(tmp));
    Check("export selected variables", () => Ui.ExportSelection(tmp));
    if (OperatingSystem.IsWindows())
    {
        WindowsRunner.Run(tmp, Check, args.Contains("--hosted-registry"));
        RegistryTests.Run(Check);
        Check("desktop workflow", () => Ui.Run(tmp));
        Check("reveal scroll", () => Ui.RevealScroll(tmp));
        Console.WriteLine($"{count} Windows checks, {failures} failures");
        return failures == 0 ? 0 : 1;
    }
    var tricky = "  中文 \\a\\b ' \" `echo BAD` $(echo BAD) $PATH # ; = % 🍀 ‘; echo BAD; ‘ ";
    var sample = new Dictionary<string, string> { ["FOO"] = tricky, ["EMPTY"] = "", ["PATH"] = "C:\\bin;D:\\lib" };
    foreach (var ext in new[] { "json", "ini" }) Check("round trip " + ext, () =>
    {
        var parsed = Exchange.Read(Exchange.Write(sample, ext), ext, false);
        foreach (var p in sample) Equal(p.Value, parsed[p.Key]);
    });
    Check("plain ini and BOM", () =>
    {
        var values = Exchange.Read("\ufeff; comment\r\n[env]\r\nX=C:\\tmp=x#;\r\nY=\r\n", "ini", false);
        Equal("C:\\tmp=x#;", values["X"]); Equal("", values["Y"]);
    });
    Check("reject ambiguous imports", () =>
    {
        Rejected(() => Exchange.Read("{\"X\":\"1\",\"X\":\"2\"}", "json", false));
        Rejected(() => Exchange.Read("{\"X\":false}", "json", false));
        Rejected(() => Exchange.Read("A=1\na=2", "ini", true));
        Rejected(() => Exchange.Read("x", "ini", false));
        Rejected(() => Exchange.Read("{", "json", false));
    });
    Check("redaction", () => { Equal(true, Rules.Secret("MY_API_KEY")); Equal(true, Rules.Secret("Github_Token")); Equal(false, Rules.Secret("PATH")); });
    Check("validate names and values", () =>
    {
        foreach (var k in new[] { "1BAD", "X\n", "X;echo", "A B", "" }) Rejected(() => Rules.Validate(k, "1"));
        foreach (var v in new[] { "a\0b", "a\nb", "a\rb" }) Rejected(() => Rules.Validate("GOOD", v));
    });
    foreach (var shell in new[] { Shell.Zsh, Shell.Bash, Shell.Fish, Shell.PowerShell })
    {
        var file = Path.Combine(tmp, shell + (shell == Shell.PowerShell ? ".ps1" : ".sh"));
        var source = shell switch { Shell.PowerShell => "$env:ORIGINAL = '中文'", Shell.Fish => "set -gx ORIGINAL '中文'", _ => "export ORIGINAL='中文'" };
        File.WriteAllText(file, "# 手写\r\n" + source + "\r\n", new UTF8Encoding(true));
        var target = new Target(shell, file);
        var inherited = new Dictionary<string, string> { { "OLD", "from-parent" } };
        Check("static parse " + shell, () =>
        {
            var db = new Workspace(target, inherited, tmp);
            Equal("中文", db.Rows["ORIGINAL"].Value); Equal(Origin.Profile, db.Rows["ORIGINAL"].Origin);
            Equal(Origin.Inherited, db.Rows["OLD"].Origin);
        });
        Check("create, change, rename, hide, reset " + shell, () =>
        {
            var db = new Workspace(target, inherited, tmp);
            db.Put("A", "b"); db.Put("A", "c", "A"); Equal("c", db.Rows["A"].Value);
            db.Put("B", tricky, "A"); Equal(false, db.Rows.ContainsKey("A"));
            db.Delete("B"); Equal(false, db.Rows.ContainsKey("B"));
            db.Delete("OLD"); Equal(Origin.Removed, db.Rows["OLD"].Origin);
            db.Reset("OLD"); Equal("from-parent", db.Rows["OLD"].Value);
            db.Put("ORIGINAL", "new", "ORIGINAL"); db.Reset("ORIGINAL"); Equal("中文", db.Rows["ORIGINAL"].Value);
            Rejected(() => db.Put("OLD", "oops"));
            db.Import(new() { { "ED_VALUE", tricky }, { "ORIGINAL", "override" } });
            db.Delete("OLD");
            var data = File.ReadAllBytes(file);
            Equal(true, data.AsSpan().StartsWith(Encoding.UTF8.Preamble));
            Equal(true, File.ReadAllText(file).StartsWith("# 手写\r\n" + source + "\r\n"));
            Equal(tricky, new Workspace(target, inherited, tmp).Rows["ED_VALUE"].Value);
        });
        Check("real shell literal and removal " + shell, () =>
        {
            var exe = shell switch { Shell.PowerShell => "pwsh", Shell.Fish => File.Exists("build/tools/fish-test") ? "fish-test" : "fish", Shell.Bash => "/bin/bash", _ => "/bin/zsh" };
            var cmd = shell switch
            {
                Shell.PowerShell => ". '" + file + "'; [Console]::Write($env:ED_VALUE+'|'+$env:ORIGINAL+'|'+$env:OLD)",
                Shell.Fish => "source '" + file + "'; printf '%s|%s|%s' \"$ED_VALUE\" \"$ORIGINAL\" \"$OLD\"",
                _ => ". '" + file + "'; printf '%s|%s|%s' \"$ED_VALUE\" \"$ORIGINAL\" \"$OLD\""
            };
            var info = new ProcessStartInfo(exe) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            info.Environment["OLD"] = "old"; info.Environment["HOME"] = tmp; info.Environment["XDG_CONFIG_HOME"] = tmp;
            info.Environment["POWERSHELL_TELEMETRY_OPTOUT"] = "1"; info.Environment["POWERSHELL_UPDATECHECK"] = "Off";
            foreach (var a in shell switch { Shell.PowerShell => new[] { "-NoProfile", "-NonInteractive", "-Command" }, Shell.Bash => new[] { "--norc", "--noprofile", "-c" }, Shell.Fish => new[] { "-N", "-c" }, _ => new[] { "-f", "-c" } }) info.ArgumentList.Add(a);
            info.ArgumentList.Add(cmd);
            using var p = Process.Start(info)!;
            var s = p.StandardOutput.ReadToEnd(); var error = p.StandardError.ReadToEnd(); p.WaitForExit();
            if (p.ExitCode != 0) throw new Exception(error);
            Equal(tricky + "|override|", s);
        });
    }
    Check("dynamic expressions are labelled, never executed", () =>
    {
        var file = Path.Combine(tmp, ".zshrc"); File.WriteAllText(file, "export PATH=\"$HOME/bin:$PATH\" # note\nexport B=$(touch " + tmp + "/oops)\n");
        var db = new Workspace(new(Shell.Zsh, file), new(), tmp);
        Equal(true, db.Rows["PATH"].Expression); Equal(true, db.Rows["B"].Expression); Equal(false, File.Exists(tmp + "/oops"));
    });
    Check("conflict protection, import atomicity and backup", () =>
    {
        var file = Path.Combine(tmp, ".bashrc"); File.WriteAllText(file, "# old");
        var db = new Workspace(new(Shell.Bash, file), new(), tmp);
        Rejected(() => db.Import(new() { { "OK", "1" }, { "BAD;", "2" } })); Equal("# old", File.ReadAllText(file));
        db.Put("FOO", "a"); Equal("# old", File.ReadAllText(db.Backup!));
        File.AppendAllText(file, "# external edit"); Rejected(() => db.Delete("FOO"));
        Equal(true, File.ReadAllText(file).EndsWith("# external edit"));
    });
    Check("malformed managed region is preserved", () =>
    {
        var file = Path.Combine(tmp, "broken"); File.WriteAllText(file, "# >>> EnvDesk >>>\nanything\n# <<< EnvDesk <<<\n");
        Rejected(() => new Workspace(new(Shell.Zsh, file), new(), tmp).Put("FOO", "1"));
    });
    Check("new file private, reloaded with case sensitivity", () =>
    {
        var file = Path.Combine(tmp, "new", "profile");
        var db = new Workspace(new(Shell.Zsh, file), new(), tmp); db.Import(new() { { "one", "x" }, { "ONE", "y" } });
        Equal(2, db.Rows.Count); if (!OperatingSystem.IsWindows()) Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file));
    });
    More.Test(tmp, Check);
    V12.Run(tmp, Check, tricky);
    RegistryTests.Run(Check);
    Check("reveal and hide preserve scroll position", () => Ui.RevealScroll(tmp));
    Check("desktop workflow", () => Ui.Run(tmp));
}
finally { Directory.Delete(tmp, true); }
Console.WriteLine($"{count} checks, {failures} failures");
return failures == 0 ? 0 : 1;
