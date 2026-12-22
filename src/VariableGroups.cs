using System.Text.Json;

namespace EnvDesk;

// Groups are shared across targets. Resolve values and name casing at the destination.
internal sealed class VariableGroups
{
    readonly string path;
    readonly byte[]? original;
    readonly Dictionary<string, string[]> groups;
    public string[] Names { get; }
    public string[] Members(string name) => groups[name];

    public VariableGroups(string directory)
    {
        path = Path.Combine(directory, "variable-groups.json");
        original = File.Exists(path) ? File.ReadAllBytes(path) : null;
        groups = original == null ? new() : JsonSerializer.Deserialize<Dictionary<string, string[]>>(original)
            ?? throw new InvalidDataException("变量组文件损坏。");
        Names = groups.Keys.Order(StringComparer.OrdinalIgnoreCase).ToArray();
        if (groups.Any(g => string.IsNullOrWhiteSpace(g.Key) || g.Value == null || g.Value.Any(string.IsNullOrWhiteSpace)))
            throw new InvalidDataException("变量组文件损坏。");
    }

    public void Save(string? previous, string name, IEnumerable<string> keys)
    {
        name = name.Trim();
        if (name.Length == 0 || name.Length > 60 || name.Any(char.IsControl))
            throw new InvalidDataException("请输入 1 到 60 个字符的组名。");
        if (groups.Keys.Any(k => k != previous && string.Equals(k, name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("组名已存在，请换一个名称。");
        var members = keys.Distinct().Order(StringComparer.Ordinal).ToArray();
        if (members.Length == 0) throw new InvalidDataException("请至少选择一个变量。");
        foreach (var key in members) Rules.Validate(key, "");
        var next = new Dictionary<string, string[]>(groups);
        if (previous != null) next.Remove(previous);
        next[name] = members;
        Write(next);
    }

    public void Delete(string name)
    {
        var next = new Dictionary<string, string[]>(groups);
        next.Remove(name);
        Write(next);
    }

    void Write(Dictionary<string, string[]> next)
    {
        if (File.Exists(path) != (original != null) || (original != null && !File.ReadAllBytes(path).SequenceEqual(original)))
            throw new InvalidDataException("变量组已在其他窗口修改，请重新打开。");
        LocalFile.Write(path, JsonSerializer.SerializeToUtf8Bytes(next));
    }
}
