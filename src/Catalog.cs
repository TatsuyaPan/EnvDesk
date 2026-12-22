using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using System.Runtime.Versioning;
namespace EnvDesk;

public static class Catalog
{
    static string Config(string dir) => Path.Combine(dir, "custom-profiles.json");
    public static Target[] Pins(string dir)
    {
        try { return JsonSerializer.Deserialize<Target[]>(File.ReadAllBytes(Config(dir)))?.Where(x => x.Custom && x.Script && Path.IsPathFullyQualified(x.Path) && LocalFile.Local(x.Path)).ToArray() ?? []; }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return []; }
    }
    public static void Pin(string dir, Target t, bool remove = false)
    {
        if (!t.Script || !Path.IsPathFullyQualified(t.Path) || !LocalFile.Local(t.Path)) throw new InvalidDataException("请选择本机 Shell 配置文件。");
        var items = Pins(dir).Where(x => x.Path != t.Path || x.Shell != t.Shell).ToList();
        if (!remove) items.Add(t with { Custom = true, Detected = true });
        LocalFile.Write(Config(dir), JsonSerializer.SerializeToUtf8Bytes(items));
    }
    public static Target[] WslTargets(string distro, string home)
    {
        if (!Regex.IsMatch(distro, @"\A[\w][\w .-]*\z") || !home.StartsWith('/') || home.Contains("..") || home.Contains('\\') || home.Contains(':'))
            throw new InvalidDataException("无效的 WSL 发行版名称或用户目录。");
        var path = @"\\wsl.localhost\" + distro + home.Replace('/', '\\').TrimEnd('\\');
        return new[] { ".bashrc", ".zshrc", ".profile" }.Select(name => new Target(Shell.Wsl, path + "\\" + name, true, distro + " · " + name)).ToArray();
    }
    [SupportedOSPlatform("windows")]
    public static bool HasWsl()
    {
        try
        {
            using var root = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Lxss");
            return root != null && root.SubKeyCount > 0;
        }
        catch (UnauthorizedAccessException) { return false; }
    }
    [SupportedOSPlatform("windows")]
    public static Target[] WslProfiles()
    {
        var list = new List<Target>();
        using var root = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Lxss");
        if (root == null) return [];
        foreach (var subkey in root.GetSubKeyNames())
        {
            using var entry = root.OpenSubKey(subkey);
            if (entry?.GetValue("DistributionName") is not string name || name.StartsWith("docker-desktop")) continue;
            try
            {
                var uid = entry.GetValue("DefaultUid")?.ToString();
                WslTargets(name, "/root");
                var passwd = File.ReadLines(@"\\wsl.localhost\" + name + @"\etc\passwd").Select(x => x.Split(':')).Where(x => x.Length >= 7).ToList();
                var user = passwd.FirstOrDefault(x => x[2] == uid) ?? passwd.FirstOrDefault(x => x[2] == "1000") ?? passwd.FirstOrDefault(x => x[2] == "0");
                if (user != null) list.AddRange(WslTargets(name, user[5]));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { }
        }
        return list.ToArray();
    }
    public static Target[] TerminalProfiles(Target t)
    {
        if (!File.Exists(t.Path)) return [t];
        using var doc = JsonDocument.Parse(File.ReadAllBytes(t.Path).AsMemory().TrimBom(), SettingsFile.Options);
        var list = new List<Target> { t };
        if (doc.RootElement.TryGetProperty("profiles", out var p) && p.TryGetProperty("list", out var a))
            foreach (var x in a.EnumerateArray())
            {
                var name = SettingsFile.Name(x);
                if (name.Length > 0 && !list.Any(y => y.Section == name)) list.Add(t with { Section = name });
            }
        return list.ToArray();
    }
    public static ReadOnlyMemory<byte> TrimBom(this Memory<byte> bytes) => bytes.Span.StartsWith(System.Text.Encoding.UTF8.Preamble) ? bytes[3..] : bytes;
    public static Target[] Discover()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        bool win = OperatingSystem.IsWindows();
        string support = win ? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) : Path.Combine(home, "Library/Application Support");
        string EnvOr(string name, string fallback) => Environment.GetEnvironmentVariable(name) is string s && Path.IsPathFullyQualified(s) && LocalFile.Local(s) ? s : fallback;
        string config = EnvOr("XDG_CONFIG_HOME", Path.Combine(home, ".config"));
        string zd = EnvOr("ZDOTDIR", home);
        string docs = win ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) : config;
        var targets = new List<Target>();
        void AddFiles(Shell shell, string dir, bool detected, params string[] files)
        {
            if (!LocalFile.Local(dir)) return;
            foreach (var file in files) targets.Add(new(shell, Path.Combine(dir, file), detected));
        }
        void Add(Shell shell, string dir, params string[] files) =>
            AddFiles(shell, dir, TerminalLaunch.Resolve(shell) != null, files);
        var login = new[] { ".bash_profile", ".bash_login", ".profile" }.FirstOrDefault(f => File.Exists(Path.Combine(home, f))) ?? ".bash_profile";
        if (win)
        {
            targets.Add(new(Shell.Cmd, @"HKEY_CURRENT_USER\Environment"));
            targets.Add(new(Shell.Machine, @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Session Manager\Environment"));
            Add(Shell.WindowsPowerShell, Path.Combine(docs, "WindowsPowerShell"), "profile.ps1", "Microsoft.PowerShell_profile.ps1");
            Add(Shell.GitBash, home, ".bashrc", login);
            foreach (var shell in new[] { Shell.Msys2, Shell.Cygwin })
            {
                var (root, launcher) = WindowsInstallations.Bash(shell);
                AddFiles(shell, Path.Combine(root, "home", Environment.UserName), launcher != null, ".bashrc", ".bash_profile");
            }
            Add(Shell.WindowsTerminal, local, @"Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState\settings.json");
            foreach (var f in new[] { @"Packages\Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe\LocalState\settings.json", @"Microsoft\Windows Terminal\settings.json" })
                if (File.Exists(Path.Combine(local, f))) Add(Shell.WindowsTerminal, local, f);
        }
        else
        {
            Add(Shell.Zsh, zd, ".zshrc", ".zprofile", ".zshenv");
            Add(Shell.Bash, home, login, ".bashrc");
            Add(Shell.Fish, Path.Combine(config, "fish"), "config.fish");
        }
        Add(Shell.PowerShell, Path.Combine(docs, win ? "PowerShell" : "powershell"), "profile.ps1", "Microsoft.PowerShell_profile.ps1");
        Add(Shell.Nushell, Path.Combine(!win && Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") != null ? config : support, "nushell"), "config.nu", "env.nu");
        if (!win) Add(Shell.ITerm, support, "iTerm2/DynamicProfiles/EnvDesk.json");
        foreach (var (shell, name) in new[] { (Shell.VsCode, "Code"), (Shell.Cursor, "Cursor") })
            Add(shell, Path.Combine(support, name, "User"), "settings.json");
        if (!win) targets.Add(new(Shell.Launchctl, "launchctl · GUI 登录会话"));
        return targets.ToArray();
    }
}
