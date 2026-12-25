using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.App;

/// <summary>
/// Startup check: builds the main window and the secondary windows off-screen
/// against a throwaway data directory, optionally opens a project, then exits
/// with 0 (ok) or 1 (failure). A WinExe has no console, so on failure the
/// error is written to <c>smoke-test.log</c> in that directory, which is kept;
/// on success the directory is deleted.
/// </summary>
internal static class SmokeTest
{
    public static int Run(ClassicMacCommandLine commandLine)
    {
        var dataDirectory = Path.Combine(
            Path.GetTempPath(), "cms-smoke-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataDirectory);
        // Must be set before MainWindow reads its settings store.
        Environment.SetEnvironmentVariable(
            ClassicMacIdeSettingsStore.DataDirectoryVariable, dataDirectory);
        var logPath = Path.Combine(dataDirectory, "smoke-test.log");
        void Checkpoint(string stage) => TryWrite(logPath, $"Checking {stage}{Environment.NewLine}");
        var startupOnly = Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_STARTUP_ONLY") == "1";

        try
        {
            if (commandLine.Error is not null)
            {
                throw new InvalidOperationException(commandLine.Error);
            }

            var windows = new List<Window>();
            Checkpoint("Help");
            // The help diagrams are checked first, in a window of their own: the wait would otherwise let the main window's
            // timers run and its "unsaved changes" prompt would block the later steps.
            if (!startupOnly) CheckHelpDiagrams();
            var main = Track(new MainWindow(), windows);
            // Optional: CLASSICSTUDIO_SMOKE_SIZE=<width>x<height> sizes the window (screenshots).
            var size = (Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_SIZE") ?? "").Split('x');
            if (size.Length == 2 && double.TryParse(size[0], out var shotWidth) && double.TryParse(size[1], out var shotHeight))
            {
                main.WindowState = WindowState.Normal;
                main.Width = shotWidth;
                main.Height = shotHeight;
            }

            main.Show();
            Checkpoint("main window startup");
            Pump();
            if (commandLine.ProjectPath is not null)
            {
                Checkpoint("the startup project");
                var opened = main.OpenProjectFromCommandLine(commandLine.ProjectPath);
                Pump();
                if (!opened)
                {
                    throw new InvalidOperationException(
                        $"Could not open project '{commandLine.ProjectPath}'.");
                }
                if (!main.HasBuildableProjectForSmoke())
                {
                    throw new InvalidOperationException("The startup project's editor or build controls were unavailable.");
                }
            }

            if (!main.GameDataLoaded)
            {
                throw new InvalidOperationException("The project's game data did not load.");
            }

            // Optional: CLASSICSTUDIO_SMOKE_TAB=<tab header> selects an editor tab before the screenshot.
            // Optional: CLASSICSTUDIO_SMOKE_SHOT=<file.png> saves the main window.
            var themeId = Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_THEME");
            if (!string.IsNullOrWhiteSpace(themeId))
            {
                main.SelectThemeById(themeId);
                Pump();
            }

            var tabName = Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_TAB");
            if (!string.IsNullOrWhiteSpace(tabName) && !main.SelectEditorByName(tabName))
            {
                throw new InvalidOperationException($"The editor '{tabName}' is not shown in this project.");
            }

            // Optional for the Sound editor: CLASSICSTUDIO_SMOKE_TUNE=1 loads the test tune, CLASSICSTUDIO_SMOKE_MUSICVIEW=0|1|2 picks Pattern / Piano roll / Waveform.
            if (Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_TUNE") == "1" || Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_MUSICVIEW") is not null)
            {
                main.SmokePrepareMusicShot(Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_TUNE") == "1", int.TryParse(Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_MUSICVIEW"), out var view) ? view : 0);
                Pump();
            }

            var shot = Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_SHOT");
            if (!string.IsNullOrWhiteSpace(shot))
            {
                SaveScreenshot(main, shot);
            }
            if (startupOnly)
            {
                main.CloseAfterSmokeTest();
                TryDelete(dataDirectory);
                return 0;
            }

            // The editor, completion and theme checks use a known workspace regardless of the startup sample.
            Checkpoint("the Macintosh designer fixture");
            var mac = DesignerPlatforms.For("mac");
            var fixture = GameWorkspace.CreateProject(mac, "counter", mac.TargetProfiles.Single(p => p.Id == "mac-plus-68k"),
                Path.Combine(dataDirectory, "smoke-designer", "Counter.cmideproj"));
            if (!main.OpensSampleInExpectedEditor(fixture, null))
                throw new InvalidOperationException("The Macintosh Toolbox designer fixture did not open.");
            Pump();

            Checkpoint("the docking layout");
            var dockProblem = main.SelfTestDockLayout();
            Pump();
            if (dockProblem is not null)
            {
                throw new InvalidOperationException("Docking self-test: " + dockProblem);
            }

            Checkpoint("the Window menu");
            var windowProblem = main.SelfTestWindowDropDown(Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_WINDOW_SHOT"));
            Pump();
            if (windowProblem is not null)
            {
                throw new InvalidOperationException("Window drop-down self-test: " + windowProblem);
            }

            Checkpoint("designer history, editing and profiles");
            var historyProblem = main.HasWidgetDesigner ? main.SelfTestHistory() : null;
            Pump();
            if (historyProblem is not null)
            {
                throw new InvalidOperationException("Undo self-test: " + historyProblem);
            }

            var editingProblem = main.HasWidgetDesigner ? main.SelfTestEditing() : null;
            Pump();
            if (editingProblem is not null)
            {
                throw new InvalidOperationException("Editing self-test: " + editingProblem);
            }

            var profileProblem = main.HasWidgetDesigner ? main.SelfTestProfiles() : null;
            Pump();
            if (profileProblem is not null)
            {
                throw new InvalidOperationException("Profile self-test: " + profileProblem);
            }

            var memoryProblem = main.HasWidgetDesigner ? main.SelfTestMemoryReport() : null;
            if (memoryProblem is not null)
            {
                throw new InvalidOperationException("Memory report self-test: " + memoryProblem);
            }

            Checkpoint("the Problems pane and application settings");
            var problemsProblem = main.HasWidgetDesigner ? main.SelfTestProblems() : null;
            Pump();
            if (problemsProblem is not null)
            {
                throw new InvalidOperationException("Problems self-test: " + problemsProblem);
            }

            var appInfoProblem = main.HasWidgetDesigner ? main.SelfTestApplicationInfo() : null;
            Pump();
            if (appInfoProblem is not null)
            {
                throw new InvalidOperationException("Application settings self-test: " + appInfoProblem);
            }

            Checkpoint("platform editors, Help, themes and game tests");
            var editorsProblem = main.SelfTestEditors(dataDirectory) ??
                main.SelfTestSound(Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_SOUND_SHOT")) ??
                main.SelfTestWidgetGallery() ??
                main.SelfTestHelp(Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_HELP_SHOT")) ??
                main.SelfTestTheme(Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_LIGHT_SHOT"),
                    Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_DARK_SHOT")) ??
                main.SelfTestGameTests(dataDirectory, Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_TESTS_SHOT"));
            Pump();
            if (editorsProblem is not null)
            {
                throw new InvalidOperationException("Editors self-test: " + editorsProblem);
            }

            var zoomProblem = main.HasWidgetDesigner ? main.SelfTestZoom() : null;
            Pump();
            if (zoomProblem is not null)
            {
                throw new InvalidOperationException("Zoom self-test: " + zoomProblem);
            }

            var gitFolder = Path.Combine(dataDirectory, "git-check");
            Checkpoint("source control and code assistance");
            ClassicMacIde.Core.GitRepository.Init(gitFolder);
            File.WriteAllText(Path.Combine(gitFolder, "a.c"), "int a;\n");
            var sourceControl = Track(new SourceControlWindow(gitFolder), windows);
            sourceControl.Show();
            Pump();
            if (!sourceControl.HasRepository || sourceControl.ChangeCount != 1)
            {
                throw new InvalidOperationException(
                    $"Source control window showed {sourceControl.ChangeCount} changes (expected 1).");
            }

            var completionProblem = main.SelfTestCompletion();
            if (completionProblem is not null)
            {
                throw new InvalidOperationException("Completion self-test: " + completionProblem);
            }

            var assistantProblem = main.SelfTestAssistantAndFeedback();
            if (assistantProblem is not null)
            {
                throw new InvalidOperationException("Assistant/feedback self-test: " + assistantProblem);
            }

            Checkpoint("the wizards and floppy dialogs");
            var wizard = Track(new NewProjectWindow(), windows);
            wizard.Show();
            if (wizard.SelectedTemplate is null || wizard.SelectedProfile is null)
            {
                throw new InvalidOperationException("New Project wizard has no default selection.");
            }

            var now = DateTimeOffset.Now;
            var sampleRecent = new List<RecentProjectEntry>
            {
                new(@"C:\Projects\Snake\Snake.cmideproj", "Snake", "dos-x86", now.AddHours(-2), true),
                new(@"C:\Projects\Notepad\Notepad.cmideproj", "Notepad", "mac", now.AddDays(-1), true),
                new(@"C:\Projects\Copper\Copper.cmideproj", "Copper", "amiga", now.AddDays(-3), true),
                new(@"C:\Projects\OldGame\OldGame.cmideproj", "OldGame", null, now.AddDays(-9), false),
            };
            var start = Track(new StartWindow(sampleRecent, true), windows);
            start.Show();
            Pump();
            if (start.RecentCount != sampleRecent.Count || start.Icon is null)
            {
                throw new InvalidOperationException("The start wizard did not list the recent projects or has no icon.");
            }

            var startShot = Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_START_SHOT");
            if (!string.IsNullOrWhiteSpace(startShot))
            {
                SaveScreenshot(start, startShot);
            }

            Pump();
            if (wizard.Icon is null)
            {
                throw new InvalidOperationException("Secondary windows have no application icon.");
            }

            var optionsShot = Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_OPTIONS_SHOT");
            var options = Track(new ToolOptionsWindow(new Dictionary<string, string>(), null), windows);
            options.Show();
            Pump();
            if (!string.IsNullOrWhiteSpace(optionsShot))
            {
                SaveScreenshot(options, optionsShot);
            }
            CheckFloppyWindows(options, windows, dataDirectory);

            Track(new HelpWindow(), windows).Show();
            var terminal = Track(new SerialTerminalWindow("COM23", null), windows);
            terminal.Show();
            Pump();
            ((ComboBox)terminal.FindName("TerminalComPortComboBox")).Text = "COM24";
            ((Button)terminal.FindName("RefreshPortsButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (((ComboBox)terminal.FindName("TerminalComPortComboBox")).Text != "COM24" ||
                ((ComboBox)terminal.FindName("BasiliskComPortComboBox")).Text != "COM23")
                throw new InvalidOperationException("Refreshing serial ports erased a configured COM endpoint.");
            var serialShot = Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_SERIAL_PORTS_SHOT");
            if (!string.IsNullOrWhiteSpace(serialShot)) SaveScreenshot(terminal, serialShot);
            Track(new SerialAgentConnectionWindow(), windows).Show();
            Pump();

            foreach (var (platformId, profileId, template, entry) in new (string, string, string, string?)[]
            {
                ("mac", "mac-plus-68k", "spreadsheet", "ss_mac.c"),
                ("mac", "mac-plus-68k", "lvgl-form", null),
                ("dos-x86", "dos-80386-vga", "spreadsheet", "ss_dos.c"),
                ("amiga", "amiga-1200", "hello-window", "main.c"),
                ("archimedes", "arc-a3000", "hello-window", "main.c"),
                ("riscpc", "riscpc-610", "text-screen", "main.c"),
                ("c64", "c128-native-80", "spreadsheet", "main.c"),
                ("c64u", "c64u-elite2", "spreadsheet", "main.c"),
                ("apple2", "apple-iie", "spreadsheet", "main.c"),
                ("cpm-z80", "c128-cpm", "spreadsheet", "main.c"),
                ("atari8", "atari-800xl", "text-screen", "main.c"),
                ("zx-spectrum", "zx-48k", "text-screen", "main.c"),
                ("vic20", "vic20-unexpanded", "text-screen", "main.c"),
                ("atari-st", "atari-st-color", "tos-program", "main.c"),
                ("pet", "pet-4032", "text-screen", "main.c"),
                ("plus4", "plus4-pal", "depot-shift", "main.c"),
                ("oric", "oric-atmos", "text-screen", "main.c"),
                ("bbc", "bbc-b", "text-screen", "main.c"),
                ("cpc", "cpc6128", "spreadsheet", "main.c"),
                ("trs80", "trs80-model4p", "text-screen", "main.c"),
                ("sorcerer", "sorcerer-48k", "text-screen", "main.c"),
                ("osborne1", "osborne1-sd", "spreadsheet", "main.c"),
            })
            {
                Checkpoint($"{platformId}/{template}");
                var platform = DesignerPlatforms.For(platformId);
                var profile = platform.TargetProfiles.Single(candidate => candidate.Id == profileId);
                var file = GameWorkspace.CreateProject(platform, template, profile,
                    Path.Combine(dataDirectory, platformId + "-" + template, "Sample.cmideproj"));
                if (!main.OpensSampleInExpectedEditor(file, entry))
                {
                    throw new InvalidOperationException($"{platformId}/{template} did not open in its editor with Build & Run available.");
                }
            }

            var assetShots = Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_ASSET_SHOTS");
            if (!string.IsNullOrWhiteSpace(assetShots)) Directory.CreateDirectory(assetShots);
            foreach (var (game, editor, file, pane) in new[]
            {
                ("cellar-chase+gfx", EditorIds.Level, "maze.cmlevel", DockIds.LevelTiles),
                ("vector-arena+gfx", EditorIds.Mesh, "ship.cmmesh", DockIds.MeshInspector),
                ("crypt-delve", EditorIds.Generator, "crypt.cmgen", DockIds.GeneratorInspector),
                ("pong-duel", EditorIds.Config, "options.cmcfg", DockIds.ConfigInspector),
            })
            {
                var folder = Path.Combine(dataDirectory, game);
                var project = ExampleGames.Create("mac", game, folder);
                if (!main.OpenProjectFromCommandLine(project)) throw new InvalidOperationException($"Could not open {game}.");
                var asset = GameWorkspace.FindData(folder, "src", file) ?? throw new InvalidOperationException($"Missing {file}.");
                if (!main.OpenGameAssetForSmoke(asset) || !main.ShowIdeWindow(editor))
                    throw new InvalidOperationException($"Could not open {file} in {editor}.");
                Pump();
                if (!main.IsWindowShown(pane)) throw new InvalidOperationException($"The pane {pane} is hidden.");
                if (!string.IsNullOrWhiteSpace(assetShots)) SaveScreenshot(main, Path.Combine(assetShots, editor + ".png"));
            }

            Checkpoint("the Terrain editor");
            {
                var platform = DesignerPlatforms.For("dos-x86");
                var folder = Path.Combine(dataDirectory, "ridgefall");
                var project = GameWorkspace.CreateProject(platform, Core.Platforms.Source.RidgefallProject.TemplateId,
                    platform.TargetProfiles.Single(profile => profile.Id == "dos-80386-vga"), Path.Combine(folder, "Ridge.cmideproj"));
                if (!main.OpenProjectFromCommandLine(project)) throw new InvalidOperationException("Could not open Ridgefall.");
                var asset = GameWorkspace.FindData(folder, "src", "ridgeline.cmterrain") ?? throw new InvalidOperationException("Missing ridgeline.cmterrain.");
                if (!main.OpenGameAssetForSmoke(asset) || !main.ShowIdeWindow(EditorIds.Terrain))
                    throw new InvalidOperationException("Could not open the landscape in the Terrain editor.");
                Pump();
                if (!string.IsNullOrWhiteSpace(assetShots)) SaveScreenshot(main, Path.Combine(assetShots, EditorIds.Terrain + ".png"));
            }

            Checkpoint("window shutdown");
            foreach (var window in windows.AsEnumerable().Reverse())
            {
                if (window == main) main.CloseAfterSmokeTest();
                else window.Close();
            }

            Pump();
            TryDelete(dataDirectory);
            return 0;
        }
        catch (Exception error)
        {
            TryWrite(logPath, "FAIL: " + error + Environment.NewLine);
            return 1;
        }
    }

    internal static void SaveScreenshot(Window window, string path)
    {
        window.UpdateLayout();
        var width = (int)Math.Ceiling(window.ActualWidth);
        var height = (int)Math.Ceiling(window.ActualHeight);
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(
            width, height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(window);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    /// <summary>Walks the setup wizard with a fake tool, so no hardware and no real program is involved.</summary>
    private static void CheckFloppySetup(List<Window> windows, string directory)
    {
        var folder = Directory.CreateDirectory(Path.Combine(directory, "greaseweazle"));
        File.WriteAllBytes(Path.Combine(folder.FullName, "gw.exe"), []);
        var commands = new List<string>();
        var confirmations = 0;
        var wizard = Track(new FloppySetupWindow(ProjectDiskImage.Dos, new FloppyHardwareSettings(),
            new Dictionary<string, string> { ["greaseweazle"] = folder.FullName }, null, run: (command, output, _, _) =>
            {
                commands.Add(string.Join(' ', command.Arguments));
                foreach (var line in command.Arguments[0] switch
                {
                    "info" => new[] { "Host Tools: 1.23", "Device:", "  Model:    Greaseweazle V4", "  Firmware: 1.6" },
                    "rpm" => ["Ar.Mean: 200.02ms = 299.97 RPM"],
                    _ => ["All tracks verified"],
                }) output(line);
                return Task.FromResult(0);
            }, confirm: _ => ++confirmations > 0), windows);
        wizard.Show();
        Pump();
        var buttons = ((DockPanel)wizard.Content).Children.OfType<StackPanel>().Single().Children.OfType<Button>().ToArray();
        void Next()
        {
            buttons[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
        }

        var shot = Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_FLOPPY_SETUP_SHOT");
        if (!string.IsNullOrWhiteSpace(shot)) SaveScreenshot(wizard, shot);
        // The fake runner completes at once, so each check has finished when its task is returned.
        Next();
        Next();
        wizard.DetectAsync().GetAwaiter().GetResult();
        Next();
        wizard.MeasureAsync().GetAwaiter().GetResult();
        wizard.ScratchAsync().GetAwaiter().GetResult();
        Pump();
        Next();
        var summary = string.Join(' ', ((StackPanel)((ContentControl)((ScrollViewer)((DockPanel)wizard.Content).Children
            .OfType<ScrollViewer>().Single()).Content).Content).Children.OfType<TextBlock>().Select(text => text.Text));
        if (commands.Count != 3 || confirmations != 1 || !commands[2].Contains("--tracks=c=0:h=0") ||
            summary.Contains("failed") || summary.Contains("not run") || (string)buttons[1].Content != "Finish")
        {
            throw new InvalidOperationException("The floppy setup wizard did not complete its checks: " + summary);
        }
    }

    private static void CheckFloppyWindows(ToolOptionsWindow options, List<Window> windows, string directory)
    {
        var tabs = ((DockPanel)options.Content).Children.OfType<TabControl>().Single();
        string[] labels = ["Tool directories", "Greaseweazle", "XUM1541", "Code assistance", "Feedback"];
        if (!tabs.Items.OfType<TabItem>().Select(tab => tab.Header as string).SequenceEqual(labels))
        {
            throw new InvalidOperationException("The tabbed Options dialog is missing a settings page.");
        }
        foreach (var tab in tabs.Items.OfType<TabItem>())
        {
            tabs.SelectedItem = tab;
            Pump();
            if (tab.Content is not ScrollViewer { ActualHeight: > 0 })
            {
                throw new InvalidOperationException($"The Options tab '{tab.Header}' did not render.");
            }
        }

        tabs.SelectedIndex = 1;
        Pump();
        var optionsShot = Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_FLOPPY_OPTIONS_SHOT");
        if (!string.IsNullOrWhiteSpace(optionsShot)) SaveScreenshot(options, optionsShot);

        var program = Path.Combine(directory, "Sample.prg");
        File.WriteAllBytes(program, [0x01, 0x08, 0x00, 0x00]);
        var image = ProjectDiskImage.Create("c64", program);
        var toolFolder = Directory.CreateDirectory(Path.Combine(directory, "opencbm"));
        foreach (var executable in new[] { "cbmctrl.exe", "cbmformat.exe", "d64copy.exe" })
            File.WriteAllBytes(Path.Combine(toolFolder.FullName, executable), []);
        var resolver = new ToolDirectoryResolver(new Dictionary<string, string> { ["opencbm"] = toolFolder.FullName }, _ => null);
        var writer = Track(new FloppyWriteWindow(image, "Sample", false,
            options.FloppySettings with { CommodoreFormat = true, CommodoreReset = true }, resolver), windows);
        writer.Show();
        Pump();
        var prepared = Path.Combine(directory, "Prepared.d64");
        writer.PrepareImage(prepared);
        var commandPreview = ((DockPanel)writer.Content).Children.OfType<TextBox>().Single().Text;
        if (writer.Result is null || !File.ReadAllBytes(prepared).AsSpan().SequenceEqual(image.Data) ||
            !commandPreview.Contains("cbmformat.exe") || !commandPreview.Contains("SAMPLE,01") ||
            !commandPreview.Contains("\"reset\"") || !commandPreview.Contains("d64copy.exe"))
        {
            throw new InvalidOperationException("The floppy dialog did not prepare the compiled image.");
        }
        var writerShot = Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_FLOPPY_WRITE_SHOT");
        if (!string.IsNullOrWhiteSpace(writerShot)) SaveScreenshot(writer, writerShot);

        CheckFloppySetup(windows, directory);

        var formats = Track(new FloppyFormatWindow(ProjectDiskImage.ChoicesForPlatform("dos-x86")), windows);
        formats.Show();
        Pump();
        var picker = ((StackPanel)formats.Content).Children.OfType<ComboBox>().Single();
        picker.SelectedItem = ProjectDiskImage.Dos360;
        if (picker.Items.Count != 4 || formats.Format != ProjectDiskImage.Dos360)
            throw new InvalidOperationException("The DOS disk-format picker did not select the 360 KB format.");
        var formatShot = Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_FLOPPY_FORMAT_SHOT");
        if (!string.IsNullOrWhiteSpace(formatShot)) SaveScreenshot(formats, formatShot);

        var commodore = Track(new FloppyFormatWindow(ProjectDiskImage.ChoicesForPlatform("c64"), "Spreadsheet"), windows);
        commodore.Show();
        Pump();
        var commodorePicker = ((StackPanel)commodore.Content).Children.OfType<ComboBox>().Single();
        commodorePicker.SelectedItem = ProjectDiskImage.Commodore1571;
        if (commodorePicker.Items.Count != 3 || commodore.Format != ProjectDiskImage.Commodore1571 ||
            commodore.DiskLabel is not { Name: "SPREADSHEET", Id: "01" })
            throw new InvalidOperationException("The Commodore floppy format or disk label did not load.");
        var commodoreShot = Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_COMMODORE_FORMAT_SHOT");
        if (!string.IsNullOrWhiteSpace(commodoreShot)) SaveScreenshot(commodore, commodoreShot);

        var mac = Track(new FloppyFormatWindow(ProjectDiskImage.ChoicesForPlatform("mac")), windows);
        mac.Show();
        Pump();
        var macPicker = ((StackPanel)mac.Content).Children.OfType<ComboBox>().Single();
        macPicker.SelectedItem = ProjectDiskImage.Macintosh400;
        if (macPicker.Items.Count != 3 || mac.Format != ProjectDiskImage.Macintosh400)
            throw new InvalidOperationException("The Macintosh disk-format picker did not select the 400 KB format.");
        var macShot = Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_MAC_FORMAT_SHOT");
        if (!string.IsNullOrWhiteSpace(macShot)) SaveScreenshot(mac, macShot);
    }

    /// <summary>
    /// The help page must draw its Mermaid diagrams. Skipped when the WebView2 runtime is not installed (the help then
    /// falls back to the plain viewer); fails when the runtime is there but a diagram does not render.
    /// </summary>
    private static void CheckHelpDiagrams()
    {
        var mermaidTopic = HelpWindow.Index.Topics.FirstOrDefault(topic => System.Text.RegularExpressions.Regex.IsMatch(topic.Markdown, "(?m)^```mermaid"));
        var help = new HelpWindow(mermaidTopic?.Id);
        help.Show();
        try
        {
            CheckHelpDiagrams(help, mermaidTopic is not null);
        }
        finally
        {
            help.Close();
        }
    }

    private static void CheckHelpDiagrams(HelpWindow help, bool expectDiagrams)
    {
        var deadline = DateTime.UtcNow.AddSeconds(25);
        while (help.Html is null && DateTime.UtcNow < deadline)
        {
            Pump();
            Thread.Sleep(50);
        }

        if (help.Html is not { } html || !expectDiagrams)
        {
            return;
        }

        while (DateTime.UtcNow < deadline)
        {
            var task = html.MermaidResultAsync();
            while (!task.IsCompleted && DateTime.UtcNow < deadline)
            {
                Pump();
                Thread.Sleep(20);
            }

            if (task.IsCompleted && task.Result is { } result)
            {
                if (result.Diagrams == 0 || result.Errors.Count > 0)
                {
                    throw new InvalidOperationException($"Help diagrams: {result.Diagrams} drawn, errors: {string.Join("; ", result.Errors)}");
                }

                return;
            }

            Pump();
            Thread.Sleep(200);
        }

        throw new InvalidOperationException("The help page did not finish drawing its Mermaid diagrams.");
    }

    private static T Track<T>(T window, List<Window> windows)
        where T : Window
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -32000;
        window.Top = -32000;
        window.ShowInTaskbar = false;
        windows.Add(window);
        return window;
    }

    internal static void Pump() =>
        Application.Current.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, () => { });

    private static void TryDelete(string directory)
    {
        try
        {
            // Git marks object files read-only.
            foreach (var file in Directory.GetFiles(directory, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void TryWrite(string path, string text)
    {
        try
        {
            File.WriteAllText(path, text);
        }
        catch (IOException)
        {
        }
    }
}
