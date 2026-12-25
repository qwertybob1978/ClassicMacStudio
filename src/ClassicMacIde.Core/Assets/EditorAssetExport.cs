namespace ClassicMacIde.Core.Assets;

public static class EditorAssetExport
{
    public static bool IsSupported(string platformId) =>
        Platforms.PlatformFamily.Base(platformId) is "mac" or "dos-x86" or "amiga" or "c64" or "c128" or "apple2" or "cpm-z80" or "atari8" or "zx-spectrum" or "atari-st" or "msx" or "archimedes" or "nes" or "sms" or "gamegear" or "megadrive" or "gameboy" or "lynx" || Platforms.Source.RetroMachines.Includes(platformId);

    public static int StaticBudget(string platformId) => Platforms.PlatformFamily.Base(platformId) switch
    {
        "mac" => 256 * 1024,
        "dos-x86" or "amiga" or "atari-st" => 128 * 1024,
        "dos-x86" or "amiga" or "archimedes" => 128 * 1024,
        "c64" or "c128" => 16 * 1024,
        "apple2" => 6 * 1024,
        "msx" or "lynx" => 8 * 1024,
        "nes" => 16 * 1024,
        // Constant data in ROM; the program area is 32 KB.
        "sms" or "gamegear" => 16 * 1024,
        "megadrive" => 32 * 1024,
        "gameboy" => 8 * 1024,
        "cpm-z80" => 12 * 1024,
        "atari8" or "zx-spectrum" => 12 * 1024,
        var other => Platforms.Source.RetroMachines.Find(other)?.AssetBudget ?? 0,
    };

    internal static bool IsRuntimeSource(string fileName) => fileName is "retro_mesh.c" or "retro_mesh_tables.c" or
        "retro_gen.c" or "retro_input.c" or "retro_options.c" or "flight_mono.c" ||
        (fileName.EndsWith(".c", StringComparison.Ordinal) &&
         (fileName.StartsWith("mesh_", StringComparison.Ordinal) || fileName.StartsWith("gen_", StringComparison.Ordinal) ||
          fileName.StartsWith("cfg_", StringComparison.Ordinal)));

    public static string SizeLine(int bytes, string platformId) =>
        FormattableString.Invariant($"Static data {bytes} bytes / {StaticBudget(platformId)} bytes on {platformId}");

    internal static void CheckBudget(List<string> errors, int bytes, string? platformId)
    {
        if (platformId is not null && bytes > StaticBudget(platformId))
            errors.Add(SizeLine(bytes, platformId) + " exceeds the target budget.");
    }

    internal static void RequireValid(IReadOnlyList<string> errors)
    {
        if (errors.Count != 0) throw new InvalidDataException(string.Join("\n", errors));
    }

    internal static (string Header, string Source) Pair(string stem, string header, string source) =>
        (LicenseHeader.Apply(stem + ".h", Normalize(header)), LicenseHeader.Apply(stem + ".c", Normalize(source)));

    internal static string Normalize(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal) + (text.EndsWith('\n') ? "" : "\n");

    public static string RuntimeFile(string name)
    {
        using var stream = typeof(EditorAssetExport).Assembly.GetManifestResourceStream("ClassicMacIde.Games." + name)
            ?? throw new ArgumentException($"Unknown runtime file '{name}'.", nameof(name));
        using var reader = new StreamReader(stream);
        return LicenseHeader.Apply(name, Normalize(reader.ReadToEnd()));
    }
}
