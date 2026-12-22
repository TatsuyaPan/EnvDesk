using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Microsoft.Win32;

namespace EnvDesk;

[SupportedOSPlatform("windows")]
internal static class WindowsEnv
{
    public static void Load(Dictionary<string, string?> items)
    {
        using var key = Registry.CurrentUser.OpenSubKey("Environment");
        if (key == null) return;
        foreach (var name in key.GetValueNames())
            if (name.Length > 0 && key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is string text)
                items[name] = text;
    }
    public static string Save(Dictionary<string, string?> before, Dictionary<string, string?> after, string backups)
    {
        var live = new Dictionary<string, string?>(before.Comparer);
        Load(live);
        var changed = UserChanges.Plan(before, after, live);
        using var key = Registry.CurrentUser.CreateSubKey("Environment");
        var types = new Dictionary<string, RegistryValueKind>(before.Comparer);
        foreach (var k in changed)
        {
            if (!before.ContainsKey(k) && key.GetValue(k) != null) throw new InvalidDataException("该注册表项不是字符串。");
            types[k] = before.ContainsKey(k) ? key.GetValueKind(k) : RegistryValueKind.String;
        }
        var backup = Path.Combine(backups, $"Windows-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.json");
        LocalFile.Write(backup, Encoding.UTF8.GetBytes(Exchange.Write(before.ToDictionary(x => x.Key, x => x.Value!), "json")));
        UserChanges.Commit(changed, before, after, (name, val) =>
        {
            if (val != null) key.SetValue(name, val, types[name]);
            else key.DeleteValue(name, false);
        });
        SendMessageTimeout(new IntPtr(0xffff), 0x1a, 0, "Environment", 2, 500, out _);
        return backup;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint msg, nuint wParam, string lParam, uint flags, uint timeout, out nuint result);
}

public static class UserChanges
{
    public static List<string> Plan(Dictionary<string, string?> before, Dictionary<string, string?> after, Dictionary<string, string?> live)
    {
        if (live.Count != before.Count || before.Any(x => live.GetValueOrDefault(x.Key) != x.Value))
            throw new InvalidDataException("用户环境已在外部更改，请刷新。");
        return before.Keys.Union(after.Keys, before.Comparer)
            .Where(k => before.GetValueOrDefault(k) != after.GetValueOrDefault(k)).ToList();
    }
    public static void Commit(List<string> changes, Dictionary<string, string?> before, Dictionary<string, string?> after, Action<string, string?> write)
    {
        var written = new Stack<string>();
        try
        {
            foreach (var name in changes)
            {
                write(name, after.GetValueOrDefault(name));
                written.Push(name);
            }
        }
        catch
        {
            foreach (var name in written) write(name, before.GetValueOrDefault(name));
            throw;
        }
    }
}
