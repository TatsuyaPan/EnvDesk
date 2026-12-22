using EnvDesk;
using System.Text.Json;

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
