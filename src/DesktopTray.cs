using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

namespace EnvDesk;

internal sealed class DesktopTray : IDisposable
{
    readonly MainWindow window;
    readonly Action shutdown;
    readonly IActivatableLifetime? activation;
    readonly TrayIcon icon;
    readonly NativeMenuItem updateItem;
    bool exiting;
    internal NativeMenu Menu { get; }

    public DesktopTray(MainWindow window, Action shutdown)
    {
        this.window = window;
        this.shutdown = shutdown;
        var open = new Command(Show);
        updateItem = new NativeMenuItem("应用更新") { Command = new Command(() => { Show(); window.ShowUpdates(); }) };
        Menu = new NativeMenu
        {
            new NativeMenuItem("打开 EnvDesk") { Command = open },
            updateItem,
            new NativeMenuItemSeparator(),
            new NativeMenuItem("退出") { Command = new Command(Quit) }
        };
        using var image = typeof(DesktopTray).Assembly.GetManifestResourceStream("EnvDesk.ico")!;
        icon = new TrayIcon
        {
            Icon = new WindowIcon(image), ToolTipText = "EnvDesk", Menu = Menu,
            Command = open, IsVisible = true
        };
        activation = Application.Current?.TryGetFeature(typeof(IActivatableLifetime)) as IActivatableLifetime;
        if (activation != null) activation.Activated += Activated;
        window.Closing += Closing;
        window.ExitRequested += Quit;
        window.UpdateSession.Changed += UpdateLabel;
        UpdateLabel();
    }

    void UpdateLabel()
    {
        var item = window.UpdateSession.Available;
        updateItem.Header = item == null ? "应用更新" : $"发现新版本 v{item.Version}";
        icon.ToolTipText = item == null ? "EnvDesk" : $"EnvDesk · 可更新至 v{item.Version}";
    }

    void Activated(object? sender, ActivatedEventArgs args)
    {
        if (args.Kind == ActivationKind.Reopen) Show();
    }

    void Closing(object? sender, WindowClosingEventArgs args)
    {
        if (exiting || args.CloseReason is not (WindowCloseReason.WindowClosing or WindowCloseReason.Undefined)) return;
        args.Cancel = true;
        window.HideToTray();
    }

    void Show()
    {
        if (exiting) return;
        if (!window.IsVisible) window.Show();
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
    }

    void Quit()
    {
        if (exiting) return;
        exiting = true;
        shutdown();
    }

    public void Dispose()
    {
        window.Closing -= Closing;
        window.ExitRequested -= Quit;
        window.UpdateSession.Changed -= UpdateLabel;
        if (activation != null) activation.Activated -= Activated;
        icon.Dispose();
    }

    sealed class Command(Action run) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => run();
    }
}
