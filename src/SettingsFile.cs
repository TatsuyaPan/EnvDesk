using System.Text;
using System.Text.Json;
namespace EnvDesk;

// Patch only the environment object. Leave surrounding JSONC comments and formatting intact.
internal sealed class SettingsFile(Target target)
{
    public static readonly JsonDocumentOptions Options = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };
    byte[]? snapshot;
    byte[] source = [];
    int start, end;
    string[] missing = [];
    bool needsComma;
    public static string Name(JsonElement x) => x.TryGetProperty("name", out var name) ? name.GetString() ?? "" :
        x.TryGetProperty("guid", out var guid) ? guid.GetString() ?? "" : "";
    string[] Keys(JsonElement settings)
    {
        if (target.Shell != Shell.WindowsTerminal) return [OperatingSystem.IsWindows() ? "terminal.integrated.env.windows" : "terminal.integrated.env.osx"];
        if (target.Section.Length == 0) return ["profiles", "defaults", "environment"];
        var list = settings.GetProperty("profiles").GetProperty("list").EnumerateArray().ToList();
        var index = list.FindIndex(x => Name(x) == target.Section);
        if (index < 0 || list.Count(x => Name(x) == target.Section) != 1) throw new InvalidDataException("请在 Windows Terminal 中为配置指定唯一名称。");
        return ["profiles", "list", index.ToString(), "environment"];
    }
    public void Load(Dictionary<string, string?> edits)
    {
        if (new FileInfo(target.Path).LinkTarget != null) throw new InvalidDataException("请直接选择真实设置文件，不支持链接。");
        snapshot = File.Exists(target.Path) ? File.ReadAllBytes(target.Path) : null;
        source = snapshot?.AsMemory().TrimBom().ToArray() ?? "{}"u8.ToArray();
        if (string.IsNullOrWhiteSpace(Encoding.UTF8.GetString(source))) source = "{}"u8.ToArray();
        using var doc = JsonDocument.Parse(source, Options);
        var node = doc.RootElement;
        var keys = Keys(node);
        var reader = new Utf8JsonReader(source, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        reader.Read(); missing = [];
        for (int i = 0; i < keys.Length; i++)
        {
            var key = keys[i];
            if (node.ValueKind == JsonValueKind.Array && int.TryParse(key, out var idx))
            {
                node = node[idx]; reader.Read();
                for (int j = 0; j < idx; j++) { reader.Skip(); reader.Read(); }
                continue;
            }
            if (node.ValueKind != JsonValueKind.Object) throw new InvalidDataException("设置文件层级不是 JSON 对象。");
            if (node.EnumerateObject().Count(x => x.Name == key) > 1) throw new InvalidDataException("设置中存在同名配置项，请先合并。");
            if (!node.TryGetProperty(key, out var child))
            {
                start = end = (int)reader.BytesConsumed;
                missing = keys[i..]; needsComma = node.EnumerateObject().Any(); return;
            }
            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                var match = reader.ValueTextEquals(key);
                reader.Read();
                if (match) break;
                reader.Skip();
            }
            node = child;
        }
        if (node.ValueKind != JsonValueKind.Object) throw new InvalidDataException("环境变量设置必须为 JSON 对象。");
        foreach (var p in node.EnumerateObject())
            if (p.Value.ValueKind is not (JsonValueKind.Null or JsonValueKind.String) || !edits.TryAdd(p.Name, p.Value.GetString()))
                throw new InvalidDataException("变量名重复或包含非字符串值，已停止写入。");
        start = (int)reader.TokenStartIndex; reader.Skip(); end = (int)reader.BytesConsumed;
    }
    public string? Save(Dictionary<string, string?> changes, string backups)
    {
        var json = JsonSerializer.Serialize(changes, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        if (missing.Length > 0)
        {
            foreach (var key in missing.Reverse()) json = "{" + JsonSerializer.Serialize(key) + ": " + json + "}";
            json = "\n" + json[1..^1] + (needsComma ? "," : "") + "\n";
        }
        byte[] output = [.. source[..start], .. Encoding.UTF8.GetBytes(json), .. source[end..]];
        using var check = JsonDocument.Parse(output, Options);
        if (snapshot != null && snapshot.AsSpan().StartsWith(Encoding.UTF8.Preamble)) output = [.. Encoding.UTF8.Preamble, .. output];
        var backup = LocalFile.Replace(target.Path, snapshot, output, backups, target.Shell.ToString());
        Load(new(target.Comparer));
        return backup;
    }
}
