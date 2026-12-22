using System.Text.Json;
namespace EnvDesk;

internal static class ITerm
{
    public static string Launcher(string path) => Path.Combine(Path.GetDirectoryName(path)!, "..", "EnvDesk", "session.sh");
    public static byte[] Definition(string path)
    {
        var script = Path.GetFullPath(Launcher(path));
        if (script.IndexOfAny(['"', '\\', '\n', '\r']) >= 0) throw new InvalidDataException("iTerm2 启动路径包含特殊字符。");
        var profile = new Dictionary<string, string>
        {
            ["Name"] = "EnvDesk",
            ["Guid"] = "29BB0ADE-694C-4C16-BE40-22E24D9032CB",
            ["Custom Command"] = "Yes",
            ["Command"] = $"/bin/sh \"{script}\""
        };
        return JsonSerializer.SerializeToUtf8Bytes(new { Profiles = new[] { profile } }, new JsonSerializerOptions { WriteIndented = true });
    }
    public static void Check(string path)
    {
        if (File.Exists(path) && !File.ReadAllBytes(path).SequenceEqual(Definition(path)))
            throw new InvalidDataException("已有同名 iTerm2 动态配置，未覆盖。");
    }
}
