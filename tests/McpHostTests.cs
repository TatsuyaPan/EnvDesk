using System.Diagnostics;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using EnvDesk;

static class McpHostTests
{
    public static void Protocol(string tmp)
    {
        var exe = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "EnvDesk.exe" : "EnvDesk");
        var start = new ProcessStartInfo(exe)
        {
            UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            ArgumentList = { "--mcp", "--target", OperatingSystem.IsWindows() ? "user" : "zsh", "--read", "DEMO" }
        };
        start.Environment["ZDOTDIR"] = tmp;
        start.Environment["HOME"] = tmp;
        start.Environment["DEMO"] = "never-echo";
        File.WriteAllText(Path.Combine(tmp, ".zshrc"), "export DEMO='hello'\n");
        using var process = Process.Start(start)!;
        try
        {
            var input = process.StandardInput;
            JsonElement Rpc(int id, string method, object args)
            {
                input.WriteLine(JsonSerializer.Serialize(new { jsonrpc = "2.0", id, method, @params = args }));
                var line = process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
                if (line == null || line.Contains("never-echo")) throw new Exception("Missing or unsafe MCP response");
                var result = JsonSerializer.Deserialize<JsonElement>(line);
                if (result.GetProperty("id").GetInt32() != id) throw new Exception("Wrong response");
                return result.GetProperty("result");
            }
            Rpc(1, "initialize", new { protocolVersion = "2025-11-25", capabilities = new { }, clientInfo = new { name = "test", version = "1" } })
                .GetProperty("capabilities").GetProperty("tools");
            input.WriteLine("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");
            var tool = Rpc(2, "tools/list", new { }).GetProperty("tools").EnumerateArray().Single();
            if (tool.GetProperty("name").GetString() != "env_get") throw new Exception("Unexpected tools");
            var denied = Rpc(3, "tools/call", new { name = "env_check", arguments = new { name = "never-echo" } });
            if (!denied.GetProperty("isError").GetBoolean()) throw new Exception("Unauthorized check");
            if (!OperatingSystem.IsWindows())
            {
                var read = Rpc(4, "tools/call", new { name = "env_get", arguments = new { name = "DEMO" } });
                if (!read.GetProperty("content")[0].GetProperty("text").GetString()!.Contains("hello"))
                    throw new Exception("Profile not read");
            }
            input.Close();
            if (!process.WaitForExit(10000) || process.ExitCode != 0 || process.StandardError.ReadToEnd().Contains("never-echo"))
                throw new Exception("MCP shutdown/logging failed");
        }
        finally { if (!process.HasExited) process.Kill(); }
    }

    public static void Window()
    {
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Ui).TypeHandle);
        foreach (var action in new[] { "cancel", "close", "timeout", "save" })
        {
            using var stop = new CancellationTokenSource();
            var window = new SecretWindow("API_KEY", "Zsh", "/test/.zshrc", true);
            var result = window.Ask(stop.Token);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var input = window.GetVisualDescendants().OfType<TextBox>().Single();
            if (input.PasswordChar == '\0' || !string.IsNullOrEmpty(input.Text)) throw new Exception("Unsafe input");
            input.Text = "dummy-value";
            if (action == "close") window.Close();
            else if (action == "timeout") stop.Cancel();
            else window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == action)
                .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            if (!result.IsCompletedSuccessfully || result.Result != (action == "save" ? "dummy-value" : null)
                || !string.IsNullOrEmpty(input.Text)) throw new Exception("Unsafe secret prompt result");
        }
    }
}
