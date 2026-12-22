namespace EnvDesk;

public enum Shell { Zsh, Bash, Fish, PowerShell, Cmd, GitBash, WindowsPowerShell }
public enum Origin { Inherited, Profile, Managed, Removed }
public record Row(string Key, string Value, Origin Origin, bool Expression = false);
public record Target(Shell Shell, string Path)
{
    public bool PS => Shell is Shell.PowerShell or Shell.WindowsPowerShell;
    public bool Registry => Shell == Shell.Cmd;
    public StringComparer Comparer => Registry || (PS && OperatingSystem.IsWindows()) ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
}

public sealed class Workspace
{
    public Target Target { get; }
    public Dictionary<string, Row> Rows { get; }
    public string? Backup { get; private set; }
    readonly string backups;
    readonly Profile profile;
    readonly Dictionary<string, Row> baseline;
    Dictionary<string, string?> edits;
    public Workspace(Target target, Dictionary<string, string> inherited, string backupDirectory)
    {
        Target = target; backups = backupDirectory;
        baseline = new(target.Comparer); edits = new(target.Comparer); Rows = new(target.Comparer);
        foreach (var (key, value) in inherited)
            baseline[key] = new(key, value, Origin.Inherited);
        profile = new(target);
        if (target.Registry && OperatingSystem.IsWindows()) WindowsEnv.Load(edits);
        else profile.Load(baseline, edits);
        Refresh();
    }
    void Refresh()
    {
        Rows.Clear();
        foreach (var item in baseline) Rows.Add(item.Key, item.Value);
        foreach (var (key, value) in edits) Rows[key] = new(key, value ?? "", value == null ? Origin.Removed : Origin.Managed);
    }
    Dictionary<string, string?> Copy() => new(edits, Target.Comparer);
    void Save(Dictionary<string, string?> next)
    {
        if (Target.Registry && OperatingSystem.IsWindows()) Backup = WindowsEnv.Save(edits, next, backups);
        else Backup = profile.Save(next, backups);
        edits = next;
        Refresh();
    }
    public void Put(string key, string value, string? old = null)
    {
        Rules.Validate(key, value);
        var next = Copy();
        if (!Target.Comparer.Equals(key, old))
        {
            if (Rows.TryGetValue(key, out var r) && r.Origin != Origin.Removed) throw new InvalidDataException("该变量已存在，请直接编辑。");
            if (old != null) Remove(next, old);
        }
        next[key] = value;
        Save(next);
    }
    void Remove(Dictionary<string, string?> next, string key)
    {
        Rules.Validate(key, "");
        if (Target.Registry && !next.ContainsKey(key)) throw new InvalidDataException("只能删除用户级变量。");
        if (!Target.Registry && baseline.ContainsKey(key)) next[key] = null;
        else next.Remove(key);
    }
    public void Delete(string key) { var next = Copy(); Remove(next, key); Save(next); }
    public void Reset(string key) { var next = Copy(); next.Remove(key); Save(next); }
    public void Import(Dictionary<string, string> items)
    {
        var next = Copy();
        foreach (var (key, value) in items) { Rules.Validate(key, value); next[key] = value; }
        Save(next);
    }
}
