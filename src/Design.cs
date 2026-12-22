using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Controls.Shapes;
namespace EnvDesk;

public partial class MainWindow : Window
{
    const string Ink = "#192740", Muted = "#697B94", Blue = "#325FE8", Line = "#E6EBF2", Dim = "#495C77", Red = "#C63748";
    static readonly FontFamily Mono = new(OperatingSystem.IsWindows() ? "Consolas" : "Menlo");


    static TextBlock Text(string text, double size = 14, string color = Ink, bool bold = false, bool mono = false)
    {
        var b = new TextBlock
        {
            Text = text,
            FontSize = size,
            Foreground = Paint(color),
            FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        if (mono) b.FontFamily = Mono;
        return b;
    }
    static TextBlock Note(string s, string color = Muted)
    {
        var b = Text(s, 14, color); b.TextWrapping = TextWrapping.Wrap; b.LineHeight = 23; return b;
    }
    static Grid GridOf(string columns, string rows = "*") => new() { ColumnDefinitions = new(columns), RowDefinitions = new(rows) };
    static T Place<T>(Grid host, T item, int col = 0, int row = 0) where T : Control
    {
        Grid.SetRow(item, row); Grid.SetColumn(item, col); host.Children.Add(item); return item;
    }
    static StackPanel Stack(double gap, params Control[] items)
    {
        var p = new StackPanel { Spacing = gap };
        foreach (var item in items) p.Children.Add(item);
        return p;
    }
    static StackPanel H(double gap, params Control[] items)
    {
        var p = Stack(gap, items); p.Orientation = Orientation.Horizontal; p.VerticalAlignment = VerticalAlignment.Center; return p;
    }
    static Border Box(Control content, string color, double radius, Thickness padding) => new()
    {
        Child = content,
        Background = Paint(color),
        CornerRadius = new CornerRadius(radius),
        Padding = padding
    };
    static Button Btn(Control content, Action? action, string style = "", string? name = null, string? tip = null)
    {
        var b = new Button { Content = content, Name = name, VerticalAlignment = VerticalAlignment.Center };
        if (style.Length > 0) b.Classes.Add(style);
        if (tip != null) ToolTip.SetTip(b, tip);
        if (action != null) b.Click += (_, _) => action();
        return b;
    }
    static Button ActionButton(string label, Action act, string? icon = null, bool primary = false, string? name = null)
    {
        string fg = primary ? "White" : Dim;
        var title = Text(label, 14, fg, true);
        return Btn(icon == null ? title : H(7, Glyph(icon, fg), title), act, primary ? "primary" : "", name);
    }
    static Button Small(string icon, string tip, Action? action = null, string? name = null, string color = Muted)
    {
        var b = Btn(Glyph(icon, color, 16), action, "flat", name, tip);
        b.Width = b.Height = 30; return b;
    }
    static Control Glyph(string id, string color = Dim, double size = 17)
    {
        var d = id switch
        {
            "power" => "M12 2V12 M6.5 5.5A9 9 0 1 0 17.5 5.5",
            "groups" => "M3 4H12L21 13L13 21L3 11Z M9 8A1 1 0 1 1 7 8A1 1 0 1 1 9 8",
            "moon" => "M20 15A9 9 0 1 1 9 4A8 8 0 0 0 20 15Z",
            "sun" => "M17 12 A5 5 0 1 1 7 12 A5 5 0 1 1 17 12 M12 2V4 M12 20V22 M2 12H4 M20 12H22 M5 5L6 6 M18 18L19 19 M5 19L6 18 M18 6L19 5",
            "path" => "M3 6H10L12 8H21V20H3Z M3 11H21",
            "compare" => "M3 8H20L16 4 M21 16H4L8 20",
            "history" => "M3 4V10H9 M3 10A9 9 0 1 1 4 17 M12 7V12L15 14",
            "up" => "M6 14L12 8L18 14",
            "add" => "M12 4V20 M4 12H20",
            "refresh" => "M21 4V10H15 M21 10A9 9 0 1 0 20 16",
            "copy" => "M10 9H19Q21 9 21 11V19Q21 21 19 21H11Q9 21 9 19V11Q9 9 10 9Z M5 15H4Q3 15 3 13V5Q3 3 5 3H13Q15 3 15 5V6",
            "edit" => "M4 16L16 4Q18 2 20 4Q22 6 20 8L8 20L3 21Z M14 6L18 10",
            "delete" => "M3 6H21 M6 6L7 21H17L18 6 M9 6V3H15V6 M10 10V17 M14 10V17",
            "search" => "M18 10.5A7.5 7.5 0 1 1 3 10.5A7.5 7.5 0 1 1 18 10.5 M16 16L21 21",
            "import" => "M12 3V15 M7 10L12 15L17 10 M4 15V20H20V15",
            "export" => "M12 15V3 M7 8L12 3L17 8 M4 15V20H20V15",
            "file" => "M5 3H14L19 8V21H5Z M14 3V9H19 M9 13H15 M9 17H13",
            "help" => "M21 12A9 9 0 1 1 3 12A9 9 0 1 1 21 12 M9 9A3 3 0 1 1 13 12Q12 12.5 12 14 M12 17V17.2",
            "lock" => "M5 10H19V21H5Z M8 10V7A4 4 0 1 1 16 7V10 M12 14V17",
            "eye" => "M2 12Q12 -3 22 12Q12 27 2 12 M15 12A3 3 0 1 1 9 12A3 3 0 1 1 15 12",
            "close" => "M6 6L18 18 M6 18L18 6",
            "down" => "M6 9L12 15L18 9",
            "reset" => "M4 4V10H10 M4 10A8 8 0 1 1 5 17",
            "info" => "M21 12A9 9 0 1 1 3 12A9 9 0 1 1 21 12 M12 11V16 M12 7.5V8",
            "terminal" => "M4 5L11 12L4 19 M13 19H21",
            _ => "M4 12L10 18L21 6"
        };
        var path = new Avalonia.Controls.Shapes.Path
        {
            Data = StreamGeometry.Parse(d),
            Stroke = Paint(color),
            StrokeThickness = id == "terminal" ? 2.6 : 1.8,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            Width = 24,
            Height = 24
        };
        return new Viewbox { Width = size, Height = size, Child = path, VerticalAlignment = VerticalAlignment.Center };
    }
}
