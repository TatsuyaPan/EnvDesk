using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace EnvDesk;

internal sealed class SecretWindow : Window
{
    readonly TextBox input = new()
    {
        PasswordChar = '●', Watermark = "在本机输入新值", IsUndoEnabled = false,
        AcceptsReturn = false
    };
    readonly TaskCompletionSource<string?> result = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public SecretWindow(string name, string shell, string path, bool overwrite)
    {
        Title = "EnvDesk · MCP 敏感变量请求";
        Width = 510;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var cancel = new Button { Name = "cancel", Content = "取消", IsCancel = true };
        var save = new Button { Name = "save", Content = overwrite ? "确认覆盖" : "确认保存", IsEnabled = false };
        save.Classes.Add("primary");
        input.TextChanged += (_, _) => save.IsEnabled = !string.IsNullOrEmpty(input.Text);
        cancel.Click += (_, _) => Close();
        save.Click += (_, _) =>
        {
            if (string.IsNullOrEmpty(input.Text)) return;
            result.TrySetResult(input.Text);
            Close();
        };
        Closed += (_, _) =>
        {
            input.Text = "";
            result.TrySetResult(null);
        };
        Opened += (_, _) => input.Focus();
        Content = new StackPanel
        {
            Margin = new Thickness(26), Spacing = 15,
            Children =
            {
                new TextBlock { Text = overwrite ? "AI 请求覆盖已有变量" : "AI 请求设置敏感变量", FontSize = 21, FontWeight = FontWeight.SemiBold },
                new TextBlock { Text = name, TextWrapping = TextWrapping.Wrap, FontSize = 17, FontWeight = FontWeight.Bold },
                new TextBlock { Text = $"{shell}  ·  {path}", TextWrapping = TextWrapping.Wrap },
                input,
                new TextBlock
                {
                    Text = "请核对请求来源和写入位置。EnvDesk 仅向 AI 返回操作状态。配置、备份和历史记录可能以明文保存该值，新进程可能继承它。",
                    TextWrapping = TextWrapping.Wrap, LineHeight = 22, Foreground = Brush.Parse("#824609")
                },
                new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 10, Children = { cancel, save } }
            }
        };
    }

    public Task<string?> Ask(CancellationToken token)
    {
        if (token.IsCancellationRequested) return Task.FromResult<string?>(null);
        var registration = token.Register(() => Dispatcher.UIThread.Post(() => { if (IsVisible) Close(); }));
        Closed += (_, _) => registration.Dispose();
        Show();
        Activate();
        return result.Task;
    }
}
