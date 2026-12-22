using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
namespace EnvDesk;

public static class LaunchEnvironment
{
    [DllImport("libSystem.dylib")]
    static extern uint getuid();
    static string Run(params string[] args)
    {
        if (!OperatingSystem.IsMacOS()) throw new PlatformNotSupportedException();
        var info = new ProcessStartInfo("/bin/launchctl") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args) info.ArgumentList.Add(arg);
        using var p = Process.Start(info) ?? throw new IOException("无法启动 launchctl。");
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(5000)) { p.Kill(); throw new IOException("launchctl 响应超时。"); }
        if (p.ExitCode != 0) throw new IOException("launchctl 操作失败，检查登录会话和权限。");
        return stdout.GetAwaiter().GetResult();
    }
    public static Dictionary<string, string?> Parse(string text)
    {
        var output = new Dictionary<string, string?>(StringComparer.Ordinal);
        bool inside = false;
        foreach (string line in text.Split('\n'))
        {
            if (!inside) { inside = line.Trim() == "environment = {"; continue; }
            if (line.Trim() == "}") break;
            var m = Regex.Match(line, @"^\s*([A-Za-z_][A-Za-z0-9_]*) => (.*)$");
            if (m.Success) output[m.Groups[1].Value] = m.Groups[2].Value;
        }
        return output;
    }
    public static Dictionary<string, string?> Load() => Parse(Run("print", "gui/" + getuid()));
    public static void Save(Dictionary<string, string?> before, Dictionary<string, string?> after)
    {
        var changes = UserChanges.Plan(before, after, Load());
        UserChanges.Commit(changes, before, after, (k, v) =>
        {
            Rules.Validate(k, v ?? "");
            if (v == null) Run("unsetenv", k);
            else Run("setenv", k, v);
        });
    }
}
