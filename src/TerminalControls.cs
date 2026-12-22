using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
namespace EnvDesk;

public partial class MainWindow
{
    readonly CheckBox showAll = new() { Name = "showAll", Content = "显示全部终端", FontSize = 13, Foreground = Paint(Dim) };
    string ShowFile => Path.Combine(backups, "show-all.txt");
    Target[] VisibleTargets => targets.Where(t => showAll.IsChecked == true || t.Detected || t.Custom || t.Native).ToArray();
    void InitVisibility()
    {
        bool all = false;
        try { all = File.Exists(ShowFile) && File.ReadAllText(ShowFile) == "all"; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        showAll.IsChecked = all;
        showAll.IsCheckedChanged += (_, _) =>
        {
            try
            {
                LocalFile.Write(ShowFile, System.Text.Encoding.UTF8.GetBytes(showAll.IsChecked == true ? "all" : "detected"));
            }
            catch (Exception e) { Notify("无法保存显示偏好：" + e.Message); }
            Load(current);
        };
    }
    Button OpenTerminal()
    {
        bool editor = current.Shell is Shell.VsCode or Shell.Cursor;
        var label = editor ? "打开编辑器" : current.Shell == Shell.ITerm ? "打开 iTerm2" : "打开终端";
        bool available = (current.Detected || current.Custom) && TerminalLaunch.Resolve(current.Shell) != null;
        var button = ActionButton(label, () => _ = Launch(current), "terminal", false, "launch");
        button.Height = 32; button.Padding = new(10, 0);
        button.IsEnabled = available;
        ToolTip.SetTip(button, !available ? "未找到本地程序，请安装后重新检测" : editor ? "打开编辑器后，在终端菜单中新建集成终端" : current.Shell switch
        {
            Shell.ITerm => "打开 iTerm2 后请选择 EnvDesk 动态配置",
            Shell.Machine => "打开 CMD，不自动提权",
            Shell.Launchctl => "打开 macOS 终端",
            _ => "使用默认启动方式，配置由终端自行加载"
        });
        return button;
    }
    async Task Launch(Target target)
    {
        try
        {
            await TerminalLaunch.Start(target, backups);
            Notify(target.Shell switch
            {
                Shell.ITerm => "请在 iTerm2 中选择 EnvDesk 配置",
                Shell.VsCode or Shell.Cursor => "请在编辑器的终端菜单中新建终端",
                _ => "已请求系统打开终端"
            });
        }
        catch (Exception e) { Alert(e.Message); }
    }
    static Control Supported()
    {
        var list = Note("macOS 和 Windows\nPowerShell 7、Nushell、VS Code、Cursor\n\nmacOS\nZsh、Bash、Fish、iTerm2、launchctl 登录会话\n\nWindows\nCMD 用户环境、系统环境、Windows PowerShell 5.1、Git Bash、Windows Terminal、WSL、MSYS2、Cygwin", Dim);
        list.Name = "supportList";
        return Stack(10, Text("支持的终端与环境", 15, Ink, true), Box(list, "#F5F7FB", 10, new(14)),
            Text("常用功能", 15, Ink, true),
            Note("搜索、增删改变量，按需显示敏感值。编辑 PATH 可排序、去重和检查本地目录。对比两个配置并按需复制，在历史记录中回滚。可按变量组或手动多选，批量复制或导入导出 JSON、INI 和 .env。"),
            Note("默认只显示检测到的程序、系统环境和自定义配置。勾选「显示全部终端」可预先配置本平台其他工具。点击月亮或太阳切换外观。"),
            Note("「打开终端」使用默认启动方式，不执行自定义文件。macOS Shell 在系统终端中启动。iTerm2 需选择 EnvDesk 配置。打开 VS Code 或 Cursor 后，通过终端菜单新建集成终端。"));
    }
}
