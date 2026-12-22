using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
namespace EnvDesk;

public static class Program
{
    [STAThread]
    public static void Main(string[] args) =>
        AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
}

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var config = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") ?? Path.Combine(home, ".config");
            var zd = Environment.GetEnvironmentVariable("ZDOTDIR") ?? home;
            var docs = OperatingSystem.IsWindows() ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) : config;
            var backups = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EnvDesk", "Backups");
            var env = Environment.GetEnvironmentVariables().Cast<System.Collections.DictionaryEntry>()
                .ToDictionary(x => x.Key.ToString()!, x => x.Value!.ToString()!);
            var login = new[] { ".bash_profile", ".bash_login", ".profile" }.Select(n => Path.Combine(home, n)).FirstOrDefault(File.Exists) ?? Path.Combine(home, ".bash_profile");
            Target[] targets = OperatingSystem.IsWindows() ?
                [new(Shell.Cmd,@"HKEY_CURRENT_USER\Environment"),
                 new(Shell.PowerShell,Path.Combine(docs,"PowerShell","profile.ps1")),
                 new(Shell.PowerShell,Path.Combine(docs,"PowerShell","Microsoft.PowerShell_profile.ps1")),
                 new(Shell.WindowsPowerShell,Path.Combine(docs,"WindowsPowerShell","profile.ps1")),
                 new(Shell.WindowsPowerShell,Path.Combine(docs,"WindowsPowerShell","Microsoft.PowerShell_profile.ps1")),
                 new(Shell.GitBash,Path.Combine(home,".bashrc")),
                 new(Shell.GitBash,login)] :
                [new(Shell.Zsh,Path.Combine(zd,".zshrc")),new(Shell.Zsh,Path.Combine(zd,".zprofile")),new(Shell.Zsh,Path.Combine(zd,".zshenv")),
                 new(Shell.Bash,login),new(Shell.Bash,Path.Combine(home,".bashrc")),
                 new(Shell.Fish,Path.Combine(config,"fish","config.fish")),
                 new(Shell.PowerShell,Path.Combine(config,"powershell","profile.ps1")),new(Shell.PowerShell,Path.Combine(config,"powershell","Microsoft.PowerShell_profile.ps1"))];
            var requested = desktop.Args?.FirstOrDefault() ?? Path.GetFileName(Environment.GetEnvironmentVariable("SHELL"));
            if (requested == "pwsh") requested = "PowerShell";
            if (Enum.TryParse<Shell>(requested, true, out var shell))
                targets = targets.OrderByDescending(x => x.Shell == shell).ToArray();
            desktop.MainWindow = new MainWindow(targets, env, backups);
        }
        base.OnFrameworkInitializationCompleted();
    }
}
