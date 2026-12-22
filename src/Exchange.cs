using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace EnvDesk;

public static class Rules
{
    public static bool Secret(string key) => Regex.IsMatch(key,
        "TOKEN|SECRET|PASS(WD|WORD)?|KEY|CREDENTIAL|AUTH|COOKIE|SESSION|PRIVATE|DSN|CONNECTION_STRING|PROXY|DATABASE_URL",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static void Validate(string key, string value)
    {
        if (!Regex.IsMatch(key, @"\A[A-Za-z_][A-Za-z0-9_]*\z"))
            throw new InvalidDataException("变量名须以英文字母或下划线开头，只能包含字母、数字和下划线。");
        if (value.IndexOfAny(['\0', '\r', '\n', '\u0085', '\u2028', '\u2029']) >= 0)
            throw new InvalidDataException($"{key} 含有换行或空字符。仅支持单行值。");
        if (key.Length + value.Length > 32760) throw new InvalidDataException($"{key} 超过长度限制。");
    }
}

public static class Exchange
{
    public static List<Row> Select(IEnumerable<Row> rows, bool inherited, bool secrets) =>
        rows.Where(x =>
        {
            if (x.Expression || x.Origin == Origin.Removed || (!inherited && x.Origin == Origin.Inherited)
                || (!secrets && Rules.Secret(x.Key))) return false;
            try { Rules.Validate(x.Key, x.Value); return true; }
            catch (InvalidDataException) { return false; }
        }).ToList();
    public static string Write(Dictionary<string, string> data, string format)
    {
        if (format == "json") return JsonSerializer.Serialize(data, new JsonSerializerOptions
        { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n";
        if (format == "env") return Dotenv.Write(data);
        if (format != "ini") throw new InvalidDataException("请选择 .json、.ini 或 .env 文件。");
        var result = new StringBuilder("[environment]\n");
        foreach (var (key, value) in data) result.Append(key).Append('=').Append(JsonSerializer.Serialize(value)).Append('\n');
        return result.ToString();
    }

    public static Dictionary<string, string> Read(string data, string format, bool fold)
    {
        var result = new Dictionary<string, string>(fold ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        void Add(string key, string value)
        {
            Rules.Validate(key, value);
            if (!result.TryAdd(key, value)) throw new InvalidDataException($"变量名重复：{key}");
        }
        data = data.TrimStart('\ufeff');
        try
        {
            if (format == "json")
            {
                using var doc = JsonDocument.Parse(data);
                if (doc.RootElement.ValueKind != JsonValueKind.Object) throw new InvalidDataException("JSON 顶层必须是对象。");
                foreach (var p in doc.RootElement.EnumerateObject())
                {
                    if (p.Value.ValueKind != JsonValueKind.String) throw new InvalidDataException("JSON 的变量值必须为字符串。");
                    Add(p.Name, p.Value.GetString()!);
                }
            }
            else if (format == "env") Dotenv.Parse(data, Add);
            else if (format == "ini")
            {
                int line = 0;
                foreach (var raw in data.Split('\n'))
                {
                    line++;
                    var s = raw.Trim();
                    if (s.Length == 0 || s[0] is ';' or '#' || (s.StartsWith('[') && s.EndsWith(']'))) continue;
                    int eq = s.IndexOf('=');
                    if (eq < 1) throw new InvalidDataException($"INI 第 {line} 行缺少变量名或等号。");
                    var val = s[(eq + 1)..].Trim();
                    Add(s[..eq].Trim(), val.StartsWith('"') ? JsonSerializer.Deserialize<string>(val)! : val);
                }
            }
            else throw new InvalidDataException("请选择 .json、.ini 或 .env 文件。");
        }
        catch (JsonException e) { throw new InvalidDataException($"格式错误，请检查 JSON 或 INI 引号。位置：{e.BytePositionInLine}"); }
        if (result.Count == 0) throw new InvalidDataException("没有可导入的变量。");
        return result;
    }
}
