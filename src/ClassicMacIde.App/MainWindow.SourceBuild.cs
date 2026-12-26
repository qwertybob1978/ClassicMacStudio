using System.Diagnostics;
using System.IO;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Toolchains;
using Path = System.IO.Path;

namespace ClassicMacIde.App;

/// <summary>Build and run for the source platforms (C64, Apple II, CP/M Z80, Amiga, Atari 8-bit, ZX Spectrum, VIC-20, Atari ST) through their toolchains and emulators.</summary>
public partial class MainWindow
{
    private static readonly HashSet<string> SourcePlatformIds = new(StringComparer.Ordinal)
    {
        "c64", "c64u", "apple2", "cpm-z80", "amiga", "atari8", "zx-spectrum", "vic20", "atari-st", "msx", "nes", "sms", "gamegear", "lynx", "megadrive", "archimedes", "riscpc", "gameboy", "dos-desktop", "amiga-desktop",
    };

    private bool IsSourcePlatform => SourcePlatformIds.Contains(_platform.Id) || Core.Platforms.Source.RetroMachines.Includes(_platform.Id);

    private static string? FindRepositoryRoot()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
        {
            for (var directory = new DirectoryInfo(start); directory is not null; directory = directory.Parent)
            {
                if (Directory.Exists(Path.Combine(directory.FullName, "platforms")) &&
                    File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx")))
                {
                    return directory.FullName;
                }
            }
        }

        return null;
    }

    /// <summary>Builds the project; returns the plan when the build succeeded, otherwise null. <paramref name="startEmulator"/> is false for "Run on hardware".</summary>
    private async Task<SourceBuildPlan?> BuildSourcePlatformAsync(bool startEmulator = true)
    {
        if (_projectFilePath is null || TargetProfileSelector.SelectedItem is not MacTargetProfile profile)
        {
            return null;
        }

        var repositoryRoot = FindRepositoryRoot();
        if (repositoryRoot is null)
        {
            StatusText.Text = "Could not find the repository folder that holds .local-tools.";
            return null;
        }

        var projectDirectory = Path.GetDirectoryName(_projectFilePath)!;
        var plan = IsBasicProject
            ? CreateBasicPlan(profile.Id, repositoryRoot)
            : SourceBuildPlan.Create(
                _platform.Id,
                profile.Id,
                Path.GetFileNameWithoutExtension(_projectFilePath),
                projectDirectory,
                repositoryRoot);
        if (plan is null)
        {
            return null;
        }

        if (!plan.CanBuild)
        {
            AppendBuildOutput("Cannot build, missing: " + string.Join("; ", plan.Missing));
            StatusText.Text = $"{_platform.DisplayName}: the toolchain is incomplete (see Output).";
            return null;
        }

        BuildRunButton.IsEnabled = false;
        BuildTestButton.IsEnabled = false;
        try
        {
            Directory.CreateDirectory(Path.Combine(projectDirectory, "build"));
            foreach (var copy in plan.Copies)
            {
                File.Copy(copy.Source, copy.Destination, overwrite: true);
            }

            foreach (var file in plan.Files)
            {
                File.WriteAllText(file.Path, file.Content);
            }

            AppendBuildOutput($"Building {_platform.DisplayName} project...");
            foreach (var step in plan.Steps)
            {
                var exitCode = await RunToolStepAsync(step);
                if (exitCode != 0)
                {
                    StatusText.Text = $"Build failed ({Path.GetFileName(step.FileName)} exit code {exitCode}).";
                    return null;
                }
            }

            foreach (var action in plan.PostSteps ?? [])
            {
                action();
            }

            StatusText.Text = $"Built {Path.GetFileName(plan.ProgramPath)}.";
            _lastSourcePlan = plan;
            if (!startEmulator || plan.RunnerPlatformId is null)
            {
                return plan;
            }

            // DOS has two emulators: the one chosen in the toolbar.
            var runner = EmulatorRunners.All.FirstOrDefault(item => item.PlatformId == plan.RunnerPlatformId && item.Supports(profile) &&
                (item.PlatformId != "dos-x86" || item.Id == (UsePcem ? "pcem" : "dosbox-x")));
            var executable = runner?.Locate(repositoryRoot);
            if (runner is null || executable is null)
            {
                AppendBuildOutput($"Built, but no emulator found for {_platform.DisplayName}.");
                return plan;
            }

            var launch = runner.CreateLaunch(executable, new EmulatorRunRequest(projectDirectory, plan.EmulatorPath, profile, plan.SystemDiskPath, CartridgePath: plan.CartridgePath));
            var start = new ProcessStartInfo(launch.FileName) { WorkingDirectory = launch.WorkingDirectory, UseShellExecute = false };
            foreach (var argument in launch.Arguments)
            {
                start.ArgumentList.Add(argument);
            }

            Process.Start(start);
            AppendBuildOutput($"Started {runner.DisplayName}.");
            StatusText.Text = $"Running in {runner.DisplayName}.";
            if (_platform.Id == PlatformFamily.UltimateId)
            {
                AppendBuildOutput("VICE does not emulate the Ultimate's turbo registers: the program runs at 1 MHz here (use warp to test speed). Run on hardware to measure the real clock.");
            }

            return plan;
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            StatusText.Text = "Build failed: " + error.Message;
            return null;
        }
        finally
        {
            UpdateBuildRunAvailability();
            RefreshProjectTree();
        }
    }

    private async Task<int> RunToolStepAsync(ToolCommand step)
    {
        var start = new ProcessStartInfo(step.FileName)
        {
            WorkingDirectory = step.WorkingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = step.StdinFile is not null,
        };
        foreach (var argument in step.Arguments)
        {
            start.ArgumentList.Add(argument);
        }

        foreach (var (key, value) in step.Environment ?? new Dictionary<string, string>())
        {
            start.Environment[key] = value;
        }

        AppendBuildOutput("> " + Path.GetFileName(step.FileName) + " " + string.Join(' ', step.Arguments));
        using var process = Process.Start(start)!;
        process.OutputDataReceived += (_, args) => AppendFromTool(args.Data);
        process.ErrorDataReceived += (_, args) => AppendFromTool(args.Data);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (step.StdinFile is not null)
        {
            await using var input = File.OpenRead(step.StdinFile);
            await input.CopyToAsync(process.StandardInput.BaseStream);
            process.StandardInput.Close();
        }

        await process.WaitForExitAsync();
        return process.ExitCode;
    }

    private void AppendFromTool(string? line)
    {
        if (line is not null)
        {
            Dispatcher.Invoke(() => AppendBuildOutput(line));
        }
    }
}
