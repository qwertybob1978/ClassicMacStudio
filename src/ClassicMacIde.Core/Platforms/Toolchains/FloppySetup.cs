namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>The outcome of one setup check, with what to try when it fails.</summary>
public sealed record FloppyCheck(bool Passed, string Summary, string? Advice = null)
{
    public string Text => Advice is null ? Summary : Summary + Environment.NewLine + Advice;
}

/// <summary>The pure part of the floppy setup wizard: reads tool output and builds the scratch-disk test.</summary>
public static class FloppySetup
{
    private const string UsbAdvice =
        "Check the USB cable, connect the board directly instead of through a hub, and refresh the port list. " +
        "Leave the port empty to let Greaseweazle find the board.";

    private const string DriveAdvice =
        "Check that a disk is inserted, the drive has power, the drive select matches the jumper and cable twist, " +
        "and the ribbon cable is the right way round.";

    private const string IecAdvice =
        "Check the adapter's USB cable and WinUSB driver (install-tools.ps1 -Components xum1541 -InstallXum1541Driver), " +
        "the drive's power switch, the IEC cable and the device number.";

    public static string InterfaceExplanation(FloppyWriter writer, FloppyMedium medium) =>
        writer == FloppyWriter.Xum1541
            ? $"XUM1541 / ZoomFloppy connects a real Commodore drive to USB over the IEC bus. {medium.Name} disks are written by the drive itself."
            : medium.SupportsXum1541
                ? $"Greaseweazle drives a PC floppy drive directly. It can write {medium.Name} disks only with a compatible drive; a Commodore drive with XUM1541 is the usual route."
                : $"Greaseweazle drives a PC-style floppy drive over USB and can write {medium.Name} disks. XUM1541 works only with Commodore drives.";

    /// <summary>
    /// Reads "gw info" output. The exit code is not used: it is 0 when no board is found, and the command can fail on its
    /// online firmware check after it has already described the board.
    /// </summary>
    public static FloppyCheck EvaluateGreaseweazleInfo(IReadOnlyList<string> lines)
    {
        string? Value(string label) => lines.Select(line => line.Trim())
            .FirstOrDefault(line => line.StartsWith(label + ":", StringComparison.Ordinal))?[(label.Length + 1)..].Trim();

        if (Value("Model") is not { Length: > 0 } model)
            return new(false, "No Greaseweazle board was found.", UsbAdvice);

        var firmware = Value("Firmware") ?? "unknown";
        if (firmware.Contains("(Bootloader)", StringComparison.OrdinalIgnoreCase))
        {
            return new(false, $"{model} is in firmware update mode.",
                "Remove the update jumper and reconnect the USB cable. ClassicStudio never updates firmware itself.");
        }

        var summary = $"{model}, firmware {firmware}.";
        return lines.Any(line => line.Contains("New firmware version", StringComparison.OrdinalIgnoreCase))
            ? new(true, summary, "Newer firmware is available. Update it yourself with \"gw update\" as the Greaseweazle documentation describes.")
            : new(true, summary);
    }

    public static FloppyCheck EvaluateXumDetect(IReadOnlyList<string> lines, FloppyMedium medium, int device)
    {
        var drive = lines.Select(line => FloppyHardware.DetectedCommodoreDrive(line, device)).FirstOrDefault(found => found is not null);
        if (drive is null) return new(false, $"No drive answered as IEC device {device}.", IecAdvice);
        return FloppyHardware.IecDriveMismatch(medium, drive) is { } mismatch
            ? new(false, mismatch, "Connect a matching drive, or choose a disk format this drive can write.")
            : new(true, $"Device {device}: {drive}.");
    }

    public static FloppyCheck EvaluateSpeed(IReadOnlyList<string> lines, int exitCode, int expectedRpm)
    {
        var measured = lines.Select(FloppyHardware.MeasuredRpm).FirstOrDefault(value => value.HasValue);
        if (exitCode != 0 || measured is not { } rpm) return new(false, "The drive speed could not be measured.", DriveAdvice);
        return Math.Abs(rpm - expectedRpm) > 3
            ? new(false, FormattableString.Invariant($"The drive measured {rpm:F1} RPM; {expectedRpm} ± 3 RPM was expected."),
                "Check the expected speed setting. A 5.25-inch HD drive usually runs at 360 RPM. Otherwise the drive may need service.")
            : new(true, FormattableString.Invariant($"The drive runs at {rpm:F1} RPM."));
    }

    /// <summary>Writes and verifies only the first track of a scratch disk.</summary>
    public static ToolCommand ScratchTrackWrite(FloppyMedium medium, string executable, string image, FloppyHardwareSettings settings)
    {
        var write = FloppyHardware.WriteCommands(FloppyWriter.Greaseweazle, medium, executable, image, "",
            settings with { GreaseweazleVerify = true, GreaseweazleDoubleStep = false })[0];
        // The image path is the last argument; track 0 is at the same place with or without double-stepping.
        return write with { Arguments = [.. write.Arguments.SkipLast(1), "--tracks=c=0:h=0", write.Arguments[^1]] };
    }
}
