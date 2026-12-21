using System.Diagnostics;
using System.Text;
using ClassicMacIde.Core;
using Xunit.Sdk;

namespace ClassicMacIde.Core.Tests;

/// <summary>
/// Locates the emulator, ROM and System 7 disk Build &amp; Test needs. Emulator
/// tests are skipped on machines without them; set CMS_REQUIRE_EMULATOR=1 to
/// make that a failure. They open a real Mini vMac window for each run.
/// </summary>
public static class GuestEmulator
{
    public const string ProfileId = "mac-plus-68k";

    public static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }

    public static string? SkipReason
    {
        get
        {
            if (RetroToolchain.SkipReason is { } retro)
            {
                return retro;
            }

            var root = RepoRoot();
            var missing = new[]
            {
                ".local-tools/emulators/MiniVmac-Plus/Mini vMac.exe",
                "images/128KB ROMs/1986-03 - 4D1F8172 - MacPlus v3.ROM",
            }.Where(path => !File.Exists(Path.Combine(root, path))).ToList();
            if (!File.Exists(Path.Combine(root, "images", "OS_755_2GB.dsk")) &&
                !File.Exists(Path.Combine(root, "images", "System7_0_1.img")))
            {
                missing.Add("images/System7_0_1.img");
            }

            return missing.Count == 0 || Environment.GetEnvironmentVariable("CMS_REQUIRE_EMULATOR") == "1"
                ? null
                : "Emulator prerequisites missing: " + string.Join(", ", missing);
        }
    }

    /// <summary>Generates, builds, runs and tests a project in Mini vMac; returns the verification errors and the guest screenshot path.</summary>
    public static (IReadOnlyList<string> Errors, string Screenshot, string Log) Run(
        ClassicMacProject project,
        string sampleSourceDirectory,
        string label,
        IReadOnlyList<MacTestCommand>? commands = null,
        IReadOnlyList<string>? expectedTexts = null)
    {
        var root = RepoRoot();
        var work = Path.Combine(root, ".local-tools", "emulator-tests", label);
        if (Directory.Exists(work))
        {
            Directory.Delete(work, recursive: true);
        }

        var source = Path.Combine(work, "src");
        Directory.CreateDirectory(source);
        if (Directory.Exists(sampleSourceDirectory))
        {
            foreach (var file in Directory.GetFiles(sampleSourceDirectory))
            {
                var name = Path.GetFileName(file);
                if (name.StartsWith("designer_form", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("CMakeLists.txt", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                File.Copy(file, Path.Combine(source, name));
            }
        }

        var widgets = ClassicMacWidgetCatalog.CreateRegistry();
        MacProjectSourceWriter.Write(
            project, source, "DesignerForm", widgets, ClassicMacNonVisualComponentCatalog.CreateRegistry());

        var request = Path.Combine(work, "request.txt");
        File.WriteAllText(
            request,
            MacTestBridgeProtocol.SerializeRequest(
                commands ?? MacGuestTestVerifier.CreateCommands(project.Controls, widgets)),
            Encoding.ASCII);
        var telemetryPath = Path.Combine(work, "telemetry.txt");
        var screenshot = Path.Combine(work, "guest.bmp");
        var profile = MacTargetProfiles.All.Single(p => p.Id == ProfileId);

        var info = new ProcessStartInfo("powershell.exe")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in MacBuildRunCommand.CreatePowerShellArguments(
                     profile,
                     Path.Combine(root, "scripts", "windows", "build-and-run-mac-se.ps1"),
                     source,
                     Path.Combine(work, "build"),
                     "DesignerForm",
                     request,
                     telemetryPath))
        {
            info.ArgumentList.Add(argument);
        }

        info.ArgumentList.Add("-GuestScreenshotPath");
        info.ArgumentList.Add(screenshot);
        using var process = Process.Start(info)!;
        var log = new StringBuilder();
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) { lock (log) { log.AppendLine(e.Data); } } };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) { lock (log) { log.AppendLine("ERR " + e.Data); } } };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (!process.WaitForExit(TimeSpan.FromMinutes(6)))
        {
            process.Kill(entireProcessTree: true);
            return (["Timed out waiting for the emulator run."], screenshot, log.ToString());
        }

        process.WaitForExit();
        if (process.ExitCode != 0 || !File.Exists(telemetryPath))
        {
            return ([$"Run failed with exit code {process.ExitCode}."], screenshot, log.ToString());
        }

        var telemetry = MacTestBridgeProtocol.ParseResponse(File.ReadAllText(telemetryPath, Encoding.ASCII));
        var errors = MacGuestTestVerifier.Verify(telemetry, project.FormTitle, project.Controls, widgets).ToList();
        if (expectedTexts is not null)
        {
            var actual = telemetry.Texts.Select(reading => reading.Text).ToArray();
            if (!actual.SequenceEqual(expectedTexts))
            {
                errors.Add($"Text readings differ: expected [{string.Join(" | ", expectedTexts)}], guest reported [{string.Join(" | ", actual)}].");
            }
        }

        return (errors, screenshot, log.ToString());
    }
}

/// <summary>A fact that is skipped when the emulator prerequisites are unavailable.</summary>
public sealed class EmulatorFactAttribute : FactAttribute
{
    public EmulatorFactAttribute() => Skip = GuestEmulator.SkipReason;
}

/// <summary>A theory that is skipped when the emulator prerequisites are unavailable.</summary>
public sealed class EmulatorTheoryAttribute : TheoryAttribute
{
    public EmulatorTheoryAttribute() => Skip = GuestEmulator.SkipReason;
}

/// <summary>
/// Builds each shipped sample, runs it in an emulated Mac Plus under System 7,
/// clicks every interactive control through the test mailbox and checks that the
/// guest reports the designed widgets and handled events.
/// </summary>
[Collection("Emulator")]
public class EmulatorGuestTests
{
    public static IEnumerable<object[]> Samples() =>
    [
        ["tutorial/samples/notepad/Notepad.cmideproj"],
        ["tutorial/samples/text-adventure/TextAdventure.cmideproj"],
    ];

    [EmulatorTheory]
    [MemberData(nameof(Samples))]
    public void SampleRunsInTheEmulatedMacAndHandlesEveryClick(string relativePath)
    {
        var root = GuestEmulator.RepoRoot();
        var projectPath = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        var project = ClassicMacProjectSerializer.Load(
            projectPath, ClassicMacWidgetCatalog.CreateRegistry());

        var (errors, screenshot, log) = GuestEmulator.Run(
            project,
            Path.Combine(Path.GetDirectoryName(projectPath)!, "src"),
            Path.GetFileNameWithoutExtension(projectPath));

        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors) + Environment.NewLine + log);
        Assert.True(File.Exists(screenshot), "The guest screen was not captured.");
    }

    public static IEnumerable<object[]> Templates() => [["counter"], ["alert"]];

    [EmulatorTheory]
    [MemberData(nameof(Templates))]
    public void WizardTemplateRunsInTheEmulatedMac(string id)
    {
        var template = MacProjectTemplates.Get(id).Create("Sample", MacTargetProfiles.All.Single(p => p.Id == GuestEmulator.ProfileId));
        var source = Path.Combine(GuestEmulator.RepoRoot(), ".local-tools", "emulator-tests", "template-src-" + id);
        if (Directory.Exists(source))
        {
            Directory.Delete(source, recursive: true);
        }

        Directory.CreateDirectory(source);
        foreach (var (name, content) in template.SourceFiles)
        {
            File.WriteAllText(Path.Combine(source, name), content);
        }

        var (errors, screenshot, log) = GuestEmulator.Run(template.Project, source, "template-" + id);

        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors) + Environment.NewLine + log);
        Assert.True(File.Exists(screenshot));
    }

    [EmulatorFact]
    public void CounterTemplateUpdatesItsLabelWhenClicked()
    {
        var template = MacProjectTemplates.Get("counter").Create("Sample", MacTargetProfiles.All.Single(p => p.Id == GuestEmulator.ProfileId));
        var source = Path.Combine(GuestEmulator.RepoRoot(), ".local-tools", "emulator-tests", "counter-state-src");
        if (Directory.Exists(source))
        {
            Directory.Delete(source, recursive: true);
        }

        Directory.CreateDirectory(source);
        foreach (var (name, content) in template.SourceFiles)
        {
            File.WriteAllText(Path.Combine(source, name), content);
        }

        var commands = new MacTestCommand[]
        {
            new(MacTestCommandKind.QueryForm),
            new(MacTestCommandKind.GetText, "CounterLabel"),
            new(MacTestCommandKind.ClickControl, "CounterButton"),
            new(MacTestCommandKind.GetText, "CounterLabel"),
            new(MacTestCommandKind.ClickControl, "CounterButton"),
            new(MacTestCommandKind.GetText, "CounterLabel"),
            new(MacTestCommandKind.Quit),
        };

        var (errors, _, log) = GuestEmulator.Run(
            template.Project, source, "counter-state", commands,
            ["Clicked 0 times", "Clicked 1 time", "Clicked 2 times"]);

        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors) + Environment.NewLine + log);
    }

    [EmulatorFact]
    public void TimerTemplateCountsSecondsAndPausesInTheGuest()
    {
        var template = MacProjectTemplates.Get("timer").Create("Sample", MacTargetProfiles.All.Single(p => p.Id == GuestEmulator.ProfileId));
        var source = Path.Combine(GuestEmulator.RepoRoot(), ".local-tools", "emulator-tests", "timer-state-src");
        if (Directory.Exists(source))
        {
            Directory.Delete(source, recursive: true);
        }

        Directory.CreateDirectory(source);
        foreach (var (name, content) in template.SourceFiles)
        {
            File.WriteAllText(Path.Combine(source, name), content);
        }

        // The emulator runs at its own speed, so wait a generous number of ticks per second.
        var commands = new MacTestCommand[]
        {
            new(MacTestCommandKind.QueryForm),
            new(MacTestCommandKind.GetText, "SecondsLabel"),
            new(MacTestCommandKind.Wait, Ticks: 150),
            new(MacTestCommandKind.GetText, "SecondsLabel"),
            new(MacTestCommandKind.ClickControl, "PauseButton"),
            new(MacTestCommandKind.Wait, Ticks: 130),
            new(MacTestCommandKind.GetText, "SecondsLabel"),
            new(MacTestCommandKind.Quit),
        };

        var (errors, _, log) = GuestEmulator.Run(template.Project, source, "timer-state", commands, null);
        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors) + Environment.NewLine + log);
        var readings = File.ReadAllText(Path.Combine(GuestEmulator.RepoRoot(), ".local-tools", "emulator-tests", "timer-state", "telemetry.txt"));
        var texts = MacTestBridgeProtocol.ParseResponse(readings).Texts.Select(t => t.Text).ToArray();
        Assert.Equal("Seconds: 0", texts[0]);
        Assert.Equal("Seconds: 2", texts[1]);
        Assert.Equal(texts[1], texts[2]); // paused: no further ticks while the button stopped the timer
    }

    [EmulatorFact]
    public void StandardMenusAppearAndDispatchInTheGuest()
    {
        var root = GuestEmulator.RepoRoot();
        var projectPath = Path.Combine(root, "tutorial", "samples", "notepad", "Notepad.cmideproj");
        var original = ClassicMacProjectSerializer.Load(projectPath, ClassicMacWidgetCatalog.CreateRegistry());
        var menus = ClassicMacNonVisualComponentCatalog.CreateRegistry()
            .CreateComponent("Menus", "standard-menus")
            .WithProperty("aboutName", "Tiny Notepad")
            .WithProperty("aboutMessage", "Tiny Notepad 1.0");
        var project = new ClassicMacProject(
            original.Name, original.TargetProfileId, original.FormTitle, original.Controls,
            original.FormTypeName, [menus], original.FormProperties, original.ApplicationInfo);
        var commands = new List<MacTestCommand>(MacGuestTestVerifier.CreateCommands(
            project.Controls, ClassicMacWidgetCatalog.CreateRegistry()));
        commands.Insert(commands.Count - 1, new MacTestCommand(MacTestCommandKind.Menu, Ticks: 128, MenuItem: 1));
        commands.Insert(commands.Count - 1, new MacTestCommand(MacTestCommandKind.Menu, Ticks: 130, MenuItem: 4));
        commands.Insert(commands.Count - 1, new MacTestCommand(MacTestCommandKind.Menu, Ticks: 129, MenuItem: 1));

        var (errors, _, log) = GuestEmulator.Run(
            project, Path.Combine(Path.GetDirectoryName(projectPath)!, "src"), "standard-menus", commands);

        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors) + Environment.NewLine + log);
        var telemetry = MacTestBridgeProtocol.ParseResponse(File.ReadAllText(
            Path.Combine(root, ".local-tools", "emulator-tests", "standard-menus", "telemetry.txt")));
        foreach (var name in new[] { "Menu_128_1", "Menu_130_4", "Menu_129_1" })
        {
            Assert.Contains(telemetry.Events, e => e.Action == "MENU" && e.ControlId == name && e.Outcome == "HANDLED");
        }

        Assert.Contains(telemetry.Events, e => e.Action == "QUIT" && e.ControlId == "Menu_129_1");
    }

    [EmulatorFact]
    public void PreferencesTemplateSavesAndReloadsItsFileInTheGuest()
    {
        var template = MacProjectTemplates.Get("preferences").Create("Sample", MacTargetProfiles.All.Single(p => p.Id == GuestEmulator.ProfileId));
        var source = Path.Combine(GuestEmulator.RepoRoot(), ".local-tools", "emulator-tests", "prefs-state-src");
        if (Directory.Exists(source))
        {
            Directory.Delete(source, recursive: true);
        }

        Directory.CreateDirectory(source);
        foreach (var (name, content) in template.SourceFiles)
        {
            File.WriteAllText(Path.Combine(source, name), content);
        }

        var commands = new MacTestCommand[]
        {
            new(MacTestCommandKind.QueryForm),
            new(MacTestCommandKind.GetText, "LaunchLabel"),
            new(MacTestCommandKind.ClickControl, "ReloadButton"),
            new(MacTestCommandKind.GetText, "LaunchLabel"),
            new(MacTestCommandKind.Quit),
        };

        // The first launch counts 1 and saves; the reload discards an unsaved +100 and reads 1 back from the file.
        var (errors, _, log) = GuestEmulator.Run(
            template.Project, source, "prefs-state", commands, ["Launches: 1", "Launches: 1"]);

        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors) + Environment.NewLine + log);
    }
}