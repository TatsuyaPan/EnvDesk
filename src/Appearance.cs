using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
namespace EnvDesk;

public partial class MainWindow
{
    const string Surface = "#FFFFFF";
    static readonly Dictionary<string, string> Night = new()
    {
        [Surface] = "#182232",
        ["#F5F7FB"] = "#101722",
        ["#F9FAFD"] = "#1D293B",
        ["#F4F7FC"] = "#223248",
        ["#DFE5EF"] = "#2E3C51",
        [Line] = "#2C3A4D",
        [Ink] = "#ECF2FD",
        [Muted] = "#A2B2CA",
        [Dim] = "#C3D0E6",
        [Blue] = "#8AABFF",
        ["#EAF0FF"] = "#263D68",
        ["#ECF1FF"] = "#233C69",
        ["#F0F3F8"] = "#29374C",
        ["#61738C"] = "#B8C7DF",
        ["#158264"] = "#55D5AB",
        ["#196E63"] = "#6ED6BD",
        ["#E3F6F0"] = "#173E3D",
        [Red] = "#FF96A2",
        ["#FDEDF1"] = "#502D3C",
        ["#AC6214"] = "#FFC978",
        ["#AB600B"] = "#FFC978",
        ["#FFF2D9"] = "#453721"
    };
    static readonly Dictionary<string, SolidColorBrush> Palette = new();
    static bool dark;
    static IBrush Paint(string color)
    {
        if (!Night.ContainsKey(color)) return Brush.Parse(color);
        if (!Palette.TryGetValue(color, out var brush))
            Palette[color] = brush = new SolidColorBrush(Color.Parse(dark ? Night[color] : color));
        return brush;
    }
    readonly Button themeButton = new();
    string Preference => Path.Combine(backups, "appearance.txt");
    void Appearance(bool useDark, bool persist)
    {
        if (persist)
        {
            try { LocalFile.Write(Preference, System.Text.Encoding.UTF8.GetBytes(useDark ? "dark" : "light")); }
            catch (Exception e) { Alert(e.Message); return; }
        }
        dark = useDark;
        RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        foreach (var (key, b) in Palette) b.Color = Color.Parse(dark ? Night[key] : key);
        themeButton.Content = Glyph(dark ? "sun" : "moon", Dim, 19);
        ToolTip.SetTip(themeButton, dark ? "切换浅色模式" : "切换深色模式");
    }
    void InitTheme()
    {
        themeButton.Name = "theme"; themeButton.Classes.Add("flat");
        themeButton.Width = 34; themeButton.Height = 34;
        themeButton.Click += (_, _) => Appearance(!dark, true);
        bool initial = false;
        try { initial = File.Exists(Preference) && File.ReadAllText(Preference) == "dark"; } catch (IOException) { } catch (UnauthorizedAccessException) { }
        Appearance(initial, false);
    }
}
