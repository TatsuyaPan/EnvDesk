using Avalonia;
using Avalonia.Threading;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace EnvDesk;

internal static class McpHost
{
    static Target Resolve(string id)
    {
        var shell = id switch
        {
            "zsh" => Shell.Zsh, "bash" => Shell.Bash, "fish" => Shell.Fish,
            "pwsh" => Shell.PowerShell, "windows-powershell" => Shell.WindowsPowerShell,
            "gitbash" => Shell.GitBash, "user" => Shell.Cmd,
            _ => throw new InvalidDataException()
        };
        return Catalog.Discover().First(t => t.Shell == shell &&
            (shell != Shell.Bash || Path.GetFileName(t.Path) == ".bashrc"));
    }

    public static int Run(string[] args)
    {
        try
        {
            if (args is not ["--target", var id, .. var options]) throw new InvalidDataException();
            var target = Resolve(id);
            var access = new McpAccess(target, Program.Backups, options, (name, overwrite, token) =>
                Dispatcher.UIThread.InvokeAsync(() => new SecretWindow(name, id, target.Path, overwrite).Ask(token)));

            if (!access.NeedsDesktop) Serve(access).GetAwaiter().GetResult();
            else
            {
                // Keep the main thread available for native dialogs without starting the desktop workspace.
                AppBuilder.Configure<App>().UsePlatformDetect().SetupWithoutStarting();
                using var done = new CancellationTokenSource();
                var server = Task.Run(async () =>
                {
                    try { await Serve(access); }
                    finally { done.Cancel(); }
                });
                Dispatcher.UIThread.MainLoop(done.Token);
                server.GetAwaiter().GetResult();
            }
            return 0;
        }
        catch (Exception)
        {
            Console.Error.WriteLine("EnvDesk MCP unavailable. Check target, permissions and desktop access.");
            return 1;
        }
    }

    static async Task Serve(McpAccess access)
    {
        var options = new McpServerOptions
        {
            ServerInfo = new() { Name = "EnvDesk", Version = typeof(Program).Assembly.GetName().Version!.ToString() },
            Handlers = new()
            {
                ListToolsHandler = (_, _) => ValueTask.FromResult(new ListToolsResult { Tools = access.Tools }),
                CallToolHandler = (request, token) => access.Call(request.Params, token)
            }
        };
        var transport = new StdioServerTransport(options);
        await using var server = McpServer.Create(transport, options);
        using var disconnected = new CancellationTokenSource();
        var running = server.RunAsync(disconnected.Token);
        // The SDK drains in-flight calls on EOF. Cancel local input before waiting for them.
        if (await Task.WhenAny(running, transport.MessageReader.Completion) != running)
            await disconnected.CancelAsync();
        await running;
    }
}
