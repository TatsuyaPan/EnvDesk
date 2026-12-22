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

    public static void Tray(string tmp)
    {
        foreach (bool fromMenu in new[] { true, false })
        {
            var w = new MainWindow([new Target(Shell.Zsh, Path.Combine(tmp, "tray.zsh"))],
                new() { ["TEST_TOKEN"] = "hidden-value" }, tmp);
            int quits = 0;
            bool closed = false;
            w.Closed += (_, _) => closed = true;
            using var tray = new DesktopTray(w, () => { quits++; w.Close(); });
            w.Show();
            T Get<T>(string name) where T : Control
            {
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                w.UpdateLayout();
                return w.GetVisualDescendants().OfType<T>().Single(x => x.Name == name);
            }
            void Click(string name) => Get<Button>(name).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            void Menu(string header) => tray.Menu.Items.OfType<NativeMenuItem>().Single(i => i.Header == header).Command!.Execute(null);
            Click("reveal_TEST_TOKEN");
            if (Get<TextBlock>("val_TEST_TOKEN").Text != "hidden-value") throw new Exception("not revealed");
            Click("add");
            Get<TextBox>("key").Text = "DRAFT_TOKEN";
            Get<TextBox>("value").Text = "draft";
            Click("revealEdit");
            if (Get<TextBox>("value").PasswordChar != 0) throw new Exception("edit not revealed");
            Menu("应用更新");
            if (Get<TextBox>("value").Text != "draft") throw new Exception("tray discarded edit");
            w.Close();
            if (w.IsVisible || closed || quits != 0) throw new Exception("closing must only hide");
            Menu("打开 EnvDesk");
            var input = Get<TextBox>("value");
            if (!w.IsVisible || input.Text != "draft" || input.PasswordChar == 0 ||
                Get<TextBlock>("val_TEST_TOKEN").Text == "hidden-value") throw new Exception("draft or privacy lost");
            Click("closeDialog");
            Menu("应用更新");
            if (Get<ComboBox>("updateMode").SelectedIndex != 0) throw new Exception("tray bypassed offline mode");
            Click("closeDialog");
            w.WindowState = WindowState.Minimized;
            Menu("打开 EnvDesk");
            if (w.WindowState == WindowState.Minimized) throw new Exception("window remains minimized");
            w.Close();
            if (!fromMenu) { Menu("打开 EnvDesk"); Click("exit"); }
            else Menu("退出");
            if (quits != 1 || !closed) throw new Exception("explicit exit did not close the window");
        }
    }

    sealed class UpdateWindow(string dir, Updates session) : MainWindow(
        [new Target(Shell.Zsh, Path.Combine(dir, ".zshrc"))], new(), Path.Combine(dir, "preferences"), session)
    {
        protected override Task<string?> PickUpdateFolder() => Task.FromResult<string?>(dir);
    }

    public static void UpdateWorkflow(string tmp)
    {
        var dir = Path.Combine(tmp, "updates-ui");
        Directory.CreateDirectory(dir);
        var http = new UpdateTests.Fake(UpdateTests.Release());
        var session = new Updates(dir, http, "osx-arm64");
        var w = new UpdateWindow(dir, session);
        using var tray = new DesktopTray(w, w.Close);
        w.Show();
        T Get<T>(string name) where T : Control
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            w.UpdateLayout();
            return w.GetVisualDescendants().OfType<T>().Single(x => x.Name == name);
        }
        void Click(string name) => Get<Button>(name).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        void Ready()
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            while (session.Busy && timer.ElapsedMilliseconds < 4000)
            {
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Thread.Sleep(5);
            }
            if (session.Busy) throw new Exception("timed out");
        }
        try
        {
            Click("updates");
            if (Get<Button>("checkUpdate").IsEnabled || http.Requests.Count != 0) throw new Exception("offline UI");
            Get<ComboBox>("updateMode").SelectedIndex = 1;
            if (!Get<Button>("checkUpdate").IsEnabled || http.Requests.Count != 0) throw new Exception("manual UI");
            Click("checkUpdate");
            Ready();
            if (!Get<Button>("downloadUpdate").IsEffectivelyVisible || !Get<TextBlock>("updateLabel").Text!.Contains("1.4.0"))
                throw new Exception("new version missing");
            if (!tray.Menu.Items.OfType<NativeMenuItem>().Any(m => m.Header?.Contains("1.4.0") == true))
                throw new Exception("tray has no update indicator");
            using var b = new RenderTargetBitmap(new PixelSize((int)w.Bounds.Width, (int)w.Bounds.Height));
            b.Render(w); b.Save("build/update.png");
            Click("downloadUpdate");
            Ready();
            if (Directory.GetFiles(dir, "*.zip").Length != 1 || !Get<TextBlock>("updateStatus").Text!.Contains("校验通过"))
                throw new Exception("download missing");
            Get<ComboBox>("updateMode").SelectedIndex = 0;
            if (Get<Button>("downloadUpdate").IsEffectivelyVisible ||
                tray.Menu.Items.OfType<NativeMenuItem>().Any(m => m.Header?.Contains("1.4.0") == true))
                throw new Exception("stale download");
            Click("closeDialog");
            Click("updates");
            if (Get<ComboBox>("updateMode").SelectedIndex != 0) throw new Exception("offline not restored");
        }
        finally { tray.Menu.Items.OfType<NativeMenuItem>().Single(i => i.Header == "退出").Command!.Execute(null); }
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

    sealed class TransferWindow(Target[] targets, string tmp) : MainWindow(targets, new() { ["LANG"] = "zh_CN" }, Path.Combine(tmp, "transfer-data"))
    {
        protected override Task<string?> PickImportPath() => Task.FromResult<string?>(Path.Combine(tmp, "input.json"));
        protected override Task<string?> PickExportPath(string ext) => Task.FromResult<string?>(Path.Combine(tmp, "selected." + ext));
    }

    public static void ExportSelection(string tmp)
    {
        var target = new Target(Shell.Zsh, Path.Combine(tmp, "export.zsh"));
        File.WriteAllText(target.Path, "export ALPHA=one\nexport BETA=two\nexport GAMMA=three\nexport API_TOKEN=private\nexport DYNAMIC=$HOME/bin\n");
        var other = new Target(Shell.Bash, Path.Combine(tmp, "destination.sh"));
        var w = new TransferWindow([target, other], tmp);
        w.Show();
        try
        {
            T Get<T>(string name) where T : Control
            {
                Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout();
                return w.GetVisualDescendants().OfType<T>().SingleOrDefault(x => x.Name == name && x.IsEffectivelyVisible)
                    ?? throw new Exception("missing " + name);
            }
            void Click(string name) => Get<Button>(name).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            void Preview(string name)
            {
                Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout();
                using var b = new RenderTargetBitmap(new PixelSize((int)w.Bounds.Width, (int)w.Bounds.Height));
                b.Render(w); b.Save(Path.Combine("build", name + ".png"));
            }
            w.Width = w.MinWidth; w.Height = w.MinHeight;
            Click("export");
            Preview("export");
            if (Get<TextBlock>("exportCount").Text != "已选 3 项") throw new Exception("unsafe defaults");
            Click("exportClear");
            if (Get<Button>("confirm").IsEnabled) throw new Exception("empty export allowed");
            Get<CheckBox>("export_ALPHA").IsChecked = true;
            Get<TextBox>("exportSearch").Text = "gam";
            Click("exportAll");
            Get<TextBox>("exportSearch").Text = "";
            Get<CheckBox>("exportInherited").IsChecked = true;
            Get<CheckBox>("exportSecrets").IsChecked = true;
            if (Get<CheckBox>("export_LANG").IsChecked != false || Get<CheckBox>("export_API_TOKEN").IsChecked != false)
                throw new Exception("newly visible rows must require selection");
            Get<CheckBox>("export_API_TOKEN").IsChecked = true;
            Get<CheckBox>("exportSecrets").IsChecked = false;
            if (Get<TextBlock>("exportCount").Text != "已选 2 项") throw new Exception("incorrect selection after filtering");
            void CheckFile(string ext)
            {
                Click("confirm");
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                var data = Exchange.Read(File.ReadAllText(Path.Combine(tmp, "selected." + ext)), ext, false);
                if (data.Count != 2 || data["ALPHA"] != "one" || data["GAMMA"] != "three")
                    throw new Exception("export contained the wrong variables");
            }
            CheckFile("json");
            Click("groups");
            Get<TextBox>("groupName").Text = "开发环境";
            Get<CheckBox>("group_ALPHA").IsChecked = true;
            Get<CheckBox>("group_GAMMA").IsChecked = true;
            Get<CheckBox>("group_API_TOKEN").IsChecked = true;
            Preview("groups");
            Click("confirm");
            var groupPath = Path.Combine(tmp, "transfer-data", "variable-groups.json");
            if (File.ReadAllText(groupPath).Contains("private")) throw new Exception("secret value persisted in group");
            foreach (var (format, ext) in new[] { (1, "ini"), (2, "env") })
            {
                Click("export");
                Get<ComboBox>("exportGroup").SelectedIndex = 1;
                if (Get<TextBlock>("exportCount").Text != "已选 2 项") throw new Exception("group selection failed");
                Get<ComboBox>("exportFormat").SelectedIndex = format;
                CheckFile(ext);
            }
            Click("shell_Bash");
            Click("groups");
            Get<ComboBox>("groupPicker").SelectedIndex = 1;
            if (Get<CheckBox>("group_ALPHA").IsChecked != true) throw new Exception("lost absent member");
            Get<TextBox>("groupName").Text = "开发服务";
            Click("confirm");
            File.WriteAllText(Path.Combine(tmp, "input.json"), """{"ALPHA":"imported","BETA":"ignore","GAMMA":"also imported"}""");
            Click("import");
            Get<ComboBox>("importGroup").SelectedIndex = 1;
            Preview("groupimport");
            Click("confirm");
            var imported = new Workspace(other, new(), tmp);
            if (imported.Rows.Count != 2 || imported.Rows["ALPHA"].Value != "imported" || imported.Rows["GAMMA"].Value != "also imported")
                throw new Exception("group import failed");
            Click("import");
            Get<ComboBox>("importGroup").SelectedIndex = 1;
            Get<CheckBox>("importSkip").IsChecked = true;
            if (Get<Button>("confirm").IsEnabled) throw new Exception("skip existing allowed empty import");
            Click("closeDialog");
            Click("shell_Zsh");
            Click("compare");
            Get<ComboBox>("compareGroup").SelectedIndex = 1;
            Preview("groupcopy");
            if (Get<CheckBox>("select_ALPHA").IsChecked != true) throw new Exception("group copy selection failed");
            if (Get<CheckBox>("select_API_TOKEN").IsChecked != false) throw new Exception("secret selected automatically");
            Click("confirm");
            var copied = new Workspace(other, new(), tmp);
            if (copied.Rows.Count != 2 || copied.Rows["ALPHA"].Value != "one" || copied.Rows["GAMMA"].Value != "three")
                throw new Exception("group copy failed");
            Click("groups");
            Get<ComboBox>("groupPicker").SelectedIndex = 1;
            Click("deleteGroup"); Click("confirm");
            Click("export");
            if (Get<ComboBox>("exportGroup").ItemCount != 1 || Get<TextBlock>("exportCount").Text != "已选 3 项")
                throw new Exception("deleting group changed variables or failed to remove group");
            Click("closeDialog");
            File.WriteAllText(groupPath, "{");
            Click("export");
            if (Get<ComboBox>("exportGroup").IsEnabled || Get<TextBlock>("exportCount").Text != "已选 3 项")
                throw new Exception("damaged groups blocked normal export");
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
