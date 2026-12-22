using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace EnvDesk;

public record Revision(string Id, DateTime Time, Dictionary<string, string?> Before, Dictionary<string, string?> After);
public record Difference(string Key, Row? Left, Row? Right);

public sealed class PathList(string raw, bool windows)
{
    public List<string> Entries { get; private set; } = raw.Length == 0 ? [] : raw.Split(windows ? ';' : ':').ToList();
    public string Value => string.Join(windows ? ';' : ':', Entries);
    public void Move(int a, int b)
    {
        if (a < 0 || a >= Entries.Count || b < 0 || b >= Entries.Count) return;
        var item = Entries[a]; Entries.RemoveAt(a); Entries.Insert(b, item);
    }
    public void Unique() => Entries = Entries.Distinct(windows ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal).ToList();
    public string Status(string s)
    {
        if (s.Length == 0) return "空路径";
        if (s.Contains('$') || s.Contains('%') || s.StartsWith('~') || !Path.IsPathFullyQualified(s) || !LocalFile.Local(s)) return "未检查";
        return Directory.Exists(s) ? "有效" : "不存在";
    }
}

public sealed partial class Workspace
{
    string Scope => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{Target.Shell}\n{Target.Path}\n{Target.Section}")));
    string Archive => Path.Combine(backups, "History", Scope);
    public List<Revision> History()
    {
        if (!Directory.Exists(Archive)) return [];
        return Directory.EnumerateFiles(Archive, "*.json").OrderDescending().Select(p =>
            JsonSerializer.Deserialize<Revision>(File.ReadAllBytes(p)) ?? throw new InvalidDataException("历史记录损坏。")).ToList();
    }

    // Persist just the affected names. Never restore arbitrary startup scripts.
    void Save(Dictionary<string, string?> next)
    {
        var keys = edits.Keys.Union(next.Keys, Target.Comparer).Where(k =>
            edits.ContainsKey(k) != next.ContainsKey(k) || edits.GetValueOrDefault(k) != next.GetValueOrDefault(k)).ToArray();
        if (keys.Length == 0) return;
        Dictionary<string, string?> Subset(Dictionary<string, string?> data) => keys.Where(data.ContainsKey).ToDictionary(k => k, k => data[k], Target.Comparer);
        var item = new Revision(Guid.NewGuid().ToString("N"), DateTime.UtcNow, Subset(edits), Subset(next));
        var name = Path.Combine(Archive, $"{item.Time.Ticks:D19}-{item.Id}.json");
        LocalFile.Write(name, JsonSerializer.SerializeToUtf8Bytes(item));
        try { Persist(next); }
        catch { File.Delete(name); throw; }
    }
    public void Restore(Revision revision)
    {
        var all = History();
        if (!all.Any(x => x.Id == revision.Id)) throw new InvalidDataException("所选历史记录不属于当前配置。");
        var next = Copy();
        foreach (var r in all)
        {
            var before = new Dictionary<string, string?>(r.Before, Target.Comparer);
            var after = new Dictionary<string, string?>(r.After, Target.Comparer);
            foreach (var key in before.Keys.Union(after.Keys, Target.Comparer))
            {
                if (next.ContainsKey(key) != after.ContainsKey(key) || next.GetValueOrDefault(key) != after.GetValueOrDefault(key))
                    throw new InvalidDataException($"变量 {key} 已在外部修改，未覆盖。");
                if (before.TryGetValue(key, out var val)) { Rules.Validate(key, val ?? ""); next[key] = val; }
                else next.Remove(key);
            }
            if (r.Id == revision.Id) break;
        }
        Save(next);
    }

    public List<Difference> Compare(Workspace other)
    {
        Row? At(Workspace db, string k) => db.Rows.TryGetValue(k, out var r) && r.Origin != Origin.Removed ? r : null;
        return Rows.Keys.Union(other.Rows.Keys, other.Target.Comparer).Order(StringComparer.OrdinalIgnoreCase)
            .Select(k => new Difference(k, At(this, k), At(other, k)))
            .Where(d => d.Left?.Value != d.Right?.Value || d.Left?.Expression != d.Right?.Expression).ToList();
    }
    public void CopyTo(Workspace other, string[] keys)
    {
        var chosen = new Dictionary<string, string>(other.Target.Comparer);
        foreach (var k in keys)
        {
            if (!Rows.TryGetValue(k, out var row) || row.Expression || row.Origin == Origin.Removed || !chosen.TryAdd(k, row.Value))
                throw new InvalidDataException("只能复制名称唯一的有效字面值。");
        }
        if (chosen.Count == 0) throw new InvalidDataException("请先选择变量。");
        other.Import(chosen);
    }
}
