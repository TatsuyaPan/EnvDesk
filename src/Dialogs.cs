using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using System.Text;

namespace EnvDesk;

public partial class MainWindow
{
    void Notify(string text)
    {
        timer.Stop(); toast.Child = Text(text, 14, "White"); toast.IsVisible = true; timer.Start();
    }
    async Task Copy(string value)
    {
        try { if (Clipboard != null) { await Clipboard.SetTextAsync(value); Notify("已复制到剪贴板"); } }
        catch (Exception ex) { Alert(ex.Message); }
    }
    void CloseDialog()
    {
        overlay.Child = null; overlay.IsVisible = false; layout.IsEnabled = true;
    }
    void Dialog(string title, Control fields, string ok, Action? action = null, bool danger = false, double width = 510)
    {
        var top = GridOf("*,Auto");
        Place(top, Text(title, 20, Ink, true));
        Place(top, Small("close", "关闭", CloseDialog, "closeDialog"), 1);
        var warning = Note("", Red); warning.IsVisible = false;
        var bottom = H(10); bottom.HorizontalAlignment = HorizontalAlignment.Right;
        if (action != null) bottom.Children.Add(ActionButton("取消", CloseDialog));
        var submit = ActionButton(ok, () =>
        {
            try { action?.Invoke(); CloseDialog(); }
            catch (Exception e) { warning.Text = e.Message; warning.IsVisible = true; }
        }, null, true, "confirm");
        if (danger) submit.Classes.Add("danger");
        bottom.Children.Add(submit);
        var scroll = new ScrollViewer { Content = Stack(18, top, fields, warning, bottom), MaxHeight = Math.Max(380, Bounds.Height - 110) };
        var card = Box(scroll, Surface, 16, new(27, 23, 27, 26)); card.Width = width;
        card.VerticalAlignment = VerticalAlignment.Center; card.HorizontalAlignment = HorizontalAlignment.Center;
        overlay.Child = card; overlay.IsVisible = true; layout.IsEnabled = false;
        submit.Focus();
    }
    void Alert(string message) => Dialog("无法完成操作", Note(message, Ink), "知道了");
    void Done(string message)
    {
        backup = db!.Backup;
        filter = 0; search.Text = ""; revealed.Clear(); Render(); Notify(message);
    }
    void Edit(Row? row)
    {
        var key = new TextBox { Name = "key", Text = row?.Key ?? "", Watermark = "例如 NODE_ENV", FontFamily = Mono };
        var value = new TextBox { Name = "value", Text = row?.Value ?? "", Watermark = "输入单行文本", FontFamily = Mono, TextWrapping = TextWrapping.Wrap, MaxHeight = 130 };
        bool visible = false;
        void Mask() => value.PasswordChar = Rules.Secret(key.Text ?? "") && !visible ? '●' : '\0';
        Mask();
        key.TextChanged += (_, _) => Mask();
        value.InnerRightContent = Small("eye", "显示或隐藏敏感值", () => { visible = !visible; Mask(); });
        var fields = Stack(15, Note(Label(current.Shell) + "  ·  " + Location), Stack(7, Text("变量名", 14, Ink, true), key),
            Stack(7, Text("变量值", 14, Ink, true), value));
        var hint = row?.Expression == true ? "原配置包含表达式。保存会按输入的原文覆盖，不执行变量展开。" :
            ScopeHint(current);
        fields.Children.Add(Box(Note(hint), "#F4F7FC", 8, new(13, 10)));
        Dialog(row == null ? "新增变量" : "编辑变量", fields, "保存", () =>
        {
            db!.Put(key.Text ?? "", value.Text ?? "", row?.Key);
            Done("已保存，重新打开终端后生效");
        });
        if (row == null) key.Focus(); else value.Focus();
    }
    void Remove(Row row, bool reset)
    {
        bool managed = row.Origin == Origin.Managed && !current.Native && !current.Settings;
        var note = reset ? "移除停用指令，恢复原配置或继承值。" : current.Native || current.Settings ? "删除当前配置中的这个变量。" + ScopeHint(current) :
            managed ? "移除 EnvDesk 写入的值。如果原配置或启动环境包含同名变量，将同时停用它。" :
            "保留原始配置，新增停用指令。可以从「已停用」恢复。";
        var fields = Stack(12, Note(row.Key, Ink), Note(note));
        var revert = new CheckBox { Content = "仅移除覆盖，保留原配置和继承值" };
        if (managed) fields.Children.Add(revert);
        Dialog(reset ? "恢复变量" : "删除变量", fields, reset ? "恢复" : "删除", () =>
        {
            if (reset || revert.IsChecked == true) db!.Reset(row.Key); else db!.Delete(row.Key);
            Done(reset ? "已恢复" : "已移除当前设置");
        }, !reset);
    }
    void ChooseProfile(Target[] options)
    {
        var panel = Stack(10, Note("选择要读取和写入的配置文件。登录会话与交互会话可能读取不同文件。"));
        foreach (var t in options)
        {
            var b = ActionButton(t.Section.Length > 0 ? t.Section : t.Custom ? t.Path : t.Shell == Shell.WindowsTerminal ? "默认配置 · " + t.Path : Path.GetFileName(t.Path), () => { CloseDialog(); Load(t); }, "file", t == current);
            b.HorizontalAlignment = HorizontalAlignment.Stretch; ToolTip.SetTip(b, t.Path); panel.Children.Add(b);
        }
        if (current.Script) panel.Children.Add(ActionButton("自定义路径", Custom, "add"));
        if (current.Custom) panel.Children.Add(ActionButton("从列表移除，不删除文件", () =>
        {
            try { Catalog.Pin(backups, current, true); targets = targets.Where(t => t != current).ToArray(); CloseDialog(); Load(targets.First(t => t.Shell == current.Shell)); } catch (Exception e) { Alert(e.Message); }
        }, "delete"));
        if (current.Shell == Shell.Wsl) panel.Children.Add(ActionButton("重新检测 WSL", ScanWsl, "refresh"));
        Dialog("切换配置文件", panel, "关闭");
    }
    void Help()
    {
        var info = Stack(11, Text("当前写入位置", 14, Ink, true), Note(current.Path), Note(ScopeHint(current)), Note("实心圆表示检测到程序或配置，空心圆表示可预先配置。点击左上角月亮或太阳切换外观。"),
            Text("变量从哪里来", 14, Ink, true),
            Note("「继承」是启动 EnvDesk 时的环境快照，切换终端时共享。从目标终端直接运行应用可带入该会话的变量。"),
            Note("配置文件采用静态读取。表达式显示原文，条件、引用及其他脚本不会执行。打开新终端后由 Shell 实际加载。"),
            Note(current.Registry ? "注册表环境会影响其他应用。请退出整个终端应用后重新打开，必要时注销再登录。" : "不会修改已运行的终端。若启动脚本提前退出，配置可能无法加载。请确保所选文件是终端实际读取的文件。"),
            Text("本地备份", 14, Ink, true), Note(backup ?? backups), Note("覆盖前自动保存原文件或用户变量。备份和导出均为明文，请妥善保管。"),
            Note("快捷键    ⌘ / Ctrl + F 搜索    ·    N 新增    ·    R 刷新"));
        Dialog("使用说明", info, "关闭");
    }
    static FilePickerFileType TypeFor(string ext) => new(ext.ToUpperInvariant()) { Patterns = ["*." + ext] };
    static string LocalPath(IStorageFile file)
    {
        string path = file.TryGetLocalPath() ?? throw new InvalidDataException("请选择本地文件。");
        if (!LocalFile.Local(path)) throw new InvalidDataException("不支持网络路径。");
        return path;
    }
    async Task ImportFile()
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new() { Title = "从本机导入变量", FileTypeFilter = [new("JSON / INI / .env") { Patterns = ["*.json", "*.ini", "*.env", ".env", ".env.*"] }, FilePickerFileTypes.All] });
            if (files.Count == 0) return;
            using var file = files[0];
            string path = LocalPath(file);
            if (new FileInfo(path).Length > 4 * 1024 * 1024) throw new InvalidDataException("请选择 4 MB 以内的文件。");
            var items = Exchange.Read(File.ReadAllText(path, new UTF8Encoding(false, true)), file.Name.StartsWith(".env", StringComparison.OrdinalIgnoreCase) ? "env" : Path.GetExtension(path).TrimStart('.').ToLowerInvariant(), current.Comparer == StringComparer.OrdinalIgnoreCase);
            int existing = items.Keys.Count(db!.Rows.ContainsKey);
            var summary = Stack(7);
            foreach (var k in items.Keys)
            {
                var replace = db.Rows.ContainsKey(k);
                summary.Children.Add(Text((replace ? "覆盖    " : "新增    ") + k, 13, replace ? "#AB600B" : Dim, false, true));
            }
            var skip = new CheckBox { Content = "跳过已有变量" };
            var fields = Stack(10, Note($"{file.Name} → {Label(current.Shell)}\n新增 {items.Count - existing} 项，覆盖 {existing} 项。请仅导入可信文件。" + ScopeHint(current)),
                Box(new ScrollViewer { Content = summary, MaxHeight = 185 }, "#F5F7FB", 9, new(13)), skip);
            Dialog("确认导入", fields, "导入", () =>
            {
                var chosen = items.Where(x => skip.IsChecked != true || !db.Rows.ContainsKey(x.Key)).ToDictionary();
                if (chosen.Count > 0) db.Import(chosen);
                Done($"已导入 {chosen.Count} 项");
            });
        }
        catch (Exception e) { Alert(e.Message); }
    }
    void Export()
    {
        var format = new ComboBox { ItemsSource = new[] { "JSON", "INI", ".env" }, SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        var include = new CheckBox { Content = "同时导出继承的变量" };
        var secrets = new CheckBox { Content = "包含敏感变量（明文）" };
        var count = Text("", 14, Blue, true);
        void Update() => count.Text = $"将导出 {Exchange.Select(db!.Rows.Values, include.IsChecked == true, secrets.IsChecked == true).Count} 项";
        secrets.IsCheckedChanged += (_, _) => Update();
        include.IsCheckedChanged += (_, _) => Update();
        Update();
        var fields = Stack(10, Note("导出可移植的单行变量。跳过停用项、表达式及不符合命名规则的项。"), format, include, secrets, count,
            Note("文件以明文保存在本机。敏感名称识别可能有遗漏，请妥善保管。"));
        Dialog("导出变量", fields, "选择位置", () =>
        {
            var items = Exchange.Select(db!.Rows.Values, include.IsChecked == true, secrets.IsChecked == true);
            if (items.Count == 0) throw new InvalidDataException("没有符合条件的变量。");
            _ = SaveExport(items.ToDictionary(x => x.Key, x => x.Value), format.SelectedIndex switch { 0 => "json", 1 => "ini", _ => "env" });
        });
    }
    async Task SaveExport(Dictionary<string, string> items, string ext)
    {
        await Task.Yield();
        try
        {
            using var file = await StorageProvider.SaveFilePickerAsync(new() { Title = "导出到本机", SuggestedFileName = $"EnvDesk-{current.Shell}.{ext}", DefaultExtension = ext, FileTypeChoices = [TypeFor(ext)] });
            if (file == null) return;
            var path = LocalPath(file);
            if (!path.EndsWith("." + ext, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException($"请使用 .{ext} 扩展名。");
            LocalFile.Write(path, Encoding.UTF8.GetBytes(Exchange.Write(items, ext)));
            Notify($"已导出 {items.Count} 项");
        }
        catch (Exception e) { Alert(e.Message); }
    }
}
