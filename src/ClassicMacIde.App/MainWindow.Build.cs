using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms.Emulators;
using ICSharpCode.AvalonEdit.Highlighting;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace ClassicMacIde.App;

/// <summary>Build &amp; Run / Test and emulator control.</summary>
public partial class MainWindow
{
    private async void BuildRunButton_Click(object sender, RoutedEventArgs e) =>
        await BuildFormAsync(runTests: false);

    private async void BuildTestButton_Click(object sender, RoutedEventArgs e) =>
        await BuildFormAsync(runTests: true);

    private void MiniVmacMenuItem_Click(object sender, RoutedEventArgs e)
    {
        _selectedEmulator = MacEmulator.MiniVmac;
        MiniVmacMenuItem.IsChecked = true;
        BasiliskIIMenuItem.IsChecked = false;
        UpdateBuildRunAvailability();
        StatusText.Text = "Mini vMac is selected; Build & Run/Test supports the Mac SE and Mac Plus profiles.";
    }

    private void BasiliskIIMenuItem_Click(object sender, RoutedEventArgs e)
    {
        _selectedEmulator = MacEmulator.BasiliskII;
        MiniVmacMenuItem.IsChecked = false;
        BasiliskIIMenuItem.IsChecked = true;
        UpdateBuildRunAvailability();
        StatusText.Text =
            "Basilisk II is selected; Build & Run supports the Color Classic and PowerBook 165c profiles.";
    }

    private bool UsePcem => _settings.DosEmulator == "pcem";

    private void DosEmulatorMenuItem_Click(object sender, RoutedEventArgs e)
    {
        _settings = _settings with { DosEmulator = ReferenceEquals(sender, PcemMenuItem) ? "pcem" : "dosbox-x" };
        _settingsStore.Save(_settings);
        ApplyPlatformRelevance();
        StatusText.Text = UsePcem ? "Build & Run starts DOS programs in PCem." : "Build & Run starts DOS programs in DOSBox-X.";
    }

    /// <summary>Starts the freshly built DOS program in PCem.</summary>
    private void RunInPcem(string projectDirectory, MacTargetProfile profile)
    {
        var runner = new PcemRunner();
        var executable = runner.Locate(FindRepositoryRoot() ?? projectDirectory);
        if (executable is null)
        {
            AppendBuildOutput("Built, but PCem was not found. Set Tools > Options > PCem.");
            StatusText.Text = "DOS build finished; PCem was not found.";
            return;
        }

        try
        {
            var launch = runner.CreateLaunch(executable, new EmulatorRunRequest(
                projectDirectory, Path.Combine(projectDirectory, "build", CurrentProjectHasSource(Core.Sound.DosTrackerProject.PlayerFile)
                    ? Core.Sound.DosTrackerProject.ProgramName
                    : CurrentProjectHasSource(Core.Platforms.Source.RidgefallProject.EngineFile)
                        ? Core.Platforms.Source.RidgefallProject.ProgramName : "FRTOSGUI.EXE"), profile, SoundCardId: SelectedSoundCardId));
            var start = new ProcessStartInfo(launch.FileName) { WorkingDirectory = launch.WorkingDirectory, UseShellExecute = false };
            foreach (var argument in launch.Arguments)
            {
                start.ArgumentList.Add(argument);
            }

            using var process = Process.Start(start);
            AppendBuildOutput("Started PCem with " + string.Join(' ', launch.Arguments));
            StatusText.Text = "Running in PCem.";
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            AppendBuildOutput("PCem: " + error.Message);
            StatusText.Text = "DOS build finished; PCem did not start (see Output).";
        }
    }

    private async Task BuildFormAsync(bool runTests)
    {
        if (_platform.Id != "mac")
        {
            await BuildNonMacAsync(runTests);
            return;
        }

        if (TargetProfileSelector.SelectedItem is not MacTargetProfile profile ||
            !MacBuildRunCommand.IsSupportedCombination(profile, _selectedEmulator))
        {
            StatusText.Text = _selectedEmulator == MacEmulator.MiniVmac
                ? "Mini vMac is configured for the Mac SE and Mac Plus profiles."
                : "Basilisk II is configured for the Color Classic and PowerBook 165c profiles.";
            return;
        }
        var standaloneGame = CurrentProjectIsStandaloneGame(MacProjectSourceWriter.StandaloneGameBackend);
        var lvglForm = CurrentProjectIsLvglForm;
        if (runTests && (standaloneGame || lvglForm))
        {
            StatusText.Text = "Use Build & Run for a standalone game or an LVGL form.";
            return;
        }
        if (runTests && _selectedEmulator != MacEmulator.MiniVmac)
        {
            StatusText.Text = "Build & Test is supported only with Mini vMac.";
            return;
        }
        if (_projectFilePath is null && _controls.Count == 0)
        {
            StatusText.Text = "Add at least one widget to the form before building it.";
            return;
        }
        if (_codeFileDirty && !SaveCurrentCodeFile())
        {
            return;
        }
        if (_projectFilePath is not null && (_projectDirty || HasWorkspaceChanges()) && !SaveCurrentProject())
        {
            return;
        }

        BuildRunButton.IsEnabled = false;
        BuildTestButton.IsEnabled = false;
        StopEmulatorButton.IsEnabled = false;
        _emulatorProcessId = null;
        _emulatorProcessName = null;
        BuildOutput.Clear();
        SetBuildOutputVisible(true);
        StatusText.Text = "Starting the Retro68 build...";
        try
        {
            var workspaceRoot = FindWorkspaceRoot();
            var bootSetup = MacBootDisks.Select(
                profile.Id,
                MacBootDisks.ResolveImagesRoot(ToolDirectories.CreateResolver(workspaceRoot), workspaceRoot));
            if (!bootSetup.IsComplete)
            {
                AppendBuildOutput(bootSetup.Error!);
                if (runTests)
                {
                    StatusText.Text = "Build & Test needs a compatible System disk and ROM. See Output.";
                    return;
                }
            }

            var scriptPath = Path.Combine(
                workspaceRoot,
                "scripts",
                "windows",
                "build-and-run-mac-se.ps1");
            var temporaryProjectDirectory = Path.Combine(
                workspaceRoot,
                ".local-tools",
                "designer-form");
            var projectRoot = _projectFilePath is null
                ? null
                : Path.GetDirectoryName(_projectFilePath);
            var sourceDirectory = projectRoot is null
                ? Path.Combine(temporaryProjectDirectory, "source")
                : Path.Combine(projectRoot, ProjectSourceFolder);
            var buildDirectory = projectRoot is null
                ? Path.Combine(temporaryProjectDirectory, "build")
                : MacBuildCleaner.BuildDirectoryFor(_projectFilePath!);
            var generatedForm = standaloneGame || lvglForm ? null : MacFormCodeGenerator.Generate(
                profile,
                "DesignerForm",
                FormTitle.Text,
                _formTypeName,
                _controls.Select(control => control.Model).ToArray(),
                _widgetRegistry,
                _nonVisualComponents,
                _componentRegistry,
                _formProperties,
                _applicationInfo);
            string? testRequestPath = null;
            string? telemetryPath = null;
            if (runTests)
            {
                var bridgeDirectory = Path.Combine(
                    temporaryProjectDirectory,
                    "bridge");
                Directory.CreateDirectory(bridgeDirectory);
                var runId = Guid.NewGuid().ToString("N");
                testRequestPath = Path.Combine(bridgeDirectory, $"request-{runId}.txt");
                telemetryPath = Path.Combine(bridgeDirectory, $"telemetry-{runId}.txt");
                var commands = MacGuestTestVerifier.CreateCommands(
                    _controls.Select(control => control.Model),
                    _widgetRegistry);
                File.WriteAllText(
                    testRequestPath,
                    MacTestBridgeProtocol.SerializeRequest(commands),
                    Encoding.ASCII);
            }

            var rewritten = lvglForm
                ? ClassicMacIde.Core.Platforms.Source.MacLvglForm.WriteSources(
                    new ClassicMacProject(
                        "DesignerForm", profile.Id, FormTitle.Text, _controls.Select(control => control.Model),
                        _formTypeName, null, _formProperties, null),
                    sourceDirectory)
                : generatedForm is null
                    ? MacProjectSourceWriter.WriteStandaloneGameBuild(sourceDirectory, "DesignerForm")
                    : MacProjectSourceWriter.WriteGeneratedFiles(generatedForm, sourceDirectory);
            AppendBuildOutput(
                rewritten.Count == 0
                    ? "Generated sources are unchanged."
                    : $"Generated sources updated: {string.Join(", ", rewritten)}.");
            RefreshProjectTree();
            var processStart = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                WorkingDirectory = workspaceRoot,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            foreach (var argument in MacBuildRunCommand.CreatePowerShellArguments(
                profile,
                scriptPath,
                sourceDirectory,
                buildDirectory,
                "DesignerForm",
                testRequestPath,
                telemetryPath,
                _selectedEmulator,
                basiliskSerialA: _selectedEmulator == MacEmulator.BasiliskII
                    ? _basiliskSerialA
                    : null,
                basiliskSerialB: _selectedEmulator == MacEmulator.BasiliskII
                    ? _basiliskSerialB
                    : null,
                diskImagePath: bootSetup.DiskPath,
                romImagePath: bootSetup.RomPath))
            {
                processStart.ArgumentList.Add(argument);
            }
            if (!bootSetup.IsComplete)
            {
                processStart.ArgumentList.Add("-BuildOnly");
            }

            foreach (var (variable, value) in ToolDirectories.MacScriptEnvironment())
            {
                processStart.Environment[variable] = value;
            }

            if (ToolDirectories.WslDistribution is { } distribution && distribution != "Ubuntu")
            {
                processStart.ArgumentList.Add("-WslDistribution");
                processStart.ArgumentList.Add(distribution);
            }
            processStart.ArgumentList.Add("-Retro68Toolchain");
            processStart.ArgumentList.Add(ToolDirectories.Retro68Toolchain);

            using var process = new Process { StartInfo = processStart };
            process.OutputDataReceived += (_, args) =>
            {
                if (args.Data is not null)
                {
                    Dispatcher.InvokeAsync(() =>
                    {
                        AppendBuildOutput(args.Data);
                        TrackEmulatorProcess(args.Data);
                    });
                }
            };
            process.ErrorDataReceived += (_, args) =>
            {
                if (args.Data is not null)
                {
                    Dispatcher.InvokeAsync(() => AppendBuildOutput($"ERROR: {args.Data}"));
                }
            };

            _buildRunStartedAt = DateTime.Now;
            if (!process.Start())
            {
                throw new InvalidOperationException("The PowerShell build process did not start.");
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            await process.WaitForExitAsync();
            process.WaitForExit();
            ShowBuildProblems(BuildOutput.Text);

            if (process.ExitCode != 0)
            {
                StatusText.Text =
                    $"Build/run failed (exit code {process.ExitCode}). See output below.";
                return;
            }

            await ShowMemoryReportAsync(buildDirectory);

            if (runTests)
            {
                var telemetry = MacTestBridgeProtocol.ParseResponse(
                    File.ReadAllText(telemetryPath!, Encoding.ASCII));
                DisplayTestTelemetry(telemetry, FormTitle.Text);
            }
            else
            {
                StatusText.Text = "Build finished. See Output for the application disk and emulator status.";
            }
        }
        catch (Win32Exception error)
        {
            AppendBuildOutput(error.Message);
            StatusText.Text = "Could not start the Windows build process.";
        }
        catch (IOException error)
        {
            AppendBuildOutput(error.Message);
            StatusText.Text = "Could not access a build or telemetry file.";
        }
        catch (InvalidOperationException error)
        {
            AppendBuildOutput(error.Message);
            StatusText.Text = "Build & Run could not start.";
        }
        catch (ArgumentException error)
        {
            AppendBuildOutput(error.Message);
            StatusText.Text = "The current form cannot be generated for this target.";
        }
        catch (FormatException error)
        {
            AppendBuildOutput(error.Message);
            StatusText.Text = "The guest returned malformed or incomplete telemetry.";
        }
        finally
        {
            _emulatorProcessId = null;
            _emulatorProcessName = null;
            StopEmulatorButton.IsEnabled = false;
            UpdateBuildRunAvailability();
        }
    }

    private async void StopEmulatorButton_Click(object sender, RoutedEventArgs e)
    {
        if (_emulatorProcessId is not int processId)
        {
            return;
        }

        try
        {
            using var emulator = Process.GetProcessById(processId);
            if (_emulatorProcessName is null ||
                !string.Equals(
                    emulator.ProcessName,
                    _emulatorProcessName,
                    StringComparison.OrdinalIgnoreCase) ||
                emulator.StartTime < _buildRunStartedAt)
            {
                throw new InvalidOperationException(
                    "The tracked process is not the emulator instance launched by this run.");
            }

            StopEmulatorButton.IsEnabled = false;
            StatusText.Text = $"Stopping {_emulatorProcessName}...";
            if (!emulator.CloseMainWindow())
            {
                emulator.Kill();
            }
            else
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                try
                {
                    await emulator.WaitForExitAsync(timeout.Token);
                }
                catch (OperationCanceledException)
                {
                    if (!emulator.HasExited)
                    {
                        emulator.Kill();
                    }
                }
            }

            if (!emulator.HasExited)
            {
                await emulator.WaitForExitAsync();
            }
        }
        catch (ArgumentException error)
        {
            _emulatorProcessId = null;
            _emulatorProcessName = null;
            StopEmulatorButton.IsEnabled = false;
            AppendBuildOutput(error.Message);
            StatusText.Text = "The tracked emulator process has already exited.";
        }
        catch (InvalidOperationException error)
        {
            AppendBuildOutput(error.Message);
            StatusText.Text = "Could not safely stop the tracked emulator process.";
        }
        catch (Win32Exception error)
        {
            AppendBuildOutput(error.Message);
            StatusText.Text = "Windows could not stop the emulator process.";
        }
        catch (UnauthorizedAccessException error)
        {
            AppendBuildOutput(error.Message);
            StatusText.Text = "Windows denied access to the emulator process.";
        }
    }

    private void TrackEmulatorProcess(string line)
    {
        var (prefix, processName) = line.StartsWith(
                "Mini vMac process ID: ",
                StringComparison.Ordinal)
            ? ("Mini vMac process ID: ", "Mini vMac")
            : line.StartsWith("Basilisk II process ID: ", StringComparison.Ordinal)
                ? ("Basilisk II process ID: ", "BasiliskII")
                : (string.Empty, string.Empty);
        if (prefix.Length == 0 ||
            !int.TryParse(
                line.AsSpan(prefix.Length),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var processId) ||
            processId <= 0)
        {
            return;
        }

        _emulatorProcessId = processId;
        _emulatorProcessName = processName;
        StopEmulatorButton.IsEnabled = true;
    }

    private void DisplayTestTelemetry(
        MacTestTelemetry telemetry,
        string expectedFormTitle)
    {
        var errors = MacGuestTestVerifier.Verify(
            telemetry,
            expectedFormTitle,
            _controls.Select(control => control.Model).ToArray(),
            _widgetRegistry);

        AppendBuildOutput(
            $"Guest form: {telemetry.FormTitle}; " +
            $"{telemetry.Controls.Count} control(s); " +
            $"{telemetry.Events.Count} event(s).");
        foreach (var error in errors)
        {
            AppendBuildOutput($"TEST ERROR: {error}");
        }

        StatusText.Text = errors.Count == 0
            ? "Build & Test passed: guest widget metadata and handlers were verified."
            : $"Build & Test failed with {errors.Count} error(s). See output below.";
    }

    private void AppendBuildOutput(string line)
    {
        BuildOutput.AppendText($"{line}{Environment.NewLine}");
        BuildOutput.ScrollToEnd();
        if (line.Contains("Build succeeded:", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("Starting the Mini vMac emulator", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("Starting Basilisk II", StringComparison.OrdinalIgnoreCase))
        {
            StatusText.Text = line;
        }
    }

    private static string FindWorkspaceRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            var scriptPath = Path.Combine(
                directory.FullName,
                "scripts",
                "windows",
                "build-and-run-mac-se.ps1");
            if (File.Exists(scriptPath))
            {
                return directory.FullName;
            }
        }

        throw new IOException(
            "Could not find scripts/windows/build-and-run-mac-se.ps1 in the workspace.");
    }

    /// <summary>Non-Mac platforms: write the generated sources next to the project.</summary>
    private bool GenerateNonMacSources(bool quiet = false)
    {
        if (_projectFilePath is null ||
            TargetProfileSelector.SelectedItem is not MacTargetProfile profile)
        {
            StatusText.Text = "Save the project first; generated sources are written next to it.";
            return false;
        }

        var project = new ClassicMacProject(
            Path.GetFileNameWithoutExtension(_projectFilePath),
            profile.Id,
            FormTitle.Text,
            _controls.Select(control => control.Model),
            _formTypeName,
            _nonVisualComponents,
            _formProperties,
            _applicationInfo,
            _platform.Id)
        {
            Language = _projectLanguage,
        };
        IReadOnlyList<string> written;
        try
        {
            written = _platform.WriteGeneratedSources(project, Path.GetDirectoryName(_projectFilePath)!);
        }
        catch (Exception error) when (error is InvalidDataException or IOException or System.Text.Json.JsonException or ArgumentException)
        {
            StatusText.Text = error.Message;
            AppendBuildOutput(error.Message);
            return false;
        }
        if (quiet)
        {
            return true;
        }

        AppendBuildOutput(
            written.Count == 0
                ? "Generated sources are unchanged."
                : "Generated: " + string.Join(", ", written));
        StatusText.Text =
            $"{_platform.DisplayName}: sources generated ({written.Count} file(s) changed). " +
            "Building for this platform needs its toolchain.";
        RefreshProjectTree();
        return true;
    }

    /// <summary>Generates the sources, then builds (and, with Test, smoke-tests) with the platform toolchain.</summary>
    private async Task BuildNonMacAsync(bool smokeTest)
    {
        if (!GenerateNonMacSources())
        {
            return;
        }

        // A BASIC program builds the same way on every platform, DOS included.
        if (IsSourcePlatform || IsBasicProject)
        {
            await BuildSourcePlatformAsync();
            return;
        }

        if (_platform.Id != "dos-x86" ||
            TargetProfileSelector.SelectedItem is not MacTargetProfile dosProfile ||
            !(dosProfile.BuildSupported || CurrentProjectIsStandaloneGame("retro_game_dos.c")))
        {
            StatusText.Text = "Sources generated. This target has no build toolchain yet.";
            return;
        }

        var buildProfile = (MacTargetProfile)TargetProfileSelector.SelectedItem;
        var tools = Core.Platforms.Dos.DosToolchain.Locate([AppContext.BaseDirectory, Environment.CurrentDirectory]);
        var missingTools = tools.GetMissing(requiresKernel: !CurrentProjectIsStandaloneGame("retro_game_dos.c"));
        if (missingTools.Count != 0)
        {
            AppendBuildOutput("Cannot build, missing: " + string.Join("; ", missingTools));
            StatusText.Text = "Sources generated; the DOS toolchain is incomplete (see Output).";
            return;
        }

        var start = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in new[]
        {
            "-NoProfile", "-ExecutionPolicy", "Bypass", "-File",
            Path.Combine(tools.RuntimeDirectory!, "build-and-run.ps1"),
            "-ProjectDirectory", Path.GetDirectoryName(_projectFilePath)!,
        })
        {
            start.ArgumentList.Add(argument);
        }

        if (smokeTest)
        {
            start.ArgumentList.Add("-SmokeTest");
        }

        start.Environment["WATCOM"] = tools.WatcomDirectory!;
        if (tools.KernelDirectory is not null)
        {
            start.Environment["FREERTOS_KERNEL"] = tools.KernelDirectory;
        }
        start.Environment["FREERTOSX86_DISPLAY"] = Core.Platforms.Dos.PcemInstall.DisplayBackendFor(buildProfile);
        var pcem = UsePcem && !smokeTest;
        if (pcem)
        {
            start.ArgumentList.Add("-NoLaunch");
        }

        if (tools.DosboxPath is not null)
        {
            start.Environment["DOSBOX_X"] = tools.DosboxPath;
        }

        BuildRunButton.IsEnabled = false;
        BuildTestButton.IsEnabled = false;
        AppendBuildOutput(smokeTest ? "DOS build and smoke test..." : "DOS build and run...");
        try
        {
            using var process = Process.Start(start)!;
            process.OutputDataReceived += (_, args) =>
            {
                if (args.Data is not null)
                {
                    Dispatcher.Invoke(() => AppendBuildOutput(args.Data));
                }
            };
            process.ErrorDataReceived += (_, args) =>
            {
                if (args.Data is not null)
                {
                    Dispatcher.Invoke(() => AppendBuildOutput(args.Data));
                }
            };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            await process.WaitForExitAsync();
            StatusText.Text = process.ExitCode == 0
                ? "DOS build finished."
                : $"DOS build failed (exit code {process.ExitCode}).";
            if (pcem && process.ExitCode == 0)
            {
                RunInPcem(Path.GetDirectoryName(_projectFilePath)!, buildProfile);
            }
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            StatusText.Text = "Could not start the DOS build: " + error.Message;
        }
        finally
        {
            UpdateBuildRunAvailability();
        }
    }

    private bool CurrentProjectHasSource(string name) =>
        _projectFilePath is not null &&
        File.Exists(Path.Combine(Path.GetDirectoryName(_projectFilePath)!, ProjectSourceFolder, name));

    /// <summary>
    /// True for a standalone portable game: its character backend (<paramref name="textBackend"/>) or, for the
    /// graphical variant, any retro_gfx_&lt;platform&gt;.c backend is in the source folder.
    /// </summary>
    private bool CurrentProjectIsStandaloneGame(string textBackend)
    {
        if (CurrentProjectHasSource(textBackend) || CurrentProjectHasSource("ss_mac.c") || CurrentProjectHasSource("ss_dos.c") ||
            CurrentProjectHasSource(MacProjectSourceWriter.WordProcessorBackend) || CurrentProjectHasSource("wp_dos_text.c") ||
            CurrentProjectHasSource(Core.Sound.DosTrackerProject.PlayerFile) ||
            CurrentProjectHasSource(Core.Platforms.Source.RidgefallProject.EngineFile))
        {
            return true;
        }

        var sourceDirectory = _projectFilePath is null
            ? null
            : Path.Combine(Path.GetDirectoryName(_projectFilePath)!, ProjectSourceFolder);
        return sourceDirectory is not null && Directory.Exists(sourceDirectory) &&
            Directory.EnumerateFiles(sourceDirectory, "retro_gfx_*.c").Any();
    }

    private void UpdateBuildRunAvailability()
    {
        UpdateBuildRunAvailabilityCore();
        ApplyPlatformRelevance();
    }

    private void UpdateBuildRunAvailabilityCore()
    {
        if (_platform.Id != "mac")
        {
            BuildRunButton.IsEnabled = _projectFilePath is not null &&
                (IsSourcePlatform || IsBasicProject || TargetProfileSelector.SelectedItem is MacTargetProfile { BuildSupported: true } ||
                CurrentProjectIsStandaloneGame("retro_game_dos.c"));
            BuildTestButton.IsEnabled = false; // DOS smoke test is not reliable yet (see platforms/dos/README.md)
            return;
        }

        var standaloneGame = CurrentProjectIsStandaloneGame(MacProjectSourceWriter.StandaloneGameBackend);
        var isAvailable =
            (_projectFilePath is not null || _controls.Count > 0) &&
            TargetProfileSelector.SelectedItem is MacTargetProfile selected &&
            MacBuildRunCommand.IsSupportedCombination(selected, _selectedEmulator);
        BuildRunButton.IsEnabled = isAvailable;
        BuildTestButton.IsEnabled =
            !standaloneGame && !CurrentProjectIsLvglForm && _controls.Count > 0 &&
            _selectedEmulator == MacEmulator.MiniVmac &&
            TargetProfileSelector.SelectedItem is MacTargetProfile { SupportsBuildAndTest: true };
    }
}
