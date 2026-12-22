using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using EnvDesk;

static class Ui
{
    static bool initialized;
    public static void Run(string tmp)
    {
        if (!initialized)
        {
            AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();
            initialized = true;
        }
        var file = Path.Combine(tmp, ".zshrc");
        File.WriteAllText(file, "export EDITOR='vim'\nexport JAVA_HOME='/Library/Java/JavaVirtualMachines/temurin-21.jdk/Contents/Home'\nexport GOPATH=\"$HOME/go\"\n");
        var env = new Dictionary<string, string>
        {
            ["HOME"] = "/Users/developer",
            ["LANG"] = "zh_CN.UTF-8",
            ["SHELL"] = "/bin/zsh",
            ["PATH"] = "/opt/homebrew/bin:/usr/local/bin:/usr/bin:/bin:/usr/sbin:/sbin",
            ["USER"] = "developer",
            ["TERM"] = "xterm-256color",
            ["TMPDIR"] = "/var/folders/tmp",
            ["PWD"] = "/Users/developer/Projects"
        };
        var targets = new[] { new Target(Shell.Zsh, file), new Target(Shell.Bash, tmp + "/.bash_profile"), new Target(Shell.Fish, tmp + "/config.fish"), new Target(Shell.PowerShell, tmp + "/profile.ps1") };
        new Workspace(targets[0], env, tmp).Import(new() { { "API_TOKEN", "mock-SECRET" }, { "DENO_INSTALL", "/Users/developer/.deno" }, { "NODE_ENV", "development" } });
        var w = new MainWindow(targets, env, tmp); w.Show();
        T Get<T>(string name) where T : Control
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout();
            return w.GetVisualDescendants().OfType<T>().FirstOrDefault(x => x.Name == name && x.IsEffectivelyVisible) ?? throw new Exception("missing " + name);
        }
        void Click(string name) => Get<Button>(name).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        void Save(string name)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            w.UpdateLayout();
            using var b = new RenderTargetBitmap(new PixelSize((int)w.Bounds.Width, (int)w.Bounds.Height));
            b.Render(w); b.Save(Path.Combine("build", name + ".png"));
        }
        Save("desktop");
        if (Get<TextBlock>("val_API_TOKEN").Text!.Contains("SECRET")) throw new Exception("unmasked");
        Click("add"); Save("dialog"); Get<TextBox>("key").Text = "TEST_VAR"; Get<TextBox>("value").Text = "hello"; Click("confirm");
        if (Get<TextBlock>("val_TEST_VAR").Text != "hello") throw new Exception("add failed");
        Click("edit_TEST_VAR"); Get<TextBox>("value").Text = "changed"; Click("confirm");
        Get<TextBox>("search").Text = "changed";
        if (Get<TextBlock>("val_TEST_VAR").Text != "changed") throw new Exception("edit/search failed");
        if (w.GetVisualDescendants().OfType<TextBlock>().Any(x => x.Name == "val_HOME")) throw new Exception("search");
        Click("delete_TEST_VAR"); Click("confirm");
        if (File.ReadAllText(file).Contains("TEST_VAR")) throw new Exception("delete");
        Click("shell_Bash");
        if (Get<TextBlock>("title").Text!.Contains("Zsh")) throw new Exception("shell switch");
        w.Width = w.MinWidth; w.Height = w.MinHeight; Save("compact");
        w.Close();
    }
}
