using System.Diagnostics;
using System.Security;
using System.Text;

namespace ClassicMacIde.Core;

/// <summary>The outcome of one scenario run in an emulator.</summary>
public sealed record MacGuestTestResult(
    string Name,
    IReadOnlyList<string> Errors,
    TimeSpan Duration,
    string Log,
    string? ScreenshotPath)
{
    /// <summary>Gets whether the run produced no errors.</summary>
    public bool Passed => Errors.Count == 0;
}

/// <summary>
/// Generates a project's sources, builds them with Retro68, runs the application
/// in an emulator (Build &amp; Test), sends the scenario through the test mailbox
/// and compares the telemetry the guest returns.
/// </summary>
public static class MacGuestTestRunner
{
    /// <summary>The target profile used when a project's own profile cannot run in an emulator.</summary>
    public const string DefaultProfileId = "mac-plus-68k";

    /// <summary>Finds the workspace root (the folder holding <c>scripts/windows/build-and-run-mac-se.ps1</c>).</summary>
    public static string? FindWorkspaceRoot(string startDirectory)
    {
        for (var directory = new DirectoryInfo(startDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "scripts", "windows", "build-and-run-mac-se.ps1")))
            {
                return directory.FullName;
            }
        }

        return null;
    }

    /// <summary>Runs a scenario against a project.</summary>
    /// <param name="workspaceRoot">The ClassicMacStudio workspace (scripts, emulators, ROMs).</param>
    /// <param name="project">The project to test.</param>
    /// <param name="userSourceDirectory">The project's <c>src</c> folder with the user's C files.</param>
    /// <param name="workDirectory">A scratch folder; it is recreated.</param>
    /// <param name="scenario">The steps to run.</param>
    /// <param name="profileId">The emulator profile to run on.</param>
    /// <param name="timeout">The longest the run may take.</param>
    public static MacGuestTestResult Run(
        string workspaceRoot,
        ClassicMacProject project,
        string userSourceDirectory,
        string workDirectory,
        MacGuestScenario scenario,
        string profileId = DefaultProfileId,
        TimeSpan? timeout = null)
    {
        var (commands, expectedTexts) = scenario.ToCommands();
        return Run(
            workspaceRoot, project, userSourceDirectory, workDirectory, scenario.Name,
            commands, expectedTexts, requireEveryClick: false, profileId, timeout);
    }

    /// <summary>Runs explicit bridge commands against a project.</summary>
    public static MacGuestTestResult Run(
        string workspaceRoot,
        ClassicMacProject project,
        string userSourceDirectory,
        string workDirectory,
        string name,
        IReadOnlyList<MacTestCommand> commands,
        IReadOnlyList<string>? expectedTexts,
        bool requireEveryClick,
        string profileId = DefaultProfileId,
        TimeSpan? timeout = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(commands);
        var started = Stopwatch.StartNew();
        var profile = MacTargetProfiles.All.SingleOrDefault(candidate => candidate.Id == profileId) ??
            throw new ArgumentException($"Unknown target profile '{profileId}'.", nameof(profileId));
        var bootSetup = MacBootDisks.Select(
            profileId, MacBootDisks.ResolveImagesRoot(ToolDirectories.CreateResolver(workspaceRoot), workspaceRoot));
        if (!bootSetup.IsComplete)
        {
            return new MacGuestTestResult(name, [bootSetup.Error!], started.Elapsed, bootSetup.Error!, null);
        }

        if (Directory.Exists(workDirectory))
        {
            Directory.Delete(workDirectory, recursive: true);
        }

        var source = Path.Combine(workDirectory, "src");
        Directory.CreateDirectory(source);
        if (Directory.Exists(userSourceDirectory))
        {
            foreach (var file in Directory.GetFiles(userSourceDirectory))
            {
                var fileName = Path.GetFileName(file);
                // Generated files are rewritten below; a stale copy left by an IDE build must not leak in.
                if (fileName.StartsWith("designer_form", StringComparison.OrdinalIgnoreCase) ||
                    fileName.Equals("CMakeLists.txt", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                File.Copy(file, Path.Combine(source, fileName));
            }
        }

        var widgets = ClassicMacWidgetCatalog.CreateRegistry();
        MacProjectSourceWriter.Write(
            project, source, "DesignerForm", widgets, ClassicMacNonVisualComponentCatalog.CreateRegistry());

        var request = Path.Combine(workDirectory, "request.txt");
        File.WriteAllText(request, MacTestBridgeProtocol.SerializeRequest(commands), Encoding.ASCII);
        var telemetryPath = Path.Combine(workDirectory, "telemetry.txt");
        var screenshot = Path.Combine(workDirectory, "guest.bmp");

        var info = new ProcessStartInfo("powershell.exe")
        {
            WorkingDirectory = workspaceRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in MacBuildRunCommand.CreatePowerShellArguments(
                     profile,
                     Path.Combine(workspaceRoot, "scripts", "windows", "build-and-run-mac-se.ps1"),
                     source,
                     Path.Combine(workDirectory, "build"),
                     "DesignerForm",
                     request,
                     telemetryPath,
                     diskImagePath: bootSetup.DiskPath,
                     romImagePath: bootSetup.RomPath))
        {
            info.ArgumentList.Add(argument);
        }

        foreach (var (variable, value) in ToolDirectories.MacScriptEnvironment())
        {
            info.Environment[variable] = value;
        }

        info.ArgumentList.Add("-GuestScreenshotPath");
        info.ArgumentList.Add(screenshot);
        using var process = Process.Start(info)!;
        var log = new StringBuilder();
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) { lock (log) { log.AppendLine(e.Data); } } };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) { lock (log) { log.AppendLine("ERR " + e.Data); } } };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (!process.WaitForExit(timeout ?? TimeSpan.FromMinutes(6)))
        {
            process.Kill(entireProcessTree: true);
            return new MacGuestTestResult(name, ["Timed out waiting for the emulator run."], started.Elapsed, log.ToString(), null);
        }

        process.WaitForExit();
        if (process.ExitCode != 0 || !File.Exists(telemetryPath))
        {
            return new MacGuestTestResult(
                name, [$"Run failed with exit code {process.ExitCode}."], started.Elapsed, log.ToString(), null);
        }

        var telemetry = MacTestBridgeProtocol.ParseResponse(File.ReadAllText(telemetryPath, Encoding.ASCII));
        var errors = MacGuestTestVerifier.Verify(
            telemetry, project.FormTitle, project.Controls, widgets, requireEveryClick).ToList();
        if (expectedTexts is not null)
        {
            var actual = telemetry.Texts.Select(reading => reading.Text).ToArray();
            for (var index = 0; index < Math.Max(actual.Length, expectedTexts.Count); index++)
            {
                var expected = index < expectedTexts.Count ? expectedTexts[index] : "(nothing)";
                var found = index < actual.Length ? actual[index] : "(nothing)";
                if (expected != found)
                {
                    errors.Add($"Text check {index + 1}: expected '{expected}', guest reported '{found}'.");
                }
            }
        }

        return new MacGuestTestResult(
            name, errors, started.Elapsed, log.ToString(), File.Exists(screenshot) ? screenshot : null);
    }

    /// <summary>Formats results as a JUnit XML report, as read by CI systems.</summary>
    public static string ToJUnitXml(string suiteName, IReadOnlyList<MacGuestTestResult> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        var xml = new StringBuilder();
        var failures = results.Count(result => !result.Passed);
        var total = results.Sum(result => result.Duration.TotalSeconds);
        xml.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        xml.AppendLine(
            $"<testsuite name=\"{Escape(suiteName)}\" tests=\"{results.Count}\" failures=\"{failures}\" time=\"{total.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}\">");
        foreach (var result in results)
        {
            var seconds = result.Duration.TotalSeconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            xml.Append($"  <testcase name=\"{Escape(result.Name)}\" classname=\"{Escape(suiteName)}\" time=\"{seconds}\"");
            if (result.Passed)
            {
                xml.AppendLine(" />");
                continue;
            }

            xml.AppendLine(">");
            xml.AppendLine($"    <failure message=\"{Escape(result.Errors[0])}\">{Escape(string.Join("\n", result.Errors))}</failure>");
            xml.AppendLine("  </testcase>");
        }

        xml.AppendLine("</testsuite>");
        return xml.ToString();
    }

    private static string Escape(string value) => SecurityElement.Escape(value) ?? string.Empty;
}
