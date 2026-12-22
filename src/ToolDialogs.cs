using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
namespace EnvDesk;

public partial class MainWindow
{
    static string ScopeText(Target t) => t.Shell switch
    {
        Shell.Machine => "系统级 · 写入需要管理员权限",
        Shell.Cmd => "用户级 · 所有终端共享",
        Shell.Launchctl => "本次登录会话 · 注销后失效",
        Shell.ITerm => "独立动态配置 · EnvDesk",
        Shell.Wsl => "WSL · Linux 用户",
        Shell.WindowsTerminal => "Windows Terminal 配置",
        Shell.VsCode or Shell.Cursor => "集成终端 · 用户设置",
        _ => t.Custom ? "自定义文件" : t.Detected ? "已检测到" : "未检测到 · 可预先配置"
    };
    static string ScopeHint(Target t) => t.Shell switch
    {
        Shell.Cmd => "写入当前 Windows 用户环境，其他应用也会继承。",
        Shell.Machine => "修改系统环境，影响所有用户。需要管理员权限，请确认值和来源。",
        Shell.Launchctl => "仅影响当前登录会话中新启动的应用。注销后设置失效。",
        Shell.ITerm => "创建独立的 EnvDesk 动态配置。请在 iTerm2 中选择该配置启动 Zsh。",
        Shell.WindowsTerminal => "仅修改所选 Windows Terminal 配置的 environment 字段。",
        Shell.VsCode or Shell.Cursor => "仅修改集成终端的用户设置，工作区设置可能覆盖。",
        _ => "保存单行字面值，不执行命令或展开 $PATH。"
    };
    static string TargetTitle(Target t) => Label(t.Shell) + "  ·  " + (t.Native ? ScopeText(t) : t.Shell == Shell.WindowsTerminal && t.Section == "" ? "默认配置" : t.Custom ? t.Path : t.Display);
    bool Ready() { if (db != null) return true; Alert(error ?? "请先选择配置。"); return false; }
    void Paths()
    {
        if (!Ready()) return;
        var key = db!.Rows.TryGetValue("PATH", out var row) ? row.Key : "PATH";
        if (row?.Expression == true) { Alert("该 PATH 包含动态表达式。为避免破坏表达式，分段编辑仅适用于字面值。可先在变量列表中编辑原值。"); return; }
        var paths = new PathList(row?.Value ?? "", current.WindowsPath);
        var entries = Stack(7);
        var counter = Text("", 13, Muted);
        var viewport = new ScrollViewer { Content = entries, MaxHeight = 305 };
        void Refresh()
        {
            entries.Children.Clear(); counter.Text = $"{paths.Entries.Count} 项 · 从上到下查找";
            for (int i = 0; i < paths.Entries.Count; i++)
            {
                int n = i;
                var field = new TextBox { Text = paths.Entries[n], Watermark = "输入目录", FontFamily = Mono, Name = "dir" + n };
                string Status(string path) => current.Shell is Shell.Wsl or Shell.Msys2 or Shell.Cygwin or Shell.GitBash ? "未检查" : paths.Status(path);
                var status = Text("", 12);
                void Sync()
                {
                    paths.Entries[n] = field.Text ?? "";
                    status.Text = Status(paths.Entries[n]);
                    status.Foreground = Paint(status.Text == "有效" ? "#158264" : status.Text == "未检查" ? Muted : Red);
                }
                Sync();
                field.TextChanging += (_, _) => { if (field.Parent != null && entries.Children.Contains((Control)field.Parent)) Sync(); };
                var grid = GridOf("26,*,69,Auto");
                Place(grid, Text($"{n + 1}", 13, Muted)); Place(grid, field, 1); Place(grid, status, 2).Margin = new(8, 0, 0, 0);
                var up = Small("up", "上移", () => { paths.Move(n, n - 1); Refresh(); }, "up" + n);
                var down = Small("down", "下移", () => { paths.Move(n, n + 1); Refresh(); }, "down" + n);
                up.IsEnabled = n > 0; down.IsEnabled = n < paths.Entries.Count - 1;
                Place(grid, H(1, up, down, Small("delete", "删除目录", () => { paths.Entries.RemoveAt(n); Refresh(); }, "remove" + n)), 3);
                entries.Children.Add(grid);
            }
        }
        Refresh();
        var add = ActionButton("添加目录", () => { paths.Entries.Add(""); Refresh(); Avalonia.Threading.Dispatcher.UIThread.Post(() => viewport.ScrollToEnd()); }, "add", false, "addDir");
        var unique = ActionButton("去重", () => { paths.Unique(); Refresh(); }, null, false, "unique");
        var fields = Stack(14, Note(TargetTitle(current) + "。" + ScopeHint(current)), H(10, add, unique, counter), viewport,
            Note("去重保留首次出现的目录。无效项仅提示，含变量的路径和其他环境中的路径不检查。"));
        Dialog("编辑 PATH", fields, "保存 PATH", () =>
        {
            if (paths.Entries.Count == 0 || paths.Entries.Any(d => string.IsNullOrWhiteSpace(d) || d.Contains(current.WindowsPath ? ';' : ':')))
                throw new InvalidDataException("每行请输入一个非空目录，不要包含路径分隔符。");
            db.Put(key, paths.Value, row?.Key); Done("PATH 已保存");
        }, false, 680);
    }
    void Compare()
    {
        if (!Ready()) return;
        var options = VisibleTargets.Where(t => t != current).ToArray();
        if (options.Length == 0) { Alert("请先添加另一个配置。"); return; }
        var group = GroupFilter("compareGroup");
        var picker = new ComboBox { ItemsSource = options.Select(TargetTitle).ToArray(), HorizontalAlignment = HorizontalAlignment.Stretch, Name = "destination" };
        var filters = GridOf("3*,2*");
        Place(filters, picker).Margin = new(0, 0, 12, 0);
        Place(filters, group.View, 1);
        var list = Stack(5);
        var info = Note("");
        var keys = new HashSet<string>();
        Workspace? target = null;
        var header = GridOf("30,160,*,*");
        Place(header, Text("变量名", 13, Muted, true), 1); Place(header, Text("当前值", 13, Muted, true), 2); Place(header, Text("目标值", 13, Muted, true), 3);
        void Draw()
        {
            list.Children.Clear(); keys.Clear(); target = null;
            if (picker.SelectedIndex < 0) return;
            var destination = options[picker.SelectedIndex];
            try
            {
                target = new Workspace(destination, env, backups);
                var changes = db!.Compare(target);
                var members = group.Keys(current.Comparer);
                if (members != null) changes.RemoveAll(d => !members.Contains(d.Key));
                info.Text = $"共 {changes.Count} 项差异。勾选后将从左向右复制并覆盖同名值。" + ScopeHint(destination);
                foreach (var d in changes)
                {
                    var g = GridOf("30,160,*,*");
                    var select = new CheckBox { Name = "select_" + d.Key, MinWidth = 25, IsEnabled = d.Left != null && !d.Left.Expression };
                    select.IsCheckedChanged += (_, _) => { if (select.IsChecked == true) keys.Add(d.Key); else keys.Remove(d.Key); };
                    if (members != null && select.IsEnabled && !Rules.Secret(d.Key) && d.Left?.Origin != Origin.Inherited)
                        select.IsChecked = true;
                    Place(g, select); var name = Text(d.Key, 13, Ink, true, true); ToolTip.SetTip(name, d.Key); Place(g, name, 1).Margin = new(0, 0, 8, 0);
                    void Cell(Row? r, int col)
                    {
                        var val = r == null ? "—" : Rules.Secret(d.Key) ? "••••••••" : r.Expression ? "表达式 · " + r.Value : r.Value == "" ? "(空值)" : r.Value;
                        var cell = Text(val, 13, r == null ? Muted : Dim, false, true);
                        Place(g, cell, col).Margin = new(0, 0, 12, 0);
                        if (!Rules.Secret(d.Key)) ToolTip.SetTip(cell, Note(val));
                    }
                    Cell(d.Left, 2); Cell(d.Right, 3); list.Children.Add(g);
                }
            }
            catch (Exception e) { info.Text = e.Message; target = null; }
        }
        picker.SelectionChanged += (_, _) => Draw();
        group.View.SelectionChanged += (_, _) => Draw();
        int initial = Array.FindIndex(options, t => t.Shell != current.Shell && !t.Native);
        picker.SelectedIndex = Math.Max(0, initial);
        var fields = Stack(12, Note("从 " + TargetTitle(current) + " 复制到"), filters, info, header,
            new ScrollViewer { Content = list, MaxHeight = 270 }, Note("按组复制时需手动勾选继承和敏感变量。敏感值会以明文写入。"));
        Dialog("对比与复制", fields, "复制选中项", () =>
        {
            if (target == null) throw new InvalidDataException("请先选择可用的目标。");
            db!.CopyTo(target, keys.ToArray()); Notify($"已复制 {keys.Count} 项到 {Label(target.Target.Shell)}");
        }, false, 760);
    }
    void History()
    {
        if (!Ready()) return;
        try
        {
            var items = db!.History();
            if (items.Count == 0) { Dialog("历史记录", Note("此配置还没有历史记录。保存一次修改后即可回滚。"), "关闭"); return; }
            var list = Stack(8);
            foreach (var r in items)
            {
                var names = string.Join("、", r.Before.Keys.Union(r.After.Keys));
                var g = GridOf("*,Auto");
                var label = Text(names, 13, Muted); ToolTip.SetTip(label, Note(names));
                Place(g, Stack(6, Text(r.Time.ToLocalTime().ToString("yyyy-MM-dd   HH:mm:ss"), 14, Ink, true, true), label)).Margin = new(0, 0, 10, 0);
                Place(g, ActionButton("回滚", () =>
                {
                    Dialog("确认回滚", Stack(12, Note(TargetTitle(current), Ink), Note($"恢复到 {r.Time.ToLocalTime():yyyy-MM-dd HH:mm:ss} 这次写入之前，撤销从该次起的所有修改。回滚本身也会留下记录。"), Note(ScopeHint(current))), "确认恢复", () =>
                    {
                        db.Restore(r); Done("已恢复历史版本");
                    }, true);
                }, "reset", false, "restore" + list.Children.Count), 1);
                list.Children.Add(Box(g, "#F5F7FB", 8, new(13, 10)));
            }
            Dialog("历史记录", Stack(12, Note("当前配置 · " + TargetTitle(current)), new ScrollViewer { Content = list, MaxHeight = 360 }, Note("按时间倒序显示，仅记录 EnvDesk 1.2 起的修改。")), "关闭", null, false, 560);
        }
        catch (Exception e) { Alert(e.Message); }
    }
    void Detect()
    {
        var list = Catalog.Discover().Concat(Catalog.Pins(backups)).Concat(targets.Where(x => x.Shell == Shell.Wsl));
        targets = Expand(list);
        Load(targets.FirstOrDefault(x => x.Path == current.Path && x.Section == current.Section) ?? targets[0]);
        Notify($"检测到 {targets.Where(t => t.Detected).DistinctBy(t => t.Shell).Count()} 种可用配置");
    }
    static Target[] Expand(IEnumerable<Target> items)
    {
        var list = new List<Target>();
        foreach (var t in items)
        {
            if (t.Shell == Shell.WindowsTerminal && t.Section.Length == 0)
            {
                try { list.AddRange(Catalog.TerminalProfiles(t)); continue; }
                catch (Exception) {/* Load displays the file error when this profile is selected. */}
            }
            list.Add(t);
        }
        return list.DistinctBy(t => (t.Shell, t.Path, t.Section)).ToArray();
    }
    void ScanWsl()
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            var wsl = Catalog.WslProfiles();
            if (wsl.Length == 0) { Alert("未找到可读的 WSL 用户目录。请先启动目标发行版，确认可访问后再检测。"); return; }
            targets = targets.Where(t => t.Shell != Shell.Wsl).Concat(wsl).ToArray(); Load(wsl[0]); ChooseProfile(wsl);
        }
        catch (Exception e) { Alert(e.Message); }
    }
    void Custom()
    {
        var kinds = VisibleTargets.Where(t => t.Script).Select(t => t.Shell).Distinct().ToList();
        if (kinds.Count == 0) { Alert("没有可用的 Shell。"); return; }
        var picker = new ComboBox { ItemsSource = kinds.Select(Label).ToList(), SelectedIndex = Math.Max(0, kinds.IndexOf(current.Shell)), HorizontalAlignment = HorizontalAlignment.Stretch };
        var path = new TextBox { Watermark = "本地配置文件的绝对路径", Name = "customPath" };
        async Task Pick()
        {
            try
            {
                var selection = await StorageProvider.OpenFilePickerAsync(new() { Title = "选择 Shell 启动文件" });
                if (selection.Count > 0) { using var f = selection[0]; path.Text = LocalPath(f); }
            }
            catch (Exception e) { Alert(e.Message); }
        }
        var line = GridOf("*,Auto");
        Place(line, path).Margin = new(0, 0, 10, 0); Place(line, ActionButton("选择文件", () => _ = Pick(), "file"), 1);
        Dialog("添加配置文件", Stack(13, Note("请选择对应的 Shell 语法。文件位置将保存在本机，首次保存变量时才会写入配置。"), picker, line), "添加", () =>
        {
            var t = new Target(kinds[picker.SelectedIndex], path.Text?.Trim() ?? "", true, "", true);
            if (!Path.IsPathFullyQualified(t.Path) || !LocalFile.Local(t.Path) || Directory.Exists(t.Path)) throw new InvalidDataException("请指定本地文件的绝对路径。");
            t = t with { Path = Path.GetFullPath(t.Path) };
            if (targets.Any(x => x.Path == t.Path)) throw new InvalidDataException("该配置已存在。");
            Catalog.Pin(backups, t); targets = [.. targets, t]; Load(t);
        });
    }
}
