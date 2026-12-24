namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>GBDK-2020: <c>lcc</c> drives SDCC, the linker and <c>makebin</c> into a <c>.gb</c> or <c>.gbc</c> ROM.</summary>
public sealed record GbdkToolchain(string Lcc)
{
    public const string EnvironmentVariable = "GBDK_HOME";

    public static GbdkToolchain? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        var lcc = new[] { environment(EnvironmentVariable), ToolLookup.LocalTools(repositoryRoot, "gbdk") }
            .Where(folder => !string.IsNullOrWhiteSpace(folder))
            .SelectMany(folder => new[] { Path.Combine(folder!, "bin", "lcc.exe"), Path.Combine(folder!, "gbdk", "bin", "lcc.exe") })
            .FirstOrDefault(File.Exists);
        return lcc is null ? null : new GbdkToolchain(lcc);
    }

    /// <summary>
    /// One <c>lcc</c> run over all sources. A banked program (any <c>#pragma bank</c>) gets an MBC5 cartridge with battery
    /// backed save RAM and its banks placed automatically; otherwise it is a plain 32 KB ROM. A colour build sets the
    /// cartridge's "Game Boy Color only" flag.
    /// </summary>
    public ToolCommand CreateBuild(
        IReadOnlyList<string> sources, string output, string workingDirectory, string title, bool color, bool banked, bool game)
    {
        List<string> arguments = [];
        if (banked) arguments.AddRange(["-autobank", "-Wb-ext=.rel", "-Wl-yt0x1B", "-Wl-yoA", "-Wl-ya1"]);
        arguments.Add("-Wm-yn" + title);
        if (color) arguments.AddRange(["-Wm-yC", "-DGB_COLOR"]);
        if (game) arguments.Add("-DRETRO_GRAPHICS=1");
        arguments.AddRange(["-o", output]);
        arguments.AddRange(sources);
        // SDCC's preprocessor reads INCLUDE; a value left by another compiler (Open Watcom sets one) breaks the build.
        return new ToolCommand(Lcc, arguments, workingDirectory,
            new Dictionary<string, string> { ["INCLUDE"] = "", ["C_INCLUDE_PATH"] = "" });
    }
}
