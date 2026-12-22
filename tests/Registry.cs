using EnvDesk;
static class RegistryTests
{
    public static void Run(Action<string, Action> check)
    {
        var before = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase) { { "Path", "C:\\tools" }, { "KEEP", "original" }, { "OLD", "gone" } };
        var after = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase) { { "PATH", "C:\\new" }, { "KEEP", "original" }, { "NEW", "created" } };
        var live = new Dictionary<string, string?>(before, before.Comparer);
        check("Windows case-insensitive add, change and delete", () =>
        {
            var changes = UserChanges.Plan(before, after, live);
            if (changes.Count != 3 || !changes.Contains("Path") || changes.Contains("KEEP")) throw new Exception("incorrect changes");
        });
        check("Windows stale snapshot refused", () =>
        {
            var stale = new Dictionary<string, string?>(before, before.Comparer) { ["KEEP"] = "modified" };
            try { UserChanges.Plan(before, after, stale); } catch (InvalidDataException) { return; }
            throw new Exception("stale snapshot");
        });
        check("Windows partial write rolls back", () =>
        {
            bool failed = false;
            try
            {
                UserChanges.Commit(["NEW", "OLD", "Path"], before, after, (k, v) =>
                {
                    if (k == "Path") throw new IOException();
                    if (v == null) live.Remove(k); else live[k] = v;
                });
            }
            catch (IOException) { failed = true; }
            if (!failed || live.Count != before.Count || before.Any(x => live[x.Key] != x.Value)) throw new Exception("rollback");
        });
    }
}
