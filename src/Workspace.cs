namespace EnvDesk;

public enum Shell { Zsh, Bash, Fish, PowerShell, Cmd, GitBash, WindowsPowerShell, Machine, Wsl, Msys2, Cygwin, Nushell, VsCode, Cursor, WindowsTerminal, ITerm, Launchctl }
public enum Origin { Inherited, Profile, Managed, Removed }
public record Row(string Key, string Value, Origin Origin, bool Expression = false);
public record Target(Shell Shell, string Path, bool Detected = true, string Section = "", bool Custom = false)
{
    public bool PS => Shell is Shell.PowerShell or Shell.WindowsPowerShell;
    public bool Registry => Shell is Shell.Cmd or Shell.Machine;
    public bool Settings => Shell is Shell.WindowsTerminal or Shell.VsCode or Shell.Cursor;
    public bool Native => Registry || Shell == Shell.Launchctl;
    public bool Standalone => Native || Settings || Shell is Shell.Wsl or Shell.Msys2 or Shell.Cygwin;
    public bool WindowsPath => Registry || Shell == Shell.WindowsTerminal || (OperatingSystem.IsWindows() && (PS || Settings || Shell == Shell.Nushell));
    public bool Script => !Native && !Settings && Shell is not (Shell.ITerm or Shell.Wsl);
    public string Display => Section.Length > 0 ? Section : System.IO.Path.GetFileName(Path);

    public StringComparer Comparer => WindowsPath ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
}

public sealed partial class Workspace
{
    public Target Target { get; }
    public Dictionary<string, Row> Rows { get; }
    public string? Backup { get; private set; }
    readonly string backups;
    readonly Profile profile;
    readonly SettingsFile settings;
    readonly Dictionary<string, Row> baseline;
    Dictionary<string, string?> edits;
    public Workspace(Target target, Dictionary<string, string> inherited, string backupDirectory)
    {
        Target = target; backups = backupDirectory;
        baseline = new(target.Comparer); edits = new(target.Comparer); Rows = new(target.Comparer);
        if (!target.Standalone) foreach (var (key, value) in inherited)
            baseline[key] = new(key, value, Origin.Inherited);
        profile = new(target); settings = new(target);
        if (target.Settings) settings.Load(edits);
        else if (target.Shell == Shell.Launchctl) edits = LaunchEnvironment.Load();
        else
            if (target.Registry && OperatingSystem.IsWindows()) WindowsEnv.Load(edits, target.Shell == Shell.Machine);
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
    void Persist(Dictionary<string, string?> next)
    {
        if (Target.Settings) Backup = settings.Save(next, backups);
        else if (Target.Shell == Shell.Launchctl) LaunchEnvironment.Save(edits, next);
        else if (Target.Registry && OperatingSystem.IsWindows()) Backup = WindowsEnv.Save(edits, next, backups, Target.Shell == Shell.Machine);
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
        if (!Target.Native && !Target.Settings && baseline.ContainsKey(key)) next[key] = null;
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
