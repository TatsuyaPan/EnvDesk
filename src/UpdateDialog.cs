using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace EnvDesk;

public partial class MainWindow
{
    internal Updates UpdateSession { get; }

    Control UpdateFooter()
    {
        var mode = Text("", 12, "#158264", true);
        var label = Text("", 13, Blue, true);
        label.Name = "updateLabel";
        var button = Btn(H(5, label, Glyph("up", Blue, 14)), ShowUpdates, "flat", "updates", "应用更新与联网偏好");
        var local = GridOf("*,Auto");
        Place(local, H(6, Glyph("lock", "#158264", 14), mode));
        Place(local, button, 1);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        timer.Tick += (_, _) => _ = UpdateSession.CheckAsync(scheduled: true);
        void Refresh()
        {
            mode.Text = UpdateSession.Mode switch
            {
                UpdateMode.Manual => "手动检查", UpdateMode.Daily => "每日检查", _ => "完全离线"
            };
            label.Text = UpdateSession.Available is { } release ? $"新 v{release.Version}" : "应用更新";
            bool daily = UpdateSession.Mode == UpdateMode.Daily;
            if (daily != timer.IsEnabled) timer.IsEnabled = daily;
        }
        UpdateSession.Changed += Refresh;
        Refresh();
        Opened += (_, _) => _ = UpdateSession.CheckAsync(scheduled: true);
        Closed += (_, _) =>
        {
            timer.Stop();
            UpdateSession.Changed -= Refresh;
            UpdateSession.Dispose();
        };
        return new Border { Child = local, BorderThickness = new(0, 1, 0, 0), BorderBrush = Paint(Line),
            Padding = new(0, 10), Margin = new(22, 0) };
    }

    internal void ShowUpdates()
    {
        // A tray action must never replace an unsaved edit.
        if (overlay.IsVisible) { Notify("请先完成当前操作"); return; }
        var mode = new ComboBox
        {
            Name = "updateMode", ItemsSource = new[] { "完全离线", "手动检查", "每天自动检查" },
            SelectedIndex = (int)UpdateSession.Mode, MinWidth = 158, HorizontalAlignment = HorizontalAlignment.Right
        };
        var header = GridOf("*,Auto");
        var last = Text("", 12, Muted);
        Place(header, Stack(6, Text($"EnvDesk  v{GitHubReleases.Current}", 16, Ink, true), last));
        Place(header, mode, 1);
        var hint = Note("");
        var status = Note("", Ink);
        status.Name = "updateStatus";
        var progress = new ProgressBar { Height = 6, Foreground = Paint(Blue), Maximum = 100 };
        var package = Text("", 13, Blue, true);
        var notes = Note("", Dim);
        var details = Stack(10, package, new ScrollViewer { Content = notes, MaxHeight = 145 });
        var content = Stack(14, header, Box(hint, "#F4F7FC", 10, new(14, 10)), status, progress, details);
        var check = ActionButton("检查更新", () => _ = UpdateSession.CheckAsync(), "refresh", false, "checkUpdate");
        var cancel = ActionButton("取消请求", UpdateSession.Cancel, name: "cancelUpdate");
        var download = Btn(H(7, Glyph("import", "White"), Text("下载更新包", 14, "White", true)), null, "primary", "downloadUpdate");
        bool picking = false;
        download.Click += async (_, _) => await Download();
        async Task Download()
        {
            if (picking || UpdateSession.Busy || UpdateSession.Available is not { } selected) return;
            picking = true;
            Refresh();
            try
            {
                string? folder = await PickUpdateFolder();
                if (folder != null && selected == UpdateSession.Available) await UpdateSession.DownloadAsync(folder);
            }
            catch (Exception) { status.IsVisible = true; status.Text = "无法使用所选位置，请选择本机上的文件夹。"; }
            finally { picking = false; RefreshButtons(); }
        }
        void RefreshButtons()
        {
            check.IsEnabled = UpdateSession.Mode != UpdateMode.Offline && !picking;
            check.IsVisible = !UpdateSession.Busy;
            cancel.IsVisible = UpdateSession.Busy;
            download.IsVisible = UpdateSession.Available != null && !UpdateSession.Busy;
            download.IsEnabled = !picking;
            mode.IsEnabled = !picking;
        }
        void Refresh()
        {
            RefreshButtons();
            mode.SelectedIndex = (int)UpdateSession.Mode;
            last.Text = UpdateSession.LastCheck is { } time ? $"上次检查  {time.ToLocalTime():yyyy-MM-dd HH:mm}" : "尚未检查更新";
            hint.Text = UpdateSession.Mode switch
            {
                UpdateMode.Manual => "仅在检查或下载时连接 GitHub。更新包需手动安装。",
                UpdateMode.Daily => "运行期间每 24 小时检查一次 GitHub 正式版。侧栏和托盘会提示新版，下载需手动确认。",
                _ => "当前禁止联网。选择「手动检查」或「每天自动检查」即可从 GitHub 获取更新。不会上传环境变量。"
            };
            status.Text = UpdateSession.Status;
            status.IsVisible = UpdateSession.Status.Length > 0;
            progress.IsVisible = UpdateSession.Busy;
            progress.IsIndeterminate = UpdateSession.Busy && UpdateSession.Percent == null;
            progress.Value = UpdateSession.Percent ?? 0;
            details.IsVisible = UpdateSession.Available != null;
            if (UpdateSession.Available is { } item)
            {
                var size = item.Size < 1048576 ? $"{item.Size:N0} B" : $"{item.Size / 1048576.0:0.0} MB";
                package.Text = $"{item.Name}  ·  {size}";
                notes.Text = item.Notes;
            }
        }
        mode.SelectionChanged += (_, _) =>
        {
            if (mode.SelectedIndex < 0 || mode.SelectedIndex == (int)UpdateSession.Mode) return;
            UpdateSession.SetMode((UpdateMode)mode.SelectedIndex);
            _ = UpdateSession.CheckAsync(scheduled: true);
        };
        UpdateSession.Changed += Refresh;
        content.DetachedFromVisualTree += (_, _) => UpdateSession.Changed -= Refresh;
        Refresh();
        Dialog("应用更新", content, "关闭", width: 540, tools: H(10, cancel, check, download));
    }

    protected virtual async Task<string?> PickUpdateFolder()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new() { Title = "选择更新包的保存文件夹", AllowMultiple = false });
        if (folders.Count == 0) return null;
        using var folder = folders[0];
        return folder.TryGetLocalPath() ?? throw new InvalidDataException("请选择本地目录。");
    }
}
