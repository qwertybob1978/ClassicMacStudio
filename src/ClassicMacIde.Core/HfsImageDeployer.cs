namespace ClassicMacIde.Core;

/// <summary>
/// Copies built applications into HFS disk images (for BlueSCSI, SCSI2SD or
/// emulators) with the HFS tools that ship with Retro68
/// (<c>hmount</c>, <c>hcopy</c>, <c>hls</c>, <c>hformat</c>), run inside WSL.
/// </summary>
public static class HfsImageDeployer
{
    // Note: wsl.exe expands $VARIABLES in an outer shell, so a variable defined and
    // used inside one command line would be empty. Spell the path out each time.
    private static string Bin => ToolDirectories.Retro68Toolchain.TrimEnd('/') + "/bin";

    /// <summary>Single-quotes a value for bash.</summary>
    public static string Quote(string value) => "'" + value.Replace("'", "'\\''") + "'";

    /// <summary>Returns the MacBinary (<c>.bin</c>) of the last build, or null.</summary>
    public static string? FindMacBinary(string buildDirectory)
    {
        if (!Directory.Exists(buildDirectory))
        {
            return null;
        }

        return new DirectoryInfo(buildDirectory)
            .GetFiles("*.bin")
            .Where(file => !file.Name.EndsWith(".code.bin", StringComparison.OrdinalIgnoreCase) &&
                !file.Name.EndsWith(".rsrc.bin", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .FirstOrDefault()?.FullName;
    }

    /// <summary>Lists the files in the root folder of the image's first HFS volume.</summary>
    public static async Task<IReadOnlyList<string>> ListAsync(
        string imagePath,
        CancellationToken cancellationToken = default)
    {
        RequireFile(imagePath);
        var (code, output) = await Retro68Tools.RunBashAsync(
            $"\"{Bin}/hmount\" {Quote(Retro68Tools.ToWslPath(imagePath))} >/dev/null && " +
            $"\"{Bin}/hls\" -1; rc=$?; \"{Bin}/humount\" >/dev/null 2>&1; exit $rc",
            TimeSpan.FromSeconds(60),
            cancellationToken);
        if (code != 0)
        {
            throw new IOException($"Could not read the disk image: {output.Trim()}");
        }

        return output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToArray();
    }

    /// <summary>
    /// Copies a MacBinary file into the root of the image, replacing a file of
    /// the same name. The image is modified in place.
    /// </summary>
    public static async Task DeployAsync(
        string imagePath,
        string macBinaryPath,
        CancellationToken cancellationToken = default)
    {
        RequireFile(imagePath);
        RequireFile(macBinaryPath);
        var name = Path.GetFileNameWithoutExtension(macBinaryPath);
        var (code, output) = await Retro68Tools.RunBashAsync(
            $"\"{Bin}/hmount\" {Quote(Retro68Tools.ToWslPath(imagePath))} >/dev/null && " +
            $"{{ \"{Bin}/hdel\" {Quote(name)} >/dev/null 2>&1; " +
            $"\"{Bin}/hcopy\" -m {Quote(Retro68Tools.ToWslPath(macBinaryPath))} :; }}; " +
            $"rc=$?; \"{Bin}/humount\" >/dev/null 2>&1; exit $rc",
            TimeSpan.FromSeconds(120),
            cancellationToken);
        if (code != 0)
        {
            throw new IOException($"Could not copy the application into the image: {output.Trim()}");
        }
    }

    /// <summary>Creates a new, blank HFS image. Refuses to overwrite an existing file.</summary>
    public static async Task CreateBlankImageAsync(
        string imagePath,
        int sizeKb,
        string volumeName,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(imagePath);
        if (File.Exists(imagePath))
        {
            throw new IOException($"'{imagePath}' already exists; it will not be overwritten.");
        }

        if (sizeKb is < 400 or > 2 * 1024 * 1024)
        {
            throw new ArgumentOutOfRangeException(nameof(sizeKb), "Use 400 KB to 2 GB.");
        }

        if (string.IsNullOrWhiteSpace(volumeName) || volumeName.Length > 27 ||
            volumeName.Any(c => c < 0x20 || c > 0x7E || c == ':'))
        {
            throw new ArgumentException(
                "Volume names are 1-27 printable ASCII characters without a colon.", nameof(volumeName));
        }

        var wsl = Quote(Retro68Tools.ToWslPath(imagePath));
        var (code, output) = await Retro68Tools.RunBashAsync(
            $"dd if=/dev/zero of={wsl} bs=1024 count={sizeKb} 2>/dev/null && " +
            $"\"{Bin}/hformat\" -f -l {Quote(volumeName)} {wsl} >/dev/null",
            TimeSpan.FromMinutes(5),
            cancellationToken);
        if (code != 0)
        {
            throw new IOException($"Could not create the disk image: {output.Trim()}");
        }
    }

    private static void RequireFile(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("File not found.", path);
        }
    }
}
