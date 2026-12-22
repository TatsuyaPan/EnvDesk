using EnvDesk;
using System.Runtime.Versioning;
using System.Text.Json;

[SupportedOSPlatform("windows")]
static class WindowsRunner
{
    public static void Run(string tmp, Action<string, Action> check, bool hosted)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        check("Windows catalog", () =>
        {
            var profiles = Catalog.Discover();
            foreach (var kind in new[] { Shell.Machine, Shell.Cmd, Shell.WindowsTerminal, Shell.PowerShell, Shell.WindowsPowerShell, Shell.GitBash, Shell.Msys2, Shell.Cygwin, Shell.Nushell, Shell.VsCode, Shell.Cursor })
                if (!profiles.Any(x => x.Shell == kind)) throw new Exception("missing " + kind);
            foreach (var t in profiles.Where(t => t.Detected && t.Shell is Shell.Msys2 or Shell.Cygwin))
            {
                var bin = Path.GetDirectoryName(TerminalLaunch.Prepare(t, tmp).FileName)!;
                var relative = t.Shell == Shell.Msys2 ? @"..\.." : "..";
                var home = Path.GetFullPath(Path.Combine(bin, relative, "home", Environment.UserName));
                if (!home.Equals(Path.GetDirectoryName(t.Path), StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Profile and launcher use different installations");
            }
        });
        check("Windows PATH entries point to command subdirectories", () =>
        {
            foreach (var (exe, subdir) in new[] { ("git-bash.exe", "cmd"), ("git-bash.exe", @"mingw64\bin"),
                         ("Code.exe", "bin"), ("Cursor.exe", @"resources\app\bin") })
            {
                var root = Path.Combine(tmp, "Portable Programs", exe + "-folder");
                var bin = Directory.CreateDirectory(Path.Combine(root, subdir)).FullName;
                var file = Path.Combine(root, exe);
                File.WriteAllText(file, "");
                var path = $"relative;\\\\server\\share\\bin; \"{bin}\\\" ;";
                if (WindowsInstallations.FromPath(exe, path) != file) throw new Exception("missing " + exe);
                File.Delete(file);
                if (WindowsInstallations.FromPath(exe, path) != null) throw new Exception("stale " + exe);
            }
        });
        check("Windows distinguishes Git mintty from MSYS2 and Cygwin", () =>
        {
            var git = Path.Combine(tmp, "Git");
            var msys = Path.Combine(tmp, "msys64");
            var cygwin = Path.Combine(tmp, "cygwin64");
            foreach (var root in new[] { git, msys, cygwin })
            {
                var bin = Directory.CreateDirectory(Path.Combine(root, root == cygwin ? "bin" : @"usr\bin")).FullName;
                File.WriteAllText(Path.Combine(bin, "mintty.exe"), "");
                File.WriteAllText(Path.Combine(bin, "bash.exe"), "");
            }
            File.WriteAllText(Path.Combine(msys, "msys2_shell.cmd"), "");
            File.WriteAllText(Path.Combine(cygwin, @"bin\cygwin1.dll"), "");
            string[] roots = [git, Path.Combine(git, "usr"), msys, cygwin];
            if (WindowsInstallations.Bash(Shell.Msys2, roots).Launcher != Path.Combine(msys, @"usr\bin\mintty.exe") ||
                WindowsInstallations.Bash(Shell.Cygwin, roots).Launcher != Path.Combine(cygwin, @"bin\mintty.exe"))
                throw new Exception("wrong mintty installation");
        });
        check("Windows Terminal and editor user settings", () =>
        {
            foreach (var shell in new[] { Shell.WindowsTerminal, Shell.Cursor, Shell.VsCode })
            {
                var t = new Target(shell, Path.Combine(tmp, shell + ".json"));
                var db = new Workspace(t, new(), tmp);
                db.Put("ED_TRIAL", "literal");
                using var json = JsonDocument.Parse(File.ReadAllBytes(t.Path));
                var vars = shell == Shell.WindowsTerminal ? json.RootElement.GetProperty("profiles").GetProperty("defaults").GetProperty("environment") :
                    json.RootElement.GetProperty("terminal.integrated.env.windows");
                if (vars.GetProperty("ED_TRIAL").GetString() != "literal") throw new Exception("JSON settings");
                db.Restore(db.History()[0]);
                if (new Workspace(t, new(), tmp).Rows.ContainsKey("ED_TRIAL")) throw new Exception("rollback");
            }
        });
        if (!hosted || Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true" || Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") != "github-hosted") return;
        foreach (var shell in new[] { Shell.Cmd, Shell.Machine })
            check("Temporary registry roundtrip on disposable VM " + shell, () =>
            {
                var target = new Target(shell, "hosted-" + shell);
                var scope = shell == Shell.Machine ? EnvironmentVariableTarget.Machine : EnvironmentVariableTarget.User;
                string name = "ENVDESK_TEST_" + Guid.NewGuid().ToString("N");
                try
                {
                    var db = new Workspace(target, new(), tmp);
                    db.Put(name, "A");
                    db.Put(name, "B", name);
                    if (Environment.GetEnvironmentVariable(name, scope) != "B") throw new Exception("write failed");
                    db.Restore(db.History()[0]);
                    if (new Workspace(target, new(), tmp).Rows[name].Value != "A") throw new Exception("restore failed");
                    db.Delete(name);
                    if (Environment.GetEnvironmentVariable(name, scope) != null) throw new Exception("delete failed");
                }
                finally { Environment.SetEnvironmentVariable(name, null, scope); }
            });
    }
}
