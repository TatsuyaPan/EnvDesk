using System.Diagnostics;
using System.Text;
namespace EnvDesk;

// Resolve installed applications without starting a shell or evaluating profile contents.
public static class TerminalLaunch
{
    public static string? Resolve(Shell shell)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var system = Environment.SystemDirectory;
        string? Find(string executable, params string[] locations)
        {
            var path = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator);
            if (OperatingSystem.IsWindows()) path = path.Select(x => x.Trim().Trim('"')).ToArray();
            var dirs = locations.Concat(path);
            foreach (var dir in dirs)
            {
                if (!Path.IsPathFullyQualified(dir) || !LocalFile.Local(dir)) continue;
                string file = Path.Combine(dir, executable);
                if (!File.Exists(file)) continue;
                if (!OperatingSystem.IsWindows())
                {
                    try { if ((File.GetUnixFileMode(file) & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) == 0) continue; }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }
                }
                return file;
            }
            return null;
        }
        string? App(string name) => new[] { "/Applications", Path.Combine(home, "Applications"), "/System/Applications/Utilities" }
            .Select(dir => Path.Combine(dir, name + ".app")).FirstOrDefault(Directory.Exists);
        if (!OperatingSystem.IsWindows()) return shell switch
        {
            Shell.Zsh => Find("zsh", "/bin", "/opt/homebrew/bin", "/usr/local/bin"),
            Shell.Bash => Find("bash", "/opt/homebrew/bin", "/usr/local/bin", "/bin"),
            Shell.Fish => Find("fish", "/opt/homebrew/bin", "/usr/local/bin", "/Applications/fish.app/Contents/Resources/base"),
            Shell.PowerShell => Find("pwsh", "/usr/local/bin", "/opt/homebrew/bin", "/usr/local/microsoft/powershell/7"),
            Shell.Nushell => Find("nu", "/opt/homebrew/bin", "/usr/local/bin", Path.Combine(home, ".cargo/bin")),
            Shell.ITerm => App("iTerm") ?? App("iTerm2"),
            Shell.VsCode => App("Visual Studio Code"),
            Shell.Cursor => App("Cursor"),
            Shell.Launchctl => App("Terminal"),
            _ => null
        };
        return shell switch
        {
            Shell.Cmd or Shell.Machine => Find("cmd.exe", system),
            Shell.WindowsPowerShell => Find("powershell.exe", Path.Combine(system, @"WindowsPowerShell\v1.0")),
            Shell.PowerShell => Find("pwsh.exe", Path.Combine(programs, @"PowerShell\7")),
            Shell.GitBash => Find("git-bash.exe", Path.Combine(programs, "Git"), Path.Combine(local, @"Programs\Git"))
                ?? WindowsInstallations.Application("git-bash.exe"),
            Shell.WindowsTerminal => Find("wt.exe", Path.Combine(local, @"Microsoft\WindowsApps")),
            Shell.Wsl => Find("wsl.exe", system),
            Shell.Cygwin or Shell.Msys2 => WindowsInstallations.Bash(shell).Launcher,
            Shell.Nushell => Find("nu.exe", Path.Combine(programs, "nu"), Path.Combine(home, @".cargo\bin")),
            Shell.VsCode => Find("Code.exe", Path.Combine(local, @"Programs\Microsoft VS Code"), Path.Combine(programs, "Microsoft VS Code"))
                ?? WindowsInstallations.Application("Code.exe"),
            Shell.Cursor => Find("Cursor.exe", Path.Combine(local, @"Programs\cursor"), Path.Combine(programs, "cursor"))
                ?? WindowsInstallations.Application("Cursor.exe"),
            _ => null
        };
    }
    public static string[] WindowsArguments(Target target)
    {
        if (target.Section.Contains(';') || target.Section.Any(char.IsControl)) throw new InvalidDataException("此配置名称不能用于快捷启动，请在终端中手动选择。");
        return target.Shell switch
        {
            Shell.Wsl => ["--distribution", target.Section.Split(" · ")[0]],
            Shell.WindowsTerminal when target.Section != "" => ["-p", target.Section],
            Shell.Cygwin or Shell.Msys2 => ["/bin/bash", "--login", "-i"],
            _ => []
        };
    }
    public static ProcessStartInfo Prepare(Target t, string directory)
    {
        if (!t.Detected && !t.Custom) throw new InvalidDataException("尚未检测到这个终端。");
        var file = Resolve(t.Shell) ?? throw new InvalidDataException("找不到对应的本地程序，请安装后重新检测。");
        if (OperatingSystem.IsWindows())
        {
            var plan = new ProcessStartInfo(file) { UseShellExecute = true, WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) };
            foreach (var arg in WindowsArguments(t)) plan.ArgumentList.Add(arg);
            return plan;
        }
        var open = new ProcessStartInfo("/usr/bin/open") { UseShellExecute = false };
        if (file.EndsWith(".app", StringComparison.Ordinal)) { open.ArgumentList.Add(file); return open; }
        // Terminal opens a private .command file. Only the executable path and fixed flags go into it.
        string flags = t.Shell switch
        {
            Shell.Zsh => " -il",
            Shell.Bash when Path.GetFileName(t.Path) == ".bashrc" => " -i",
            Shell.Bash => " -il",
            Shell.Fish => " -l",
            _ => ""
        };
        string script = Path.Combine(directory, "Launchers", t.Shell + ".command");
        var literal = "'" + file.Replace("'", "'\\''") + "'";
        LocalFile.Write(script, Encoding.UTF8.GetBytes("#!/bin/sh\nexec " + literal + flags + "\n"));
        File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        open.ArgumentList.Add("-a");
        open.ArgumentList.Add("/System/Applications/Utilities/Terminal.app");
        open.ArgumentList.Add(script);
        return open;
    }
    public static async Task Start(Target t, string directory)
    {
        var plan = Prepare(t, directory);
        using var child = Process.Start(plan);
        if (!OperatingSystem.IsWindows() && child != null)
        {
            await child.WaitForExitAsync();
            if (child.ExitCode != 0) throw new IOException("系统无法打开目标程序，请确认安装位置。");
        }
    }
}
