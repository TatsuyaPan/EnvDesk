using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.Platform.Storage;
namespace EnvDesk;

public partial class MainWindow
{
    internal event Action? ExitRequested;
    Action? concealEditor;
    internal void HideToTray()
    {
        Hide();
        concealEditor?.Invoke();
        if (revealed.Count == 0) return;
        revealed.Clear();
        Render();
    }

    Target[] targets;
    readonly Dictionary<string, string> env;
    readonly string backups;
    readonly Grid root = GridOf("*"), layout = GridOf("225,*");
    readonly StackPanel nav = Stack(3), tabs = H(13), rows = Stack(0);
    readonly Grid heading = GridOf("*,Auto");
    readonly TextBox search = new() { Name = "search", Watermark = "搜索变量名或值", Width = 222, Height = 38 };
    readonly TextBlock total = Text("", 13, Muted);
    readonly ScrollViewer scroller = new();
    readonly Border overlay = new() { Background = Paint("#62203453"), IsVisible = false };
    readonly Border toast = new()
    {
        Background = Paint("#223451"),
        CornerRadius = new(9),
        Padding = new(18, 11),
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Bottom,
        Margin = new(0, 0, 0, 45),
        IsVisible = false
    };
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(3) };
    readonly HashSet<string> revealed = new();
    Target current;
    Workspace? db;
    int filter;
    string? error;
    string? backup;
    const string Columns = "34*,66*,104,100";
    static string Label(Shell shell) => shell switch
    {
        Shell.WindowsPowerShell => "PowerShell 5.1",
        Shell.PowerShell => "PowerShell 7",
        Shell.GitBash => "Git Bash",
        Shell.Cmd => "CMD · 用户",
        Shell.Machine => "Windows 系统",
        Shell.Msys2 => "MSYS2",
        Shell.Wsl => "WSL",
        Shell.ITerm => "iTerm2",
        Shell.WindowsTerminal => "Windows Terminal",
        Shell.VsCode => "VS Code",
        Shell.Launchctl => "launchctl",
        _ => shell.ToString()
    };
    string Location => current.Path.Replace(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "~");
    public MainWindow(Target[] targets, Dictionary<string, string> env, string backups)
    {
        this.targets = Expand(targets); this.env = env; this.backups = backups; current = targets[0];
        Title = "EnvDesk  ·  环境变量管理"; Width = 1170; Height = 790; MinWidth = 985; MinHeight = 620;
        InitTheme(); InitVisibility();
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Paint("#F5F7FB");
        Content = root; Place(root, layout); Place(root, toast); Place(root, overlay);
        timer.Tick += (_, _) => { toast.IsVisible = false; timer.Stop(); };
        var side = GridOf("*", "Auto,Auto,*,Auto,Auto");
        side.Background = Paint(Surface);
        Place(side, H(11, Box(Glyph("terminal", "White", 23), "#325FE8", 11, new(7)), Text("EnvDesk", 22, Ink, true), themeButton)).Margin = new(20, 26, 0, 24);
        var sub = GridOf("*,Auto");
        Place(sub, Text("终端配置", 12, Muted, true));
        Place(sub, Small("add", "添加本地配置文件", Custom, "custom"), 1);
        Place(side, sub, 0, 1).Margin = new(25, 0, 17, 7);
        Place(side, new ScrollViewer { Content = nav }, 0, 2).Margin = new(13, 0);
        var help = Btn(H(10, Glyph("help"), Text("使用说明", 14, Dim)), Help, "flat", "help");
        Place(side, Stack(2, showAll, H(27, help, Btn(H(5, Glyph("refresh", Muted, 15), Text("检测", 13, Muted)), Detect, "flat", "detect", "重新检测已安装的终端"))), 0, 3).Margin = new(25, 4, 0, 8);
        var local = GridOf("*,Auto");
        Place(local, H(7, Glyph("lock", "#158264", 15), Text("仅本机运行", 13, "#158264", true)));
        Place(local, Text("v1.2.1", 12, Muted), 1);
        Place(side, new Border { Child = local, BorderThickness = new(0, 1, 0, 0), BorderBrush = Paint(Line), Padding = new(0, 20), Margin = new(22, 0) }, 0, 4);
        Place(layout, new Border { Child = side, BorderThickness = new(0, 0, 1, 0), BorderBrush = Paint(Line) });
        var body = GridOf("*", "Auto,Auto,Auto,*,Auto"); Place(layout, body, 1).Margin = new(30, 28, 30, 0);
        Place(body, heading);
        var tools = GridOf("Auto,*");
        tools.Margin = new(0, 16, 0, 1);
        var actions = H(8, ActionButton("编辑 PATH", Paths, "path", false, "path"),
            ActionButton("对比与复制", Compare, "compare", false, "compare"),
            ActionButton("历史记录", History, "history", false, "history"),
            ActionButton("变量组", ManageGroups, "groups", false, "groups"));
        foreach (var b in actions.Children) b.Height = 34;
        Place(tools, actions); Place(tools, scopeInfo, 1).HorizontalAlignment = HorizontalAlignment.Right;
        Place(body, tools, 0, 1);
        var bar = GridOf("*,Auto");
        Place(body, bar, 0, 2).Margin = new(0, 18, 0, 12);
        Place(bar, tabs);
        search.InnerLeftContent = new Border { Child = Glyph("search", Muted), Margin = new(11, 0, 0, 0) };
        search.TextChanged += (_, _) => Render();
        Place(bar, search, 1);
        var table = GridOf("*", "43,*");
        var header = GridOf(Columns); header.Margin = new(20, 0, 14, 0);
        int n = 0;
        foreach (var name in new[] { "变量名", "变量值", "来源", "操作" }) Place(header, Text(name, 13, Muted, true), n++);
        Place(table, new Border { Background = Paint("#F9FAFD"), Child = header, BorderThickness = new(0, 0, 0, 1), BorderBrush = Paint(Line) });
        scroller.Content = rows;
        Place(table, scroller, 0, 1);
        Place(body, new Border { Child = table, Background = Paint(Surface), BorderBrush = Paint("#DFE5EF"), BorderThickness = new(1), CornerRadius = new(12), ClipToBounds = true }, 0, 3);
        var footer = GridOf("Auto,*,Auto"); footer.Height = 54;
        Place(footer, total);
        var status = H(6, Glyph("info", Muted, 15), Text("更改将在新开的终端会话中生效", 13, Muted));
        Place(footer, status, 1).HorizontalAlignment = HorizontalAlignment.Right;
        Place(body, footer, 0, 4);
        var exit = Btn(H(5, Glyph("power", Muted, 15), Text("退出", 13, Muted)),
            () => ExitRequested?.Invoke(), "flat", "exit", "退出 EnvDesk，停止后台运行");
        Place(footer, exit, 2).Margin = new(22, 0, 0, 0);
        KeyDown += (_, e) =>
        {
            if (overlay.IsVisible) { if (e.Key == Key.Escape) CloseDialog(); return; }
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta))
            {
                if (e.Key == Key.F) { search.Focus(); search.SelectAll(); e.Handled = true; }
                if (e.Key == Key.N && db != null) { Edit(null); e.Handled = true; }
                if (e.Key == Key.R) { Load(current); e.Handled = true; }
            }
        };
        Load(current);
    }

    readonly TextBlock scopeInfo = Text("", 12, Muted);
    void Load(Target selected)
    {
        var visible = VisibleTargets;
        if (!visible.Contains(selected)) selected = visible.FirstOrDefault() ?? targets[0];
        current = selected; filter = 0; search.Text = ""; revealed.Clear(); db = null; error = null;
        try { db = new(current, env, backups); } catch (Exception e) { error = e.Message; }
        scopeInfo.Text = ScopeText(current);
        nav.Children.Clear(); heading.Children.Clear();
        foreach (var option in visible.DistinctBy(x => x.Shell))
        {
            bool active = option.Shell == current.Shell;
            var (symbol, color) = option.Shell switch
            {
                Shell.Zsh => ("❯_", "#6358CC"),
                Shell.Bash => ("$", "#118266"),
                Shell.Fish => ("><", "#C76224"),
                Shell.GitBash => ("$", "#DA592F"),
                Shell.Nushell => ("nu", "#3C805F"),
                Shell.VsCode => ("<>", "#297EC0"),
                Shell.Cursor => ("C", "#56637A"),
                Shell.WindowsTerminal => (">_", "#424F6C"),
                Shell.ITerm => (">_", "#137D65"),
                Shell.Launchctl => ("⌘", "#5C728C"),
                Shell.Machine => ("W", "#3E71B1"),
                Shell.Wsl => ("L", "#BD5A2C"),
                Shell.Msys2 => ("M", "#3671A8"),
                Shell.Cygwin => ("C", "#318775"),
                Shell.Cmd => (">_", "#38445D"),
                _ => (">", "#2277C9")
            };
            var glyph = Text(symbol, 15, "White", true, true); glyph.HorizontalAlignment = HorizontalAlignment.Center;
            var badge = Box(glyph, color, 7, new(0)); badge.Height = badge.Width = 27;
            var name = Text(Label(option.Shell), 14, active ? Blue : Dim, true);
            var navLine = GridOf("Auto,*,Auto"); navLine.Width = 171;
            Place(navLine, badge); Place(navLine, name, 1).Margin = new(10, 0, 0, 0);
            bool found = targets.Any(t => t.Shell == option.Shell && t.Detected);
            Place(navLine, Text(found ? "●" : "○", 10, found ? "#158264" : Muted), 2);
            var button = Btn(navLine, () => Load(option), "flat", "shell_" + option.Shell, found ? "已检测到或手动添加" : "未检测到，可预先配置");
            button.HorizontalAlignment = HorizontalAlignment.Stretch; button.HorizontalContentAlignment = HorizontalAlignment.Left;
            button.Height = 43; button.Padding = new(12, 0);
            if (active) button.Background = Paint("#EAF0FF");
            nav.Children.Add(button);
        }
        if (OperatingSystem.IsWindows() && (showAll.IsChecked == true || Catalog.HasWsl()) && !targets.Any(t => t.Shell == Shell.Wsl))
            nav.Children.Add(ActionButton("检测 WSL 发行版", ScanWsl, "search", false, "wsl"));
        var title = Text(Label(current.Shell) + " 环境变量", 23, Ink, true); title.Name = "title";
        var path = Text(current.Section.Length > 0 ? current.Section : current.Shell == Shell.WindowsTerminal ? "默认配置" : Location.Length > 34 ? "…/" + System.IO.Path.GetFileName(Location) : Location, 13, Muted); path.MaxWidth = 235;
        var opts = visible.Where(x => x.Shell == current.Shell).ToArray();
        var pathLine = H(6, Glyph("file", Muted, 15), path);
        if (opts.Length > 1 || current.Custom || current.Script || current.Shell == Shell.WindowsTerminal) pathLine.Children.Add(Glyph("down", Muted, 15));
        var fileButton = Btn(pathLine, () =>
        {
            if (opts.Length > 1 || current.Custom || current.Script || current.Shell == Shell.WindowsTerminal) ChooseProfile(opts); else Help();
        }, "flat", "profile", current.Path); fileButton.Height = 23;
        var refresh = Small("refresh", "重新读取配置文件", () => Load(current), "refresh"); refresh.Height = 24;
        var titleRow = GridOf("Auto,Auto");
        Place(titleRow, title); Place(titleRow, OpenTerminal(), 1).Margin = new(12, 0, 0, 0);
        Place(heading, Stack(6, titleRow, H(6, fileButton, refresh)));
        var buttons = H(10, ActionButton("导入", () => _ = ImportFile(), "import", false, "import"), ActionButton("导出", Export, "export", false, "export"),
            ActionButton("新增变量", () => Edit(null), "add", true, "add"));
        buttons.IsEnabled = db != null;
        Place(heading, buttons, 1);
        Render();
    }

    void Render()
    {
        tabs.Children.Clear(); rows.Children.Clear(); scroller.Offset = default;
        if (db == null) { total.Text = "未读取配置"; rows.Children.Add(Note(error ?? "", Red)); return; }
        var all = db.Rows.Values.ToArray();
        bool Matches(Row row, int index) => index switch { 0 => row.Origin != Origin.Removed, 1 => row.Origin is Origin.Managed or Origin.Profile, 2 => row.Origin == Origin.Inherited, _ => row.Origin == Origin.Removed };
        var names = new[] { "全部", "已配置", "继承", "已停用" };
        for (int i = 0; i < 4; i++)
        {
            int index = i, count = all.Count(r => Matches(r, index));
            if (i == 3 && count == 0 && filter != 3) continue;
            bool active = i == filter;
            var label = H(5, Text(names[i], 14, active ? Blue : Muted, true), Text(count.ToString(), 12, active ? Blue : Muted, true));
            var holder = new Border { Child = label, Padding = new(1, 7, 1, 8), BorderBrush = Paint(active ? Blue : "Transparent"), BorderThickness = new(0, 0, 0, 2) };
            tabs.Children.Add(Btn(holder, () => { filter = index; Render(); }, "flat", "filter" + index));
        }
        string query = search.Text?.Trim() ?? "";
        var list = all.Where(r => Matches(r, filter) && (r.Key.Contains(query, StringComparison.OrdinalIgnoreCase)
            || ((!Rules.Secret(r.Key) || revealed.Contains(r.Key)) && r.Value.Contains(query, StringComparison.OrdinalIgnoreCase))))
            .OrderBy(r => r.Origin == Origin.Inherited).ThenBy(r => r.Key, StringComparer.OrdinalIgnoreCase).ToArray();
        total.Text = $"共 {list.Length} 个变量";
        if (list.Length == 0)
        {
            var empty = Stack(14, Glyph("search", "#90A2BB", 29), Text(query.Length > 0 ? "没有匹配的变量" : "此分类暂无变量", 15, Muted, true));
            empty.HorizontalAlignment = HorizontalAlignment.Center; empty.Margin = new(0, 90, 0, 0); rows.Children.Add(empty);
        }
        foreach (var item in list) rows.Children.Add(LineItem(item));
    }
    Control LineItem(Row item)
    {
        var grid = GridOf(Columns);
        var key = item.Key;
        var name = Text(key, 13, Ink, true, true); name.Margin = new(0, 0, 12, 0); ToolTip.SetTip(name, key);
        Place(grid, name);
        var val = GridOf("*,Auto"); val.Margin = new(0, 0, 17, 0);
        bool sensitive = Rules.Secret(key), masked = sensitive && !revealed.Contains(key);
        const string mask = "••••••••••••";
        string display = item.Origin == Origin.Removed ? "已停止导出" : item.Value.Length == 0 ? "(空值)" : item.Value;
        var value = Text(masked ? mask : display, 13, Dim, false, true);
        value.Name = "val_" + key;
        if (!sensitive) ToolTip.SetTip(value, Note(item.Value));
        Place(val, value); Place(grid, val, 1);
        if (sensitive && item.Origin != Origin.Removed)
        {
            var eye = Small("eye", masked ? "显示" : "隐藏", name: "reveal_" + key);
            eye.Click += (_, _) =>
            {
                bool visible = revealed.Add(key);
                if (!visible) revealed.Remove(key);
                value.Text = visible ? display : mask;
                ToolTip.SetTip(eye, visible ? "隐藏" : "显示");
            };
            Place(val, eye, 1);
        }
        var (label, color, bg) = item.Origin switch
        {
            Origin.Inherited => ("继承", "#61738C", "#F0F3F8"),
            Origin.Profile when item.Expression => ("表达式", "#AC6214", "#FFF2D9"),
            Origin.Profile => ("配置文件", "#196E63", "#E3F6F0"),
            Origin.Managed => (current.Shell == Shell.Machine ? "系统" : current.Registry ? "用户" : "已管理", Blue, "#ECF1FF"),
            _ => ("已停用", Red, "#FDEDF1")
        };
        var pill = Box(Text(label, 12, color, true), bg, 6, new(9, 4)); pill.HorizontalAlignment = HorizontalAlignment.Left; pill.VerticalAlignment = VerticalAlignment.Center;
        Place(grid, pill, 2);
        var actions = H(3);
        if (item.Origin == Origin.Removed) actions.Children.Add(ActionButton("恢复", () => Remove(item, true)));
        else
        {
            actions.Children.Add(Small("copy", "复制变量值", () => _ = Copy(item.Value), "copy_" + key));
            actions.Children.Add(Small("edit", "编辑变量", () => Edit(item), "edit_" + key));
            if (!current.Registry || item.Origin != Origin.Inherited)
                actions.Children.Add(Small("delete", "删除变量", () => Remove(item, false), "delete_" + key));
        }
        Place(grid, actions, 3);
        var line = new Border { Height = 54, Child = grid, Padding = new(20, 0, 14, 0), BorderBrush = Paint(Line), BorderThickness = new(0, 0, 0, 1) };
        line.Classes.Add("item");
        return line;
    }
}
