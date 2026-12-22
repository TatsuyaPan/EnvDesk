using Avalonia.Controls;
using Avalonia.Layout;

namespace EnvDesk;

public partial class MainWindow
{
    sealed class KeyChecklist
    {
        readonly string prefix;
        readonly TextBox search = new() { Watermark = "搜索变量名" };
        readonly TextBlock count = Text("", 14, Blue, true);
        readonly StackPanel list = Stack(1);
        readonly TextBlock empty = Note("没有匹配的变量");
        readonly ScrollViewer scroll;
        bool changingAll;
        public Control View { get; }
        public HashSet<string> Selected { get; }
        public Action? Changed { get; set; }

        public KeyChecklist(string prefix, StringComparer comparer, double height)
        {
            this.prefix = prefix;
            Selected = new(comparer);
            count.Name = prefix + "Count";
            search.Name = prefix + "Search";
            search.TextChanged += (_, _) => Filter();
            var bar = GridOf("*,Auto,Auto");
            Place(bar, search).Margin = new(0, 0, 14, 0);
            Place(bar, count, 1).Margin = new(0, 0, 14, 0);
            var all = Btn(Text("全选结果", 13, Blue), () => SetChecked(true), "flat", prefix + "All");
            var clear = Btn(Text("清空全部", 13, Blue), () => SetChecked(false), "flat", prefix + "Clear");
            Place(bar, H(14, all, clear), 2);
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            empty.Margin = new(0, 18);
            scroll = new ScrollViewer { Content = Stack(0, list, empty), Height = height };
            View = Stack(9, bar, Box(scroll, "#F5F7FB", 9, new(12, 6)));
        }

        public void Reset(IEnumerable<(string Key, string Detail)> rows, IEnumerable<string> selected, bool clearSearch = true)
        {
            if (clearSearch) search.Text = "";
            var initial = selected.ToHashSet(Selected.Comparer);
            Selected.Clear();
            list.Children.Clear();
            foreach (var (key, detail) in rows)
            {
                var line = GridOf("*,Auto");
                Place(line, Text(key, 13, Ink, false, true)).Margin = new(0, 0, 10, 0);
                Place(line, Text(detail, 12, Muted), 1);
                var choice = new CheckBox
                {
                    Name = prefix + "_" + key, Tag = key, Content = line, IsChecked = initial.Contains(key),
                    HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Margin = new(0, 0, 12, 0)
                };
                ToolTip.SetTip(choice, key);
                if (choice.IsChecked == true) Selected.Add(key);
                choice.IsCheckedChanged += (_, _) =>
                {
                    if (choice.IsChecked == true) Selected.Add(key); else Selected.Remove(key);
                    if (!changingAll) Update();
                };
                list.Children.Add(choice);
            }
            Filter();
            Update();
        }

        void Update()
        {
            UpdateCount();
            Changed?.Invoke();
        }

        void UpdateCount()
        {
            var query = search.Text?.Trim() ?? "";
            int hidden = query.Length == 0 ? 0 : Selected.Count(k => !k.Contains(query, StringComparison.OrdinalIgnoreCase));
            count.Text = $"已选 {Selected.Count} 项" + (hidden > 0 ? $"（含隐藏 {hidden} 项）" : "");
        }

        void Filter()
        {
            string query = search.Text?.Trim() ?? "";
            foreach (var box in list.Children)
                box.IsVisible = ((string)box.Tag!).Contains(query, StringComparison.OrdinalIgnoreCase);
            empty.IsVisible = !list.Children.Any(b => b.IsVisible);
            scroll.Offset = default;
            UpdateCount();
        }

        void SetChecked(bool value)
        {
            changingAll = true;
            try
            {
                foreach (CheckBox box in list.Children)
                    if (!value || box.IsVisible) box.IsChecked = value;
            }
            finally { changingAll = false; }
            Update();
        }
    }

    sealed class GroupPicker(VariableGroups? groups, string id, string first)
    {
        public ComboBox View { get; } = new()
        {
            Name = id, ItemsSource = (groups?.Names ?? []).Select(n => "组 · " + n).Prepend(first).ToArray(),
            SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch, IsEnabled = groups != null
        };
        public string? Name => View.SelectedIndex > 0 ? groups!.Names[View.SelectedIndex - 1] : null;
        public HashSet<string>? Keys(StringComparer comparer) => Name == null ? null : groups!.Members(Name).ToHashSet(comparer);
    }

    GroupPicker GroupFilter(string id)
    {
        try { return new GroupPicker(new VariableGroups(backups), id, "全部变量"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            return new GroupPicker(null, id, "全部变量（分组读取失败）");
        }
    }

    static string SourceLabel(Row row) => (row.Origin == Origin.Inherited ? "继承" : "已配置")
        + (Rules.Secret(row.Key) ? " · 敏感" : "");

    void ManageGroups()
    {
        if (!Ready()) return;
        try
        {
            var groups = new VariableGroups(backups);
            var picker = new GroupPicker(groups, "groupPicker", "＋ 新建变量组");
            var name = new TextBox { Name = "groupName", Watermark = "组名，例如「开发环境」", MaxLength = 60 };
            var choices = new KeyChecklist("group", StringComparer.Ordinal, Math.Clamp(Bounds.Height - 485, 145, 285));
            var available = Exchange.Select(db!.Rows.Values, true, true).ToDictionary(r => r.Key, SourceLabel);
            var remove = Small("delete", "删除变量组", () =>
            {
                if (picker.Name is not string selected) return;
                Dialog("删除变量组", Note($"删除「{selected}」？各环境中的变量都会保留。"), "删除", () =>
                {
                    groups.Delete(selected);
                    Notify("变量组已删除");
                }, true);
            }, "deleteGroup");
            var bar = GridOf("*,*,Auto");
            Place(bar, picker.View).Margin = new(0, 0, 10, 0);
            Place(bar, name, 1);
            Place(bar, remove, 2).Margin = new(8, 0, 0, 0);
            void LoadGroup()
            {
                name.Text = picker.Name ?? "";
                remove.IsEnabled = picker.Name != null;
                var members = picker.Keys(StringComparer.Ordinal) ?? [];
                // Keep members absent from this environment when editing a shared group.
                var rows = members.Union(available.Keys).OrderByDescending(members.Contains).ThenBy(k => k, StringComparer.OrdinalIgnoreCase);
                choices.Reset(rows.Select(k => (k, available.GetValueOrDefault(k, "当前环境不可用"))), members);
            }
            picker.View.SelectionChanged += (_, _) => LoadGroup();
            LoadGroup();
            var fields = Stack(12, Note("按变量名分组，可跨环境使用。一个变量可加入多个组，组内不保存变量值。"), bar, choices.View);
            Dialog("变量组", fields, "保存分组", () =>
            {
                groups.Save(picker.Name, name.Text ?? "", choices.Selected);
                Notify($"已保存变量组「{name.Text?.Trim()}」");
            }, width: 600);
        }
        catch (Exception e) { Alert(e.Message); }
    }
}
