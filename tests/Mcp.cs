using EnvDesk;
using System.Text.Json;
using ModelContextProtocol.Protocol;

static class McpTests
{
    static void Require(bool condition)
    {
        if (!condition) throw new Exception("MCP assertion failed");
    }

    public static void Run(string tmp, Action<string, Action> check)
    {
        var target = new Target(Shell.Zsh, Path.Combine(tmp, "mcp.zsh"));
        var backups = Path.Combine(tmp, "mcp-backups");
        const string secret = "mock-private-value";
        File.WriteAllText(target.Path, $"export GOOD=one\nexport OTHER='{secret}'\nexport API_TOKEN='{secret}'\nexport DYNAMIC=$HOME\n");
        File.AppendAllText(target.Path, $"export ENDPOINT='https://example:{secret}@example.test'\n");
        int prompts = 0;
        string? answer = null;
        var access = new McpAccess(target, backups,
            ["--read", "GOOD,DYNAMIC,HOME,ENDPOINT", "--write", "GOOD,OUTPUT,DYNAMIC", "--check", "API_TOKEN,ALIAS", "--prompt", "API_TOKEN,ALIAS"],
            (key, _, _) =>
            {
                prompts++;
                if (key == "ALIAS") File.AppendAllText(target.Path, "# edited\n");
                return Task.FromResult(answer);
            });

        string Call(string tool, string key, bool error = false, string? value = null, string? extra = null)
        {
            var args = new Dictionary<string, JsonElement> { ["name"] = JsonSerializer.SerializeToElement(key) };
            if (value != null) args["value"] = JsonSerializer.SerializeToElement(value);
            if (extra != null) args[extra] = JsonSerializer.SerializeToElement(secret);
            var result = access.Call(new() { Name = tool, Arguments = args }, default).AsTask().GetAwaiter().GetResult();
            Require((result.IsError == true) == error);
            var response = ((TextContentBlock)result.Content.Single()).Text;
            Require(!response.Contains(secret) && !response.Contains(tmp));
            return response;
        }

        check("MCP fail closed on unsafe grants", () =>
        {
            foreach (string[] invalid in new string[][] {
                ["--read", "*"], ["--read", "api_TOKEN"], ["--write", "MY_PASSWORD"], ["--write", "Path"],
                ["--write", "NODE_OPTIONS"], ["--prompt", "DYLD_INSERT_LIBRARIES"], ["--prompt", "HOME"],
                ["--read", "PRIVATE_KEY"], ["--read", "ALIAS", "--prompt", "ALIAS"], ["--unknown", "X"], ["--write"] })
            {
                try { _ = new McpAccess(target, backups, invalid, null); }
                catch (InvalidDataException) { continue; }
                throw new Exception("Unsafe grant accepted");
            }
            Require(new McpAccess(target, backups, [], null).Tools.Count == 0);
        });
        check("MCP single literal, no inherited or unauthorized data", () =>
        {
            Require(Call("env_get", "GOOD").Contains("one"));
            Require(Call("env_get", "HOME").Contains("false"));
            Call("env_get", "OTHER", true);
            Call("env_get", "ENDPOINT", true);
            Call("env_set", "GOOD", true, "Bearer " + secret);
            Call("env_get", "good", true);
            Call("env_check", "OTHER", true);
            Call("env_get", "API_TOKEN", true);
            Call("env_get", "DYNAMIC", true);
            Call("env_set", "DYNAMIC", true, "changed");
            Call("env_set", "GOOD", true, "bad\nvalue");
            Call("env_set", "GOOD", true, "bad", "path");
            Call("env_set", "API_TOKEN", true, secret);
            Call("env_request_secret", "API_TOKEN", true, secret);
            Call("env_request_secret", "OTHER", true);
            Call("env_delete", "GOOD", true);
            Require(prompts == 0 && !Directory.Exists(backups));
        });
        check("MCP separate write grant and literal round trip", () =>
        {
            Call("env_set", "OUTPUT", value: secret);
            Call("env_get", "OUTPUT", true);
            const string literal = "中文 ' $(echo example) $HOME";
            Call("env_set", "GOOD", value: literal);
            var db = new Workspace(target, new(), backups);
            Require(db.Rows["GOOD"].Value == literal && db.History().Count == 2);
        });
        check("MCP local secret, cancellation, status and conflict", () =>
        {
            Require(Call("env_check", "API_TOKEN").Contains("true"));
            Call("env_request_secret", "API_TOKEN", true);
            Require(prompts == 1 && new Workspace(target, new(), backups).History().Count == 2);
            answer = secret + "-updated";
            Call("env_request_secret", "API_TOKEN");
            Require(new Workspace(target, new(), backups).Rows["API_TOKEN"].Value == answer);
            Call("env_request_secret", "ALIAS", true);
            Require(prompts == 3 && Call("env_check", "ALIAS").Contains("false"));
            Require(new Workspace(target, new(), backups).History().Count == 3);
        });
        if (!OperatingSystem.IsWindows()) check("MCP rejects linked profile directories", () =>
        {
            var link = Path.Combine(tmp, "mcp-link");
            var folder = Directory.CreateDirectory(Path.Combine(tmp, "mcp-original"));
            File.WriteAllText(Path.Combine(folder.FullName, ".zshrc"), "export GOOD=example");
            Directory.CreateSymbolicLink(link, folder.FullName);
            var linked = new McpAccess(new(Shell.Zsh, Path.Combine(link, ".zshrc")), backups, ["--read", "GOOD"], null);
            var result = linked.Call(new() { Name = "env_get", Arguments = new Dictionary<string, JsonElement>
                { ["name"] = JsonSerializer.SerializeToElement("GOOD") } }, default).AsTask().GetAwaiter().GetResult();
            Require(result.IsError == true);
        });
        check("MCP safe errors on damaged profile", () =>
        {
            File.AppendAllText(target.Path, "# >>> EnvDesk >>>\n" + secret);
            Call("env_get", "GOOD", true);
        });
    }
}
