using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
namespace EnvDesk;

public static class Program
{
    internal static string Backups => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EnvDesk", "Backups");

    [STAThread]
    public static int Main(string[] args) =>
        args.FirstOrDefault() == "--mcp" ? McpHost.Run(args[1..]) :
        AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
}

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var backups = Program.Backups;
            var env = Environment.GetEnvironmentVariables().Cast<System.Collections.DictionaryEntry>()
                .ToDictionary(x => x.Key.ToString()!, x => x.Value!.ToString()!);
            var targets = Catalog.Discover().Concat(Catalog.Pins(backups)).DistinctBy(t => (t.Shell, t.Path)).ToArray();
            var requested = desktop.Args?.FirstOrDefault() ?? Path.GetFileName(Environment.GetEnvironmentVariable("SHELL"));
            if (requested == "nu") requested = "Nushell";
            if (requested == "pwsh") requested = "PowerShell";
            if (Enum.TryParse<Shell>(requested, true, out var shell))
                targets = targets.OrderByDescending(x => x.Shell == shell).ToArray();
            var window = new MainWindow(targets, env, backups);
            desktop.MainWindow = window;
            if (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS())
            {
                var tray = new DesktopTray(window, () => desktop.Shutdown());
                desktop.Exit += (_, _) => tray.Dispose();
            }
            else window.ExitRequested += () => desktop.Shutdown();
        }
        base.OnFrameworkInitializationCompleted();
    }
}
