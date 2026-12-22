using System.Text.RegularExpressions;
using System.Text.Json;

namespace EnvDesk;

static class Dotenv
{
    public static void Parse(string text, Action<string, string> add)
    {
        int number = 0;
        foreach (var line in text.Split('\n'))
        {
            number++;
            var s = line.Trim();
            if (s.Length == 0 || s[0] == '#') continue;
            if (s.StartsWith("export ") || s.StartsWith("export\t")) s = s[6..].TrimStart();
            int eq = s.IndexOf('=');
            if (eq < 1) throw new InvalidDataException($".env 第 {number} 行缺少等号或变量名。");
            var val = s[(eq + 1)..].Trim();
            if (val.StartsWith('"') || val.StartsWith('\''))
            {
                char quote = val[0]; int i = 1;
                for (; i < val.Length; i++)
                {
                    if (val[i] == '\\' && quote == '"') { i++; continue; }
                    if (val[i] == quote) break;
                }
                if (i >= val.Length || !Regex.IsMatch(val[(i + 1)..], @"^\s*(#.*)?$")) throw new InvalidDataException($".env 第 {number} 行引号不匹配。");
                val = quote == '\'' ? val[1..i] : JsonSerializer.Deserialize<string>(val[..(i + 1)])!;
            }
            else val = Regex.Replace(val, @"(?:^|\s+)#.*$", "").TrimEnd();
            add(s[..eq].Trim(), val);
        }
    }
    public static string Write(Dictionary<string, string> items) => string.Concat(items.Select(p =>
        p.Key + "=" + JsonSerializer.Serialize(p.Value, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n"));
}
