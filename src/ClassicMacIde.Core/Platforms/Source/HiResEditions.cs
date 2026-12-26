namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The native high-resolution editions of the portable games outside the Amiga: the same 16 x 16 colour art
/// (<see cref="MonoGameArt.AddHires"/>) on a 512 x 384 frame of a 640 x 480 screen.
/// </summary>
internal static class HiResEditions
{
    /// <summary>The DOS profile of VGA mode 12h (640 x 480, 16 colours).</summary>
    internal const string DosVga = "dos-80386-vga-hires";

    /// <summary>The Risc PC profile of mode 28 (640 x 480, 256 colours).</summary>
    internal const string RiscPc = AcornComputers.RiscPcHires;

    /// <summary>
    /// The colour Macintosh profiles with a 640 x 480 screen or larger. Their graphics games with native art draw a
    /// 512 x 384 frame; the other games keep the 256 x 192 frame.
    /// </summary>
    internal static bool IsHiResMac(string? profileId) => profileId is "mac-ii-68k" or "mac-ii-16in-68k" or "mac-lc-iii-68k";

    private const string Define = "#define RETRO_HIRES 1\n";
    private const string DosBackend = "retro_gfx_dos.c";

    internal static bool IsHiRes(string? profileId) => profileId is DosVga || IsHiResRiscOs(profileId);

    /// <summary>The Acorn profiles whose games draw in mode 28.</summary>
    internal static bool IsHiResRiscOs(string? profileId) => profileId is RiscPc or AcornComputers.A440Vga;

    /// <summary>
    /// A high-resolution profile offers the graphical games that have art for it (or draw only lines and text); the
    /// others would show pixels doubled from the low resolution.
    /// </summary>
    internal static bool OffersGame(string templateId)
    {
        if (!PortableGameTemplate.IsGraphics(templateId)) return false;
        var baseId = PortableGameTemplate.BaseId(templateId);
        return MonoGameArt.Handles(baseId) || baseId is PortableGameTemplate.VectorArenaId or
            PortableGameTemplate.CryptDelveId or PortableGameTemplate.PongDuelId;
    }

    /// <summary>
    /// Turns the sources of a DOS graphical game into its 640 x 480 edition: the backend becomes
    /// <c>retro_gfx_dos_hires.c</c>, which shares the palette, the font, the keyboard and the sound of
    /// <c>retro_gfx_dos.c</c> (and keeps its name, which the build looks for).
    /// </summary>
    internal static void ConvertDosGame(Dictionary<string, string> sources, string templateId)
    {
        var standard = sources[DosBackend];
        var font = Slice(standard, "/* Palette (red, green, blue", "#if defined(RETRO_DOS_PACKED)");
        var tail = Slice(standard, "void retro_gfx_beep(void)", "#endif /* RETRO_DWM */");
        var hires = PortableGameTemplate.Resources("retro_gfx_dos_hires.c").Values.Single();
        var settings = standard[..standard.IndexOf("/* DOS (Open Watcom", StringComparison.Ordinal)];
        sources[DosBackend] = settings + hires.Replace("/*@FONT*/", font.TrimEnd()).Replace("/*@TAIL*/", tail.TrimEnd());
        sources["retro_gfx.h"] = Define + sources["retro_gfx.h"];
        // The 1-bit art of the Hercules and Macintosh editions is not used here.
        foreach (var name in sources.Keys.Where(name => name.EndsWith("_mac.cmsprites", StringComparison.Ordinal) ||
                     name.EndsWith("_herc.cmsprites", StringComparison.Ordinal)).ToList())
            sources.Remove(name);
        MonoGameArt.AddHires(sources, PortableGameTemplate.BaseId(templateId));
    }

    /// <summary>Puts the native art and the RETRO_HIRES switch into a graphical game of the Risc PC profile.</summary>
    internal static void ConvertRiscOsGame(Dictionary<string, string> sources, string templateId)
    {
        foreach (var name in new[] { "retro_gfx.h", "riscos_screen.c" })
            sources[name] = Define + sources[name];
        MonoGameArt.AddHires(sources, PortableGameTemplate.BaseId(templateId));
    }

    /// <summary>Puts the native art and the RETRO_HIRES switch into a graphical game of a colour Macintosh.</summary>
    internal static void ConvertMacGame(Dictionary<string, string> sources, string templateId)
    {
        sources["retro_gfx.h"] = Define + sources["retro_gfx.h"];
        // The 1-bit art of the compact Macintoshes is not used here.
        foreach (var name in sources.Keys.Where(name => name.EndsWith("_mac.cmsprites", StringComparison.Ordinal) ||
                     name.EndsWith("_herc.cmsprites", StringComparison.Ordinal)).ToList())
            sources.Remove(name);
        MonoGameArt.AddHires(sources, PortableGameTemplate.BaseId(templateId));
    }

    private static string Slice(string text, string from, string to)
    {
        var start = text.IndexOf(from, StringComparison.Ordinal);
        var end = start < 0 ? -1 : text.IndexOf(to, start, StringComparison.Ordinal);
        return end < 0
            ? throw new InvalidOperationException("retro_gfx_dos.c no longer has the parts the 640 x 480 edition shares.")
            : text[start..end];
    }
}
