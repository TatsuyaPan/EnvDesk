using EnvDesk;
using System.Diagnostics;
using System.Text.Json;
using System.Text;
static class V12
{
    static void Assert(bool ok) { if (!ok) throw new Exception("condition not met"); }
    static void Reject(Action f) { try { f(); } catch (InvalidDataException) { return; } throw new Exception("expected rejection"); }
    public static void Run(string tmp, Action<string, Action> check, string tricky)
    {
        var root = Directory.CreateDirectory(Path.Combine(tmp, "v12")).FullName;
        Workspace Open(Target t) => new(t, new(), tmp);
        string FileAt(string name) => Path.Combine(root, name);
        check("launcher uses explicit executable, not a configuration string", () =>
        {
            var plan = TerminalLaunch.Prepare(new Target(Shell.Zsh, "/tmp/do not execute;echo BAD"), tmp);
            Assert(plan.FileName == "/usr/bin/open" && plan.ArgumentList.Contains("/System/Applications/Utilities/Terminal.app"));
            var script = plan.ArgumentList.Last(); Assert(File.ReadAllText(script).Contains("/bin/zsh") && !File.ReadAllText(script).Contains("BAD"));
            if (!OperatingSystem.IsWindows()) Assert(File.GetUnixFileMode(script) == (UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute));
            Reject(() => TerminalLaunch.Prepare(new(Shell.Cursor, "", false), tmp));
        });
        check("Windows launcher keeps profile names as single arguments", () =>
        {
            var wt = TerminalLaunch.WindowsArguments(new Target(Shell.WindowsTerminal, "settings.json", true, "Power Shell 7"));
            Assert(wt.SequenceEqual(new[] { "-p", "Power Shell 7" }));
            Assert(TerminalLaunch.WindowsArguments(Catalog.WslTargets("Ubuntu", "/home/dev")[0]).SequenceEqual(new[] { "--distribution", "Ubuntu" }));
        });
        check("dotenv quotes, comments, empty and literal references", () =>
        {
            var m = Exchange.Read("export FOO='a # b'\nX=C:\\dir\\sub # comment\nY=x#y\nZ=\nPRICE=$HOME\n", "env", false);
            Assert(m["FOO"] == "a # b" && m["X"] == @"C:\dir\sub" && m["Y"] == "x#y" && m["Z"] == "" && m["PRICE"] == "$HOME");
            Assert(Exchange.Read(Exchange.Write(new() { { "T", tricky } }, "env"), "env", false)["T"] == tricky);
            Reject(() => Exchange.Read("A='bad", "env", false));
        });
        check("PATH precedence, local validation and platform case", () =>
        {
            var p = new PathList("/bin:/tmp:/bin:/not-a-real-path-487", false);
            p.Move(1, 0); p.Unique(); Assert(p.Value == "/tmp:/bin:/not-a-real-path-487");
            Assert(p.Status("/bin") == "有效" && p.Status(p.Entries.Last()) == "不存在" && p.Status("$HOME/x") == "未检查");
            var w = new PathList(@"C:\Tools;c:\tools;D:\Tools", true); w.Unique(); Assert(w.Value == @"C:\Tools;D:\Tools");
            Assert(w.Status(@"\\server\share") == "未检查");
        });
        check("history is scoped, persistent, reversible and retains manual edits", () =>
        {
            Target a = new(Shell.Bash, FileAt("a")), b = new(Shell.Bash, FileAt("b"));
            var db = Open(a); db.Put("A", "first"); db.Import(new() { { "A", "now" }, { "B", "new" } });
            Assert(Open(b).History().Count == 0);
            File.AppendAllText(a.Path, "# manual\n");
            db = Open(a); Assert(db.History().Count == 2); db.Restore(db.History()[0]);
            Assert(db.Rows["A"].Value == "first" && !db.Rows.ContainsKey("B") && File.ReadAllText(a.Path).Contains("# manual"));
            db.Restore(db.History()[0]); Assert(db.Rows["B"].Value == "new");
            Reject(() => Open(b).Restore(db.History()[0]));
        });
        check("compare, copy, duplicate protection", () =>
        {
            var left = Open(new(Shell.Zsh, FileAt("left"))); var right = Open(new(Shell.Fish, FileAt("right")));
            left.Import(new() { { "X", tricky }, { "S", "same" }, { "A", "value" } }); right.Import(new() { { "X", "other" }, { "S", "same" }, { "B", "only" } });
            var diff = left.Compare(right); Assert(diff.Count == 3 && diff.Any(x => x.Key == "X" && x.Right!.Value == "other"));
            left.CopyTo(right, ["X", "A"]); Assert(right.Rows["X"].Value == tricky && right.Rows["B"].Value == "only");
        });
        foreach (var name in new[] { "Msys2", "Cygwin", "Wsl", "Nushell", "ITerm", "VsCode", "Cursor", "WindowsTerminal" })
            check(name + " read/write/reopen", () =>
            {
                var t = new Target(Enum.Parse<Shell>(name), FileAt(name));
                var db = Open(t); db.Put("ENV_TEST", tricky);
                Assert(Open(t).Rows["ENV_TEST"].Value == tricky);
                db.Delete("ENV_TEST"); Assert(!Open(t).Rows.ContainsKey("ENV_TEST"));
            });
        foreach (var kind in new[] { Shell.Msys2, Shell.Cygwin, Shell.Wsl })
            check(kind + " manual variable removal", () =>
            {
                var t = new Target(kind, FileAt(kind + ".bashrc"));
                File.WriteAllText(t.Path, "export MY_MANUAL='before'\n");
                var db = Open(t); db.Delete("MY_MANUAL"); Assert(Open(t).Rows["MY_MANUAL"].Origin == Origin.Removed);
            });
        check("Nushell parses raw strings and exports PATH as list", () =>
        {
            var t = new Target(Shell.Nushell, FileAt("nu-path.nu"));
            File.WriteAllText(t.Path, "$env.RAW = 'hello'\n");
            var db = Open(t); Assert(db.Rows["RAW"].Value == "hello");
            db.Put("PATH", "/one:/two"); Assert(File.ReadAllText(t.Path).Contains("split row") && Open(t).Rows["PATH"].Value == "/one:/two");
        });
        check("rollback rejects externally changed settings", () =>
        {
            var t = new Target(Shell.Cursor, FileAt("cursor-history.json"));
            var db = Open(t); db.Put("A", "first"); File.WriteAllText(t.Path, File.ReadAllText(t.Path).Replace("first", "second"));
            var other = Open(t); Reject(() => other.Restore(other.History()[0])); Assert(other.Rows["A"].Value == "second");
        });
        check("real Nushell cannot evaluate literal content", () =>
        {
            var t = new Target(Enum.Parse<Shell>("Nushell"), FileAt("config.nu"));
            var db = new Workspace(t, new() { { "OLD", "yes" } }, tmp);
            db.Put("ED_VALUE", tricky); db.Delete("OLD");
            var info = new ProcessStartInfo(File.Exists("build/tools/nu") ? Path.GetFullPath("build/tools/nu") : "nu") { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
            info.Environment.Clear(); info.Environment["HOME"] = tmp; info.Environment["PATH"] = "/usr/bin:/bin"; info.Environment["OLD"] = "yes";
            foreach (var a in new[] { "-n", "-c", $"source '{t.Path}'; print -n $env.ED_VALUE; if ('OLD' in $env) {{print 'BAD'}}" }) info.ArgumentList.Add(a);
            using var p = Process.Start(info)!; var s = p.StandardOutput.ReadToEnd(); var e = p.StandardError.ReadToEnd(); p.WaitForExit();
            if (p.ExitCode != 0 || s != tricky) throw new Exception(e + " output " + s);
        });
        check("iTerm dynamic profile uses a private launcher", () =>
        {
            var t = new Target(Enum.Parse<Shell>("ITerm"), FileAt("iTerm2/DynamicProfiles/EnvDesk.json"));
            var db = Open(t); db.Put("ED", "hello");
            var command = JsonDocument.Parse(File.ReadAllText(t.Path)).RootElement.GetProperty("Profiles")[0].GetProperty("Command").GetString()!;
            Assert(!command.Contains("hello") && command.StartsWith("/bin/sh ") && Open(t).Rows["ED"].Value == "hello");
        });
        check("VS Code preserves unrelated JSONC and detects conflicts", () =>
        {
            var t = new Target(Enum.Parse<Shell>("VsCode"), FileAt("settings.json"));
            File.WriteAllText(t.Path, "{\n// keep 中文\n\"other\":42,\"terminal.integrated.env.osx\":{\"FOO\":\"one\",\"DROP\":null,},\"tail\":true,}");
            var db = Open(t); Assert(db.Rows["FOO"].Value == "one" && db.Rows["DROP"].Origin == Origin.Removed);
            db.Put("FOO", tricky, "FOO"); Assert(File.ReadAllText(t.Path).Contains("// keep 中文") && Open(t).Rows["FOO"].Value == tricky);
            File.AppendAllText(t.Path, " "); Reject(() => db.Delete("FOO"));
        });
        check("Windows Terminal separates profiles and defaults", () =>
        {
            var t = new Target(Enum.Parse<Shell>("WindowsTerminal"), FileAt("wt.json"));
            File.WriteAllText(t.Path, "{\"profiles\":{\"list\":[{\"name\":\"dev\",\"environment\":{\"K\":\"old\"}},{\"name\":\"test\"}]}}");
            var variants = Catalog.TerminalProfiles(t); Assert(variants.Length == 3);
            Open(t).Put("A", "all"); Open(variants[2]).Put("B", "mine");
            Assert(Open(variants[1]).Rows["K"].Value == "old" && !Open(variants[1]).Rows.ContainsKey("B") && Open(t).Rows["A"].Value == "all");
        });
        check("custom paths and auto detection", () =>
        {
            var custom = new Target(Shell.Bash, FileAt("custom.sh"));
            Catalog.Pin(tmp, custom); Catalog.Pin(tmp, custom); Assert(Catalog.Pins(tmp).Single().Path == custom.Path);
            Assert(Catalog.Discover().Any(t => t.Shell == Shell.Zsh && t.Detected));
            Assert(Catalog.WslTargets("Ubuntu", "/home/lee").Any(t => t.Path == @"\\wsl.localhost\Ubuntu\home\lee\.bashrc"));
            Reject(() => Catalog.WslTargets("..", "/home/lee"));
        });
        check("launchctl session parsing excludes services", () =>
        {
            var m = LaunchEnvironment.Parse("gui/501 = {\n\tenvironment = {\n\t\tONE => a => b\n\t}\n\tservices = {\n\t\tOTHER => no\n\t}\n}");
            Assert(m.Count == 1 && m["ONE"] == "a => b");
        });
        check("launchctl read-only smoke", () => { var db = Open(new(Enum.Parse<Shell>("Launchctl"), "gui")); Assert(db.Rows.Count >= 0); });
    }
}
