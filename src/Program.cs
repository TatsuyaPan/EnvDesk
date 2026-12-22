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
            var backups = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EnvDesk", "Backups");
            var env = Environment.GetEnvironmentVariables().Cast<System.Collections.DictionaryEntry>()
                .ToDictionary(x => x.Key.ToString()!, x => x.Value!.ToString()!);
            var targets = Catalog.Discover().Concat(Catalog.Pins(backups)).DistinctBy(t => (t.Shell, t.Path)).ToArray();
            var requested = desktop.Args?.FirstOrDefault() ?? Path.GetFileName(Environment.GetEnvironmentVariable("SHELL"));
            if (requested == "nu") requested = "Nushell";
            if (requested == "pwsh") requested = "PowerShell";
            if (Enum.TryParse<Shell>(requested, true, out var shell))
                targets = targets.OrderByDescending(x => x.Shell == shell).ToArray();
            desktop.MainWindow = new MainWindow(targets, env, backups);
        }
        base.OnFrameworkInitializationCompleted();
    }
}
