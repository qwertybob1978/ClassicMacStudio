using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ClassicMacIde.Core.Platforms.Toolchains;

public enum FloppyWriter
{
    Greaseweazle,
    Xum1541,
}

public enum FloppyDriveType
{
    Auto,
    ThreeAndHalfDd,
    ThreeAndHalfHd,
    FiveAndQuarterDd,
    FiveAndQuarterHd,
}

public sealed record FloppyDriveCheck(string? Error = null, string? Warning = null);

public sealed record FloppyHardwareSettings
{
    public string GreaseweazlePort { get; init; } = "";
    public string GreaseweazleDrive { get; init; } = "A";
    public int GreaseweazleRetries { get; init; } = 3;
    public bool GreaseweazleDoubleStep { get; init; }
    public bool GreaseweazlePreErase { get; init; }
    public bool GreaseweazleVerify { get; init; } = true;
    public bool GreaseweazleCheckSpeed { get; init; } = true;
    public int GreaseweazleExpectedRpm { get; init; } = 300;
    public IReadOnlyDictionary<string, FloppyDriveType> GreaseweazleDriveTypes { get; init; } = new Dictionary<string, FloppyDriveType>();
    public string GreaseweazleDensitySelect { get; init; } = "";
    public int CommodoreDevice { get; init; } = 8;
    public string CommodoreTransfer { get; init; } = "auto";
    public bool CommodoreVerify { get; init; } = true;
    public int CommodoreRetries { get; init; } = 3;
    public bool CommodoreReset { get; init; }
    public bool CommodoreFormat { get; init; }

    public static IReadOnlyList<string> Drives { get; } = ["A", "B", "0", "1", "2"];
    public static IReadOnlyList<string> TransferModes { get; } = ["auto", "original", "serial1", "serial2"];

    public FloppyHardwareSettings Normalized() => this with
    {
        GreaseweazlePort = GreaseweazlePort?.Trim() ?? "",
        GreaseweazleDrive = Drives.Contains(GreaseweazleDrive) ? GreaseweazleDrive : "A",
        GreaseweazleRetries = Math.Clamp(GreaseweazleRetries, 0, 10),
        GreaseweazleExpectedRpm = GreaseweazleExpectedRpm == 360 ? 360 : 300,
        GreaseweazleDriveTypes = (GreaseweazleDriveTypes ?? new Dictionary<string, FloppyDriveType>())
            .Where(item => Drives.Contains(item.Key) && Enum.IsDefined(item.Value))
            .ToDictionary(item => item.Key, item => item.Value, StringComparer.Ordinal),
        GreaseweazleDensitySelect = GreaseweazleDensitySelect is "H" or "L" ? GreaseweazleDensitySelect : "",
        CommodoreDevice = Math.Clamp(CommodoreDevice, 8, 11),
        CommodoreRetries = Math.Clamp(CommodoreRetries, 0, 10),
        CommodoreTransfer = TransferModes.Contains(CommodoreTransfer) ? CommodoreTransfer : "auto",
    };
}

public static partial class FloppyHardware
{
    private const string XumAdapter = "--adapter=xum1541";
    private static readonly IReadOnlyDictionary<string, string> GreaseweazleEnvironment =
        new Dictionary<string, string> { ["PYTHONUNBUFFERED"] = "1" };

    public static FloppyDriveCheck CheckFluxDrive(FloppyMedium medium, FloppyHardwareSettings settings)
    {
        var options = settings.Normalized();
        var configured = options.GreaseweazleDriveTypes.GetValueOrDefault(options.GreaseweazleDrive);
        if (configured == FloppyDriveType.FiveAndQuarterDd && options.GreaseweazleDoubleStep)
            return new(Error: "Disable double-stepping for a 40-track drive.");
        if (configured is FloppyDriveType.Auto || configured == medium.Drive) return new();
        if (configured == FloppyDriveType.ThreeAndHalfHd && medium.Drive == FloppyDriveType.ThreeAndHalfDd)
            return new(Warning: "Use a double-density disk and check your drive's density-select setting.");
        if (configured == FloppyDriveType.FiveAndQuarterHd && medium.Drive == FloppyDriveType.FiveAndQuarterDd)
        {
            return options.GreaseweazleDoubleStep
                ? new(Warning: "An 80-track 5.25-inch drive writes narrower tracks. Test the disk in the intended 40-track drive.")
                : new(Error: "Enable double-stepping before writing this disk on an 80-track 5.25-inch drive.");
        }
        return new(Error: $"The selected drive type is incompatible with {medium.Name}. Check the drive type in Greaseweazle settings.");
    }

    public static string? Locate(FloppyWriter writer, FloppyMedium medium, ToolDirectoryResolver resolver)
    {
        if (writer == FloppyWriter.Greaseweazle)
        {
            return LocateControl(writer, resolver);
        }

        if (!medium.SupportsXum1541)
        {
            return null;
        }

        var control = LocateControl(writer, resolver);
        if (string.IsNullOrEmpty(control))
        {
            return null;
        }
        var command = Path.Combine(Path.GetDirectoryName(control)!, XumCopyProgram(medium));
        return File.Exists(command) ? command : null;
    }

    public static string XumCopyProgram(FloppyMedium medium) => medium.Extension == ".d81" ? "imgcopy.exe" : "d64copy.exe";

    public static string? LocateXumFormatter(ToolDirectoryResolver resolver)
    {
        var control = LocateControl(FloppyWriter.Xum1541, resolver);
        if (control is null) return null;
        var format = Path.Combine(WorkingDirectory(control), "cbmformat.exe");
        return File.Exists(format) ? format : null;
    }

    public static string XumTransfer(FloppyMedium medium, FloppyHardwareSettings settings) => medium.Extension switch
    {
        ".d81" => "original",
        ".d71" when settings.CommodoreTransfer == "original" => "auto",
        _ => settings.CommodoreTransfer,
    };

    public static string? LocateControl(FloppyWriter writer, ToolDirectoryResolver resolver)
    {
        var tool = resolver.Resolve(writer == FloppyWriter.Greaseweazle ? "greaseweazle" : "opencbm");
        return tool is { IsValid: true, Path: { } path }
            ? Path.GetFullPath(tool.Definition.ToEnvironmentValue(path))
            : null;
    }

    public static ToolCommand Detect(FloppyWriter writer, string executable, FloppyHardwareSettings settings)
    {
        var options = settings.Normalized();
        return writer == FloppyWriter.Greaseweazle
            ? new ToolCommand(executable, ["info", .. GreaseweazlePort(options)], WorkingDirectory(executable))
            : new ToolCommand(executable, [XumAdapter, "detect"], WorkingDirectory(executable));
    }

    public static ToolCommand MeasureSpeed(string executable, FloppyHardwareSettings settings)
    {
        var options = settings.Normalized();
        return new ToolCommand(executable, ["rpm", "--nr=5", $"--drive={options.GreaseweazleDrive}", .. GreaseweazlePort(options)],
            WorkingDirectory(executable), GreaseweazleEnvironment);
    }

    public static ToolCommand Version(FloppyWriter writer, string executable, FloppyHardwareSettings settings) =>
        writer == FloppyWriter.Greaseweazle ? Detect(writer, executable, settings) : new ToolCommand(executable, ["--version"], WorkingDirectory(executable));

    public static ToolCommand XumDirectory(string executable, FloppyHardwareSettings settings) =>
        new(executable, [XumAdapter, "dir", DeviceNumber(settings.Normalized())], WorkingDirectory(executable));

    public static ToolCommand XumReset(string executable) =>
        new(executable, [XumAdapter, "reset"], WorkingDirectory(executable));

    public static ToolCommand XumFormat(string executable, CommodoreDiskLabel label, FloppyHardwareSettings settings) =>
        new(executable, [XumAdapter, "--original", "--verify", "--status", DeviceNumber(settings.Normalized()), label.Name + "," + label.Id],
            WorkingDirectory(executable));

    private static string DeviceNumber(FloppyHardwareSettings settings) =>
        settings.CommodoreDevice.ToString(CultureInfo.InvariantCulture);

    public static string? DetectedCommodoreDrive(string line, int device)
    {
        var match = IecDevice().Match(line);
        return int.TryParse(match.Groups[1].ValueSpan, CultureInfo.InvariantCulture, out var port) && port == device
            ? match.Groups[2].Value.Trim() : null;
    }

    public static string? IecDriveMismatch(FloppyMedium medium, string drive)
    {
        var model = IecDriveModel().Match(drive).Value;
        return medium.Extension switch
        {
            ".d81" when model.Length > 0 && model != "1581" => $"{medium.Name} requires a 1581 drive. The detected drive is {drive}.",
            ".d71" when model.Length > 0 && model != "1571" => $"{medium.Name} requires a double-sided 1571 drive. The detected drive is {drive}.",
            ".d64" when model == "1581" => $"A {drive} drive requires a D81 image.",
            _ => null,
        };
    }

    public static bool IsIecStatusOk(string line) =>
        IecStatusOk().IsMatch(line);

    public static IReadOnlyList<ToolCommand> WriteCommands(
        FloppyWriter writer, FloppyMedium medium, string executable, string image, string readBack, FloppyHardwareSettings settings)
    {
        var options = settings.Normalized();
        if (writer == FloppyWriter.Greaseweazle)
        {
            string[] stepping = options.GreaseweazleDoubleStep && medium.Cylinders < 80
                ? [$"--tracks=c=0-{medium.Cylinders - 1}:step=2"] : [];
            return
            [
                new ToolCommand(executable,
                    ["write", $"--format={medium.FluxFormat}", $"--drive={options.GreaseweazleDrive}",
                        "--retries=" + options.GreaseweazleRetries.ToString(CultureInfo.InvariantCulture),
                        .. GreaseweazlePort(options), .. stepping,
                        .. (options.GreaseweazleDensitySelect.Length == 0 ? [] : new[] { "--densel=" + options.GreaseweazleDensitySelect }),
                        .. (options.GreaseweazlePreErase ? new[] { "--pre-erase" } : []),
                        .. (options.GreaseweazleVerify ? Array.Empty<string>() : ["--no-verify"]),
                        Path.GetFullPath(image)], WorkingDirectory(executable), GreaseweazleEnvironment),
            ];
        }

        if (!medium.SupportsXum1541)
        {
            throw new ArgumentException("XUM1541 requires a Commodore disk format.", nameof(medium));
        }

        var device = DeviceNumber(options);
        string[] drive = medium.Extension switch
        {
            ".d81" => ["--drive-type=1581"],
            ".d71" => ["--two-sided", "--drive-type=1571"],
            _ => [],
        };
        string[] transport = [XumAdapter, .. drive, "--no-warp", "--transfer=" + XumTransfer(medium, options),
            "--retry-count=" + options.CommodoreRetries.ToString(CultureInfo.InvariantCulture)];
        var folder = WorkingDirectory(executable);
        var write = new ToolCommand(executable, [.. transport, Path.GetFullPath(image), device], folder);
        return options.CommodoreVerify
            ? [write, new ToolCommand(executable, [.. transport, "--error-map=never", device, Path.GetFullPath(readBack)], folder)]
            : [write];
    }

    private static string WorkingDirectory(string executable) =>
        Path.GetDirectoryName(Path.GetFullPath(executable))!;

    private static string[] GreaseweazlePort(FloppyHardwareSettings settings) =>
        settings.GreaseweazlePort.Length == 0 ? [] : ["--device=" + settings.GreaseweazlePort];

    public static bool IsGreaseweazleWriteComplete(string line, bool verify) =>
        verify
            ? line.Trim().Equals("All tracks verified", StringComparison.OrdinalIgnoreCase)
            : line.Contains("Reason: Verify disabled", StringComparison.OrdinalIgnoreCase);

    public static bool IsCommodoreCopyComplete(string line, FloppyMedium medium)
    {
        var value = IecCompletion().Match(line).Groups[1].ValueSpan;
        return medium.SupportsXum1541 && int.TryParse(value, CultureInfo.InvariantCulture, out var blocks) && blocks == medium.IecBlocks;
    }

    public static double? Progress(FloppyWriter writer, FloppyMedium medium, string line)
    {
        if (writer == FloppyWriter.Greaseweazle)
        {
            var groups = FluxTrackProgress().Match(line).Groups;
            if (int.TryParse(groups[1].ValueSpan, CultureInfo.InvariantCulture, out var cylinder) &&
                int.TryParse(groups[2].ValueSpan, CultureInfo.InvariantCulture, out var head) &&
                cylinder < medium.Cylinders && head < medium.Heads)
            {
                return (double)(cylinder * medium.Heads + head) / (medium.Cylinders * medium.Heads);
            }
        }
        else
        {
            var value = IecTrackProgress().Match(line).Groups[1].ValueSpan;
            var total = medium.Extension == ".d71" ? 70 : medium.Cylinders;
            if (int.TryParse(value, CultureInfo.InvariantCulture, out var track) && track is > 0 && track <= total)
            {
                return (double)(track - 1) / total;
            }
        }
        return null;
    }

    public static double? MeasuredRpm(string line)
    {
        var value = DriveSpeed().Match(line).Groups[1].ValueSpan;
        return double.TryParse(value, CultureInfo.InvariantCulture, out var rpm) ? rpm : null;
    }

    [GeneratedRegex(@"^T(\d+)\.([01]).*:\s+Writing Track", RegexOptions.CultureInvariant)]
    private static partial Regex FluxTrackProgress();

    [GeneratedRegex(@"^\s*(\d+):\s+\*", RegexOptions.CultureInvariant)]
    private static partial Regex IecTrackProgress();

    [GeneratedRegex(@"^\s*(\d+)\s+blocks copied\.", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex IecCompletion();

    [GeneratedRegex(@"^Ar\.Mean:.*?([0-9]+(?:\.[0-9]+)?)\s+RPM", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex DriveSpeed();

    [GeneratedRegex(@"^\s*(\d+):\s*(\S.*)", RegexOptions.CultureInvariant)]
    private static partial Regex IecDevice();

    [GeneratedRegex(@"(?<!\d)(1541|1570|1571|1581)(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex IecDriveModel();

    [GeneratedRegex(@"^\s*00,\s*OK,\s*00,\s*00\s*$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex IecStatusOk();

    public static async Task<int> RunAsync(
        ToolCommand command, Action<string> onOutput, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        var info = new ProcessStartInfo(command.FileName)
        {
            WorkingDirectory = command.WorkingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (var argument in command.Arguments)
        {
            info.ArgumentList.Add(argument);
        }
        if (command.Environment is { } environment)
        {
            foreach (var (name, value) in environment)
            {
                info.Environment[name] = value;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        using var process = Process.Start(info) ?? throw new InvalidOperationException("The floppy tool did not start.");
        void Report(object? sender, DataReceivedEventArgs args)
        {
            if (args.Data is { } line)
            {
                onOutput(line);
            }
        }

        process.OutputDataReceived += Report;
        process.ErrorDataReceived += Report;
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            await process.WaitForExitAsync(deadline.Token);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch (InvalidOperationException) when (process.HasExited) { }
            catch (System.ComponentModel.Win32Exception) when (process.HasExited) { }

            await process.WaitForExitAsync();
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException("The floppy tool timed out.");
        }

        return process.ExitCode;
    }
}
