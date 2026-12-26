namespace ClassicMacIde.Core;

/// <summary>One System disk image the IDE can boot a Macintosh emulator from, and the target profiles it works for.</summary>
/// <param name="FileName">File name inside the Mac images folder (Tools &gt; Options &gt; Tool directories).</param>
/// <param name="Description">What the image is, for messages.</param>
/// <param name="ProfileIds">Target profiles whose ROM this System accepts, best match first is decided by <see cref="MacBootDisks"/>.</param>
public sealed record MacBootDisk(string FileName, string Description, IReadOnlySet<string> ProfileIds);

/// <summary>The disk and ROM files chosen for one Build &amp; Run, or the reason none could be chosen.</summary>
public sealed record MacBootSetup(string? DiskPath, string? RomPath, string? Error)
{
    public bool IsComplete => Error is null && DiskPath is not null && RomPath is not null;
}

/// <summary>
/// Which System disk images and ROMs are compatible with which Macintosh target profile. A "Minimal" System install
/// (for example System 7.0.1) only starts on the model it was installed for and otherwise shows the Mac dialog
/// "This startup disk was created with 'Minimal' software and will not work on this Macintosh model", so the
/// IDE refuses to launch with it instead of starting the emulator into that dialog.
/// </summary>
public static class MacBootDisks
{
    public const string SystemSevenFiveFive = "OS_755_2GB.dsk";
    public const string SystemSevenZeroOne = "System7_0_1.img";

    /// <summary>Known disks, in order of preference (best first).</summary>
    public static IReadOnlyList<MacBootDisk> Catalog { get; } =
    [
        new(SystemSevenFiveFive, "System 7.5.5 full install (2 GB)",
            new HashSet<string>(StringComparer.Ordinal)
            {
                "mac-se-68k", "mac-plus-68k", "mac-color-classic-68k", "mac-powerbook-165c-68k", "mac-lc-iii-68k",
            }),
        new(SystemSevenZeroOne, "System 7.0.1 minimal install (boots only on Mac Plus ROMs)",
            new HashSet<string>(StringComparer.Ordinal) { "mac-plus-68k" }),
    ];

    /// <summary>Default ROM per profile, relative to the images folder.</summary>
    public static string? DefaultRomRelativePath(string profileId) => profileId switch
    {
        "mac-se-68k" => "256KB ROMs/1987-03 - B2E362A8 - Mac SE.ROM",
        "mac-plus-68k" => "128KB ROMs/1986-03 - 4D1F8172 - MacPlus v3.ROM",
        "mac-color-classic-68k" => "1MB ROMs/1993-02 - ECD99DC0 - Color Classic.ROM",
        "mac-powerbook-165c-68k" => "1MB ROMs/1992-10 - E33B2724 - Powerbook 160 & 165 & 165c & 180 & 180c.ROM",
        "mac-lc-iii-68k" => "1MB ROMs/1993-02 - ECBBC41C - Mac LC III.ROM",
        _ => null,
    };

    /// <summary>The disks that work for the profile, best first.</summary>
    public static IReadOnlyList<MacBootDisk> CompatibleDisks(string profileId) =>
        Catalog.Where(disk => disk.ProfileIds.Contains(profileId)).ToList();

    /// <summary>True when the named disk is known not to work on the profile (a minimal install on the wrong model).</summary>
    public static bool IsKnownIncompatible(string profileId, string diskFileName) =>
        Catalog.FirstOrDefault(d => string.Equals(d.FileName, diskFileName, StringComparison.OrdinalIgnoreCase)) is { } disk &&
        !disk.ProfileIds.Contains(profileId);

    /// <summary>The Mac images folder to use: the Tools &gt; Options folder, else <c>images</c> in the workspace.</summary>
    public static string ResolveImagesRoot(ToolDirectoryResolver resolver, string workspaceRoot)
    {
        var resolved = resolver.Resolve("mac-roms");
        return resolved is { Path: { } path, IsValid: true } ? path : Path.Combine(workspaceRoot, "images");
    }

    /// <summary>Chooses the best compatible disk and the ROM, or explains what is missing and where to put it.</summary>
    public static MacBootSetup Select(string profileId, string imagesRoot, Func<string, bool>? fileExists = null)
    {
        fileExists ??= File.Exists;
        var compatible = CompatibleDisks(profileId);
        if (compatible.Count == 0)
        {
            return new(null, null, $"No System disk is known for the target '{profileId}'.");
        }

        var disk = compatible.FirstOrDefault(d => fileExists(Path.Combine(imagesRoot, d.FileName)));
        if (disk is null)
        {
            var wanted = string.Join(" or ", compatible.Select(d => $"'{d.FileName}' ({d.Description})"));
            var present = Catalog
                .Where(d => !d.ProfileIds.Contains(profileId) && fileExists(Path.Combine(imagesRoot, d.FileName)))
                .Select(d => $"'{d.FileName}' ({d.Description})")
                .ToList();
            var hint = present.Count == 0
                ? string.Empty
                : $" Found {string.Join(", ", present)}, but it does not work on this model.";
            return new(null, null,
                $"No compatible System disk for {profileId}: {wanted} was not found in '{imagesRoot}'.{hint} " +
                "Put the file there, or set the folder in Tools > Options > Tool directories > Mac ROMs and disk images.");
        }

        var rom = DefaultRomRelativePath(profileId);
        var romPath = rom is null ? null : Path.Combine(imagesRoot, rom.Replace('/', Path.DirectorySeparatorChar));
        if (romPath is null || !fileExists(romPath))
        {
            return new(Path.Combine(imagesRoot, disk.FileName), null,
                $"The ROM for {profileId} was not found: '{romPath ?? rom ?? profileId}'. " +
                "Put it there, or set the folder in Tools > Options > Tool directories > Mac ROMs and disk images.");
        }

        return new(Path.Combine(imagesRoot, disk.FileName), romPath, null);
    }
}
