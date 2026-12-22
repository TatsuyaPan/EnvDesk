using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using EnvDesk;

static class Ui
{
    static Ui()
    {
        AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();
    }

    public static void RevealScroll(string tmp)
    {
        var env = Enumerable.Range(0, 40).ToDictionary(i => $"TOKEN_{i:D2}", i => $"value-{i}");
        var w = new MainWindow([new Target(Shell.Zsh, Path.Combine(tmp, "scroll.zsh"))], env, tmp);
        w.Show();
        try
        {
            void Layout()
            {
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                w.UpdateLayout();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            }
            Layout();
            var eye = w.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "reveal_TOKEN_39");
            var scroll = eye.FindAncestorOfType<ScrollViewer>()!;
            scroll.Offset = new Vector(0, scroll.Extent.Height - scroll.Viewport.Height);
            Layout();
            var offset = scroll.Offset;
            if (offset.Y <= 0) throw new Exception("expected a scrollable variable list");
            var point = eye.TranslatePoint(new Rect(eye.Bounds.Size).Center, w)!.Value;
            foreach (var (expected, tip) in new[] { ("value-39", "隐藏"), ("••••••••••••", "显示") })
            {
                var button = (w.InputHitTest(point) as Visual)?.FindAncestorOfType<Button>(includeSelf: true);
                if (button == null || button != eye) throw new Exception("eye moved out of view");
                button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                Layout();
                var value = w.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "val_TOKEN_39");
                if (value.Text != expected) throw new Exception("eye did not toggle the value");
                if (scroll.Offset != offset) throw new Exception($"scroll moved from {offset} to {scroll.Offset}");
                if (!Equals(ToolTip.GetTip(button), tip)) throw new Exception("eye tooltip did not update");
            }
        }
        finally { w.Close(); }
    }

    public static void Run(string tmp)
    {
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
        var targets = new[] { new Target(Shell.Zsh, file), new Target(Shell.Bash, tmp + "/.bash_profile"), new Target(Shell.Fish, tmp + "/config.fish"), new Target(Shell.PowerShell, tmp + "/profile.ps1"),new Target(Shell.Nushell,tmp+"/config.nu",false),
            new Target(Shell.ITerm,tmp+"/iTerm2/DynamicProfiles/EnvDesk.json"),new Target(Shell.VsCode,tmp+"/Code/User/settings.json"),new Target(Shell.Cursor,tmp+"/Cursor/User/settings.json",false),new Target(Shell.Launchctl,"gui") };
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
        if (w.GetVisualDescendants().Any(c => c is Button b && b.Name == "shell_Nushell")) throw new Exception("undetected terminal visible");
        if (!OperatingSystem.IsWindows() && !Get<Button>("launch").IsEnabled) throw new Exception("Zsh cannot be opened");
        Save("desktop");
        Get<CheckBox>("showAll").IsChecked = true;
        Click("shell_Nushell");
        if (Get<Button>("launch").IsEnabled) throw new Exception("undetected launch enabled");
        var second = new MainWindow(targets, env, tmp); second.Show();
        if (!second.GetVisualDescendants().OfType<CheckBox>().Any(c => c.Name == "showAll" && c.IsChecked == true)) throw new Exception("visibility did not persist");
        second.Close();
        Get<CheckBox>("showAll").IsChecked = false;
        if (Get<TextBlock>("title").Text!.Contains("Nushell")) throw new Exception("hidden selection did not reset");
        Click("help");
        if (!Get<TextBlock>("supportList").Text!.Contains("Windows Terminal")) throw new Exception("no supported list");
        Click("closeDialog");
        Click("theme"); Save("dark"); if (w.ActualThemeVariant != Avalonia.Styling.ThemeVariant.Dark) throw new Exception("theme");
        Click("path"); Save("path"); Click("closeDialog"); Click("compare"); Save("compare"); Click("closeDialog");
        Click("history"); Save("history"); Click("closeDialog");
        Click("compare"); Get<CheckBox>("select_NODE_ENV").IsChecked = true; Click("confirm");
        if (!File.ReadAllText(targets[1].Path).Contains("development")) throw new Exception("cross-shell copy");
        Click("path"); Get<TextBox>("dir0").Text = "/temp/updated"; Click("down0"); Click("confirm");
        if (!Get<TextBlock>("val_PATH").Text!.StartsWith("/usr/local/bin:/temp/updated:")) throw new Exception("PATH edit/reorder");
        Click("history"); Click("restore0"); Click("confirm");
        if (Get<TextBlock>("val_PATH").Text != env["PATH"]) throw new Exception("history failed");
        Click("theme");
        Click("custom"); Get<TextBox>("customPath").Text = Path.Combine(tmp, "custom.zsh"); Click("confirm");
        Click("add"); Get<TextBox>("key").Text = "CUSTOM_TEST"; Click("confirm");
        if (!File.ReadAllText(Path.Combine(tmp, "custom.zsh")).Contains("CUSTOM_TEST")) throw new Exception("custom config");
        Click("shell_Zsh");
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
