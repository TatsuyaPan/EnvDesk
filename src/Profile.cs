using System.Text;
using System.Text.RegularExpressions;
namespace EnvDesk;

internal sealed class Profile(Target target)
{
    const string Begin = "# >>> EnvDesk >>>", End = "# <<< EnvDesk <<<";
    static readonly UTF8Encoding Utf8 = new(false, true);
    string original = "", newline = "\n", path = "";
    bool bom;
    byte[]? snapshot;

    string Quote(string value)
    {
        if (target.Shell == Shell.Nushell) return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        var escaped = target.Shell switch
        {
            Shell.Fish => value.Replace("\\", "\\\\").Replace("'", "\\'"),
            _ when target.PS => Regex.Replace(value, "['\u2018-\u201b]", "$&$&"),
            _ => value.Replace("'", "'\\''")
        };
        return "'" + escaped + "'";
    }
    bool TargetPath(string key) => target.Comparer.Equals(key, "PATH");
    string Statement(string key, string? value)
    {
        if (target.Shell == Shell.Nushell)
        {
            if (value == null) return $"hide-env --ignore-errors {key}";
            var expression = TargetPath(key) ? $"({Quote(value)} | split row (char esep))" : Quote(value);
            return $"$env.{key} = {expression}";
        }
        if (target.PS) return value == null ? $"Remove-Item -LiteralPath Env:{key} -ErrorAction SilentlyContinue" : $"$env:{key} = {Quote(value)}";
        if (target.Shell == Shell.Fish) return value == null ? $"set -e {key}" : $"set -gx {key} {Quote(value)}";
        return value == null ? $"unset {key}" : $"export {key}={Quote(value)}";
    }

    // Match literal forms only. Unknown syntax stays visible as an unevaluated expression.
    Row? Parse(string line)
    {
        var pattern = target.Shell == Shell.Nushell ? @"^\$env\.(\w+)\s*=\s*(.*)$" : target.PS ? @"(?i)^\$env:(\w+)\s*=\s*(.*)$" : target.Shell == Shell.Fish ?
            @"^set\s+(?:-gx|-xg|-x|--global\s+--export)\s+(\w+)\s+(.*)$" : @"^export\s+(\w+)=(.*)$";
        var m = Regex.Match(line.Trim(), pattern);
        if (!m.Success) return null;
        var key = m.Groups[1].Value;
        var raw = m.Groups[2].Value.Trim();
        if (target.Shell == Shell.Nushell)
        {
            const string split = " | split row (char esep))";
            if (TargetPath(key) && raw.StartsWith('(') && raw.EndsWith(split, StringComparison.Ordinal)) raw = raw[1..^split.Length];
            if (raw.Length >= 2 && raw[0] == '\'' && raw[^1] == '\'' && !raw[1..^1].Contains('\'')) return new(key, raw[1..^1], Origin.Profile);
        }
        if (target.Shell == Shell.Nushell && raw.Length >= 2 && raw[0] == '"' && raw[^1] == '"')
        {
            var literal = Regex.Replace(raw[1..^1], @"\\([""\\])", "$1");
            if (Quote(literal) == raw) return new(key, literal, Origin.Profile);
        }
        if (raw.Length >= 2 && raw[0] == '\'' && raw[^1] == '\'')
        {
            var value = raw[1..^1];
            if (target.PS) value = Regex.Replace(value, "(['\u2018-\u201b])\\1", "$1");
            else if (target.Shell == Shell.Fish) value = Regex.Replace(value, @"\\(['\\])", "$1");
            else value = value.Replace("'\\''", "'");
            if (Quote(value) == raw) return new(key, value, Origin.Profile);
        }
        if (Regex.IsMatch(raw, @"^""[^""$\x60\\]*""$")) return new(key, raw[1..^1], Origin.Profile);
        if (Regex.IsMatch(raw, @"\A[\w./:=+@,-]*\z")) return new(key, raw, Origin.Profile);
        return new(key, raw, Origin.Profile, true);
    }

    public void Load(Dictionary<string, Row> baseline, Dictionary<string, string?> edits)
    {
        if (target.Shell == Shell.ITerm) ITerm.Check(target.Path);
        path = Resolve();
        snapshot = File.Exists(path) ? File.ReadAllBytes(path) : null;
        bom = snapshot == null ? target.Shell == Shell.WindowsPowerShell : snapshot.AsSpan().StartsWith(Encoding.UTF8.Preamble);
        var text = snapshot == null ? "" : Utf8.GetString(snapshot, bom ? 3 : 0, snapshot.Length - (bom ? 3 : 0));
        if (text.Contains('\0')) throw new InvalidDataException("配置文件须使用 UTF-8 编码。");
        if (target.Shell == Shell.ITerm)
        {
            if (text.Length > 0 && !text.EndsWith(Exec)) throw new InvalidDataException("iTerm2 启动文件已被手动修改。");
            if (text.Length > 0) text = text[..^Exec.Length];
        }
        newline = target.PS && (text.Contains("\r\n") || (text.Length == 0 && OperatingSystem.IsWindows())) ? "\r\n" : "\n";
        var keep = new StringBuilder();
        bool inside = false, seen = false;
        void Damaged() => throw new InvalidDataException("EnvDesk 标记区已被手动修改。请检查配置文件，以免覆盖内容。");
        foreach (Match piece in Regex.Matches(text, @"[^\n]*(?:\n|\z)"))
        {
            if (piece.Length == 0) continue;
            var line = piece.Value.TrimEnd('\r', '\n');
            if (line == Begin) { if (seen) Damaged(); inside = seen = true; continue; }
            if (line == End) { if (!inside) Damaged(); inside = false; continue; }
            var row = Parse(line);
            if (!inside)
            {
                keep.Append(piece.Value);
                if (row != null) baseline[row.Key] = row;
                continue;
            }
            var key = row?.Key ?? Regex.Match(line, @"^(?:hide-env --ignore-errors |unset |set -e |Remove-Item -LiteralPath Env:)(\w+)").Groups[1].Value;
            Rules.Validate(key, row?.Value ?? "");
            if (Statement(key, row?.Value) != line || !edits.TryAdd(key, row?.Value)) Damaged();
        }
        if (inside) Damaged();
        original = keep.ToString();
    }

    const string Exec = "exec /bin/zsh -l\n";
    string Resolve()
    {
        var f = new FileInfo(target.Shell == Shell.ITerm ? ITerm.Launcher(target.Path) : target.Path);
        if (f.LinkTarget == null) return f.FullName;
        var dest = f.ResolveLinkTarget(true);
        if (dest == null || !dest.Exists) throw new InvalidDataException("配置文件链接失效。");
        return dest.FullName;
    }

    public string? Save(Dictionary<string, string?> edits, string backups)
    {
        void Check()
        {
            if (Resolve() != path || File.Exists(path) != (snapshot != null) || (snapshot != null && !File.ReadAllBytes(path).SequenceEqual(snapshot)))
                throw new InvalidDataException("配置已在外部更改，请刷新后重试。");
        }
        Check();
        var output = new StringBuilder(original);
        if (edits.Count > 0)
        {
            var tail = original.TrimEnd('\r', '\n');
            var continuation = target.PS ? (char)96 : '\\';
            if ((tail.Length - tail.TrimEnd(continuation).Length) % 2 != 0)
                throw new InvalidDataException("文件以续行符结尾，请先检查最后一行。");
            if (original.Length > 0 && !original.EndsWith('\n')) output.Append(newline);
            output.Append(Begin).Append(newline);
            foreach (var (key, value) in edits) output.Append(Statement(key, value)).Append(newline);
            output.Append(End).Append(newline);
        }
        if (target.Shell == Shell.ITerm) output.Append(Exec);
        var bytes = Utf8.GetBytes(output.ToString());
        if (bom || target.Shell == Shell.WindowsPowerShell) bytes = [.. Encoding.UTF8.Preamble, .. bytes];
        string? backup = null;
        if (snapshot != null)
        {
            Directory.CreateDirectory(backups);
            backup = Path.Combine(backups, $"{target.Shell}-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.bak");
            LocalFile.Write(backup, snapshot);
        }
        Check();
        if (target.Shell == Shell.ITerm)
        {
            ITerm.Check(target.Path);
            bool create = !File.Exists(target.Path);
            if (create) LocalFile.Write(target.Path, ITerm.Definition(target.Path));
            try { LocalFile.Write(path, bytes, true); }
            catch { if (create) File.Delete(target.Path); throw; }
        }
        else LocalFile.Write(path, bytes, true);
        snapshot = bytes;
        return backup;
    }
}

public static class LocalFile
{
    public static bool Local(string path)
    {
        if (path.StartsWith(@"\\") || path.StartsWith("//") || path.StartsWith("/net/") || path.StartsWith("/Volumes/")) return false;
        if (!OperatingSystem.IsWindows()) return true;
        try { return new DriveInfo(Path.GetPathRoot(path)!).DriveType is DriveType.Fixed or DriveType.Removable or DriveType.Ram; }
        catch { return false; }
    }
    public static string? Replace(string path, byte[]? before, byte[] data, string backups, string name)
    {
        void Verify()
        {
            if (File.Exists(path) != (before != null) || (before != null && !File.ReadAllBytes(path).SequenceEqual(before)))
                throw new InvalidDataException("配置已被其他应用修改，请刷新后重试。");
        }
        Verify();
        string? backup = null;
        if (before != null)
        {
            backup = Path.Combine(backups, $"{name}-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.bak");
            Write(backup, before);
        }
        Verify(); Write(path, data, true); return backup;
    }
    public static void Write(string path, byte[] bytes, bool preserve = false)
    {
        var parent = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(parent);
        string tmp = Path.Combine(parent, ".envdesk-" + Guid.NewGuid().ToString("N"));
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (var file = File.Open(tmp, options)) { file.Write(bytes); file.Flush(true); }
            if (!OperatingSystem.IsWindows() && preserve && File.Exists(path))
                File.SetUnixFileMode(tmp, File.GetUnixFileMode(path) & ~(UnixFileMode.GroupRead | UnixFileMode.OtherRead | UnixFileMode.GroupWrite | UnixFileMode.OtherWrite));
            File.Move(tmp, path, true);
        }
        finally { File.Delete(tmp); }
    }
}
