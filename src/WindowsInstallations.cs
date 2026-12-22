using Microsoft.Win32;
using System.Runtime.Versioning;

namespace EnvDesk;

[SupportedOSPlatform("windows")]
internal static class WindowsInstallations
{
    static IEnumerable<string> RegisteredFiles(string executable)
    {
        bool git = executable == "git-bash.exe";
        string key = git ? @"Software\GitForWindows" : $@"Software\Microsoft\Windows\CurrentVersion\App Paths\{executable}";
        foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            string? value;
            try
            {
                using var entry = hive.OpenSubKey(key);
                value = (entry?.GetValue(git ? "InstallPath" : null) as string)?.Trim().Trim('"');
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                continue;
            }
            if (string.IsNullOrEmpty(value) || !Path.IsPathFullyQualified(value) || !LocalFile.Local(value)) continue;
            if (git) yield return Path.Combine(value, executable);
            else if (Path.GetFileName(value).Equals(executable, StringComparison.OrdinalIgnoreCase)) yield return value;
        }
    }

    // PATH often points at a command wrapper under the installation directory.
    static IEnumerable<string> Roots(string? path, params string[] suffixes)
    {
        foreach (var item in (path ?? "").Split(';'))
        {
            var dir = item.Trim().Trim('"').Replace('/', '\\').TrimEnd('\\');
            if (!Path.IsPathFullyQualified(dir)) continue;
            foreach (var suffix in suffixes)
                if (dir.EndsWith(@"\" + suffix, StringComparison.OrdinalIgnoreCase) && LocalFile.Local(dir))
                    yield return dir[..^suffix.Length];
        }
    }

    internal static string? Application(string executable) =>
        RegisteredFiles(executable).FirstOrDefault(File.Exists) ??
        FromPath(executable, Environment.GetEnvironmentVariable("PATH"));

    internal static string? FromPath(string executable, string? path)
    {
        var roots = executable switch
        {
            "git-bash.exe" => Roots(path, "cmd", @"mingw64\bin", @"usr\bin", "bin"),
            "Code.exe" => Roots(path, "bin"),
            "Cursor.exe" => Roots(path, @"resources\app\bin", "bin"),
            _ => []
        };
        return roots.Select(dir => Path.Combine(dir, executable)).FirstOrDefault(File.Exists);
    }

    static IEnumerable<string> BashRoots(Shell shell, string folder)
    {
        var path = Environment.GetEnvironmentVariable("PATH");
        var roots = shell == Shell.Msys2
            ? Roots(path, @"usr\bin", @"mingw64\bin", @"ucrt64\bin", @"clang64\bin")
            : Roots(path, "bin");
        foreach (var root in roots) yield return root;
        foreach (var drive in DriveInfo.GetDrives())
            if (drive.DriveType == DriveType.Fixed) yield return Path.Combine(drive.Name, folder);
    }

    internal static (string Root, string? Launcher) Bash(Shell shell, IEnumerable<string>? roots = null)
    {
        bool msys = shell == Shell.Msys2;
        string folder = msys ? "msys64" : "cygwin64";
        var fallback = Path.Combine(Path.GetPathRoot(Environment.SystemDirectory)!, folder);
        foreach (var root in (roots ?? BashRoots(shell, folder).Prepend(fallback)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Path.IsPathFullyQualified(root) || !LocalFile.Local(root)) continue;
            var bin = Path.Combine(root, msys ? @"usr\bin" : "bin");
            var launcher = Path.Combine(bin, "mintty.exe");
            if (!File.Exists(launcher) || !File.Exists(Path.Combine(bin, "bash.exe"))) continue;
            // Git for Windows also ships mintty and Bash, but has its own home directory.
            bool identified = msys
                ? File.Exists(Path.Combine(root, "msys2_shell.cmd")) || File.Exists(Path.Combine(root, "msys2.exe")) ||
                  File.Exists(Path.Combine(root, "mingw64.exe"))
                : File.Exists(Path.Combine(bin, "cygwin1.dll"));
            if (identified) return (root, launcher);
        }
        return (fallback, null);
    }
}
