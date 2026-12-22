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
    readonly Target[] targets;
    readonly Dictionary<string, string> env;
    readonly string backups;
    readonly Grid root = GridOf("*"), layout = GridOf("218,*");
    readonly StackPanel nav = Stack(6), tabs = H(13), rows = Stack(0);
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
        Shell.Cmd => "CMD",
        _ => shell.ToString()
    };
    string Location => current.Path.Replace(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "~");
    public MainWindow(Target[] targets, Dictionary<string, string> env, string backups)
    {
        this.targets = targets; this.env = env; this.backups = backups; current = targets[0];
        Title = "EnvDesk  ·  环境变量管理"; Width = 1130; Height = 735; MinWidth = 960; MinHeight = 595;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Paint("#F5F7FB");
        Content = root; Place(root, layout); Place(root, toast); Place(root, overlay);
        timer.Tick += (_, _) => { toast.IsVisible = false; timer.Stop(); };
        var side = GridOf("*", "Auto,Auto,*,Auto,Auto");
        side.Background = Brushes.White;
        Place(side, H(11, Box(Glyph("terminal", "White", 23), Blue, 11, new(7)), Text("EnvDesk", 23, Ink, true))).Margin = new(23, 30, 0, 40);
        Place(side, Text("终端配置", 12, Muted, true), 0, 1).Margin = new(25, 0, 0, 12);
        Place(side, nav, 0, 2).Margin = new(13, 0);
        var help = Btn(H(10, Glyph("help"), Text("使用说明", 14, Dim)), Help, "flat", "help");
        Place(side, help, 0, 3).Margin = new(25, 0, 0, 12);
        var local = GridOf("*,Auto");
        Place(local, H(7, Glyph("lock", "#158264", 15), Text("仅本机运行", 13, "#158264", true)));
        Place(local, Text("v1.0", 12, Muted), 1);
        Place(side, new Border { Child = local, BorderThickness = new(0, 1, 0, 0), BorderBrush = Paint(Line), Padding = new(0, 20), Margin = new(22, 0) }, 0, 4);
        Place(layout, new Border { Child = side, BorderThickness = new(0, 0, 1, 0), BorderBrush = Paint(Line) });
        var body = GridOf("*", "Auto,Auto,*,Auto"); Place(layout, body, 1).Margin = new(30, 28, 30, 0);
        Place(body, heading);
        var bar = GridOf("*,Auto");
        Place(body, bar, 0, 1).Margin = new(0, 23, 0, 14);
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
        Place(body, new Border { Child = table, Background = Brushes.White, BorderBrush = Paint("#DFE5EF"), BorderThickness = new(1), CornerRadius = new(12), ClipToBounds = true }, 0, 2);
        var footer = GridOf("Auto,*"); footer.Height = 54;
        Place(footer, total);
        var status = H(6, Glyph("info", Muted, 15), Text("更改将在新开的终端会话中生效", 13, Muted));
        Place(footer, status, 1).HorizontalAlignment = HorizontalAlignment.Right;
        Place(body, footer, 0, 3);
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

    void Load(Target selected)
    {
        current = selected; filter = 0; search.Text = ""; revealed.Clear(); db = null; error = null;
        try { db = new(current, env, backups); } catch (Exception e) { error = e.Message; }
        nav.Children.Clear(); heading.Children.Clear();
        foreach (var option in targets.DistinctBy(x => x.Shell))
        {
            bool active = option.Shell == current.Shell;
            var (symbol, color) = option.Shell switch
            {
                Shell.Zsh => ("❯_", "#6358CC"),
                Shell.Bash => ("$", "#118266"),
                Shell.Fish => ("><", "#C76224"),
                Shell.GitBash => ("$", "#DA592F"),
                Shell.Cmd => (">_", "#38445D"),
                _ => (">", "#2277C9")
            };
            var glyph = Text(symbol, 15, "White", true, true); glyph.HorizontalAlignment = HorizontalAlignment.Center;
            var badge = Box(glyph, color, 7, new(0)); badge.Height = badge.Width = 27;
            var name = Text(Label(option.Shell), 15, active ? Blue : Dim, true);
            var button = Btn(H(12, badge, name), () => Load(option), "flat", "shell_" + option.Shell);
            button.HorizontalAlignment = HorizontalAlignment.Stretch; button.HorizontalContentAlignment = HorizontalAlignment.Left;
            button.Height = 49; button.Padding = new(12, 0);
            if (active) button.Background = Paint("#EAF0FF");
            nav.Children.Add(button);
        }
        var title = Text(Label(current.Shell) + " 环境变量", 25, Ink, true); title.Name = "title";
        var path = Text(Location.Length > 34 ? "…/" + System.IO.Path.GetFileName(Location) : Location, 13, Muted); path.MaxWidth = 235;
        var opts = targets.Where(x => x.Shell == current.Shell).ToArray();
        var pathLine = H(6, Glyph("file", Muted, 15), path);
        if (opts.Length > 1) pathLine.Children.Add(Glyph("down", Muted, 15));
        var fileButton = Btn(pathLine, () =>
        {
            if (opts.Length > 1) ChooseProfile(opts); else Help();
        }, "flat", "profile", current.Path); fileButton.Height = 23;
        var refresh = Small("refresh", "重新读取配置文件", () => Load(current), "refresh"); refresh.Height = 24;
        Place(heading, Stack(6, title, H(6, fileButton, refresh)));
        var buttons = H(10, ActionButton("导入", () => _ = ImportFile(), "import"), ActionButton("导出", Export, "export", false, "export"),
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
        var value = Text(masked ? "••••••••••••" : item.Origin == Origin.Removed ? "已停止导出" : item.Value.Length == 0 ? "(空值)" : item.Value, 13, Dim, false, true);
        value.Name = "val_" + key;
        if (!masked && !sensitive) ToolTip.SetTip(value, Note(item.Value));
        Place(val, value); Place(grid, val, 1);
        if (sensitive && item.Origin != Origin.Removed)
            Place(val, Small("eye", masked ? "显示" : "隐藏", () => { if (!revealed.Add(key)) revealed.Remove(key); Render(); }, "reveal_" + key), 1);
        var (label, color, bg) = item.Origin switch
        {
            Origin.Inherited => ("继承", "#61738C", "#F0F3F8"),
            Origin.Profile when item.Expression => ("表达式", "#AC6214", "#FFF2D9"),
            Origin.Profile => ("配置文件", "#196E63", "#E3F6F0"),
            Origin.Managed => (current.Registry ? "用户" : "已管理", Blue, "#ECF1FF"),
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
