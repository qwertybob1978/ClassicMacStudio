namespace ClassicMacIde.Core.Sound;

/// <summary>Sound authoring and preview availability, plus the hardware exports each platform offers.</summary>
public static class SoundEditorAvailability
{
    public static bool IsVisible(string platformId) => platformId == "cpm-z80" || Formats(platformId).Count > 0;

    public static IReadOnlyList<SoundExportFormat> Formats(string platformId) => Platforms.PlatformFamily.Base(platformId) switch
    {
        "c64" => [SoundExportFormat.Sid, SoundExportFormat.SidPlayer, SoundExportFormat.GameSound],
        "amiga" => [SoundExportFormat.Paula, SoundExportFormat.GameSound],
        "atari8" or "zx-spectrum" or "nes" or "sms" or "gamegear" or "lynx" or "megadrive" => [SoundExportFormat.GameSound],
        "apple2" => [SoundExportFormat.AppleSpeaker, SoundExportFormat.Psg, SoundExportFormat.GameSound],
        "msx" => [SoundExportFormat.Psg, SoundExportFormat.GameSound],
        "gameboy" => [SoundExportFormat.GameSound],
        // MS-DOS Panels: the songs its Tracker and Tune Deck play.
        "dos-x86" or "dos-desktop" => [SoundExportFormat.PcSpeaker, SoundExportFormat.AdLib, SoundExportFormat.OplStream, SoundExportFormat.GameSound],
        "atari-st" => [SoundExportFormat.Psg, SoundExportFormat.GameSound],
        "archimedes" => [SoundExportFormat.GameSound],
        "mac" => [SoundExportFormat.MacSndNotes, SoundExportFormat.MacSndSampled, SoundExportFormat.GameSound],
        _ => [],
    };

    /// <summary>
    /// The SID counts the Music designer offers for a platform's SID chips: 1, 2, 4 or 8 on the Commodore 64 Ultimate (UltiSID
    /// multi-SID layout), 1 on the stock C64 and C128, none elsewhere.
    /// </summary>
    public static IReadOnlyList<int> SidCounts(string platformId) =>
        Platforms.PlatformFamily.IsUltimate(platformId) ? SidLayout.AllowedCounts : Platforms.PlatformFamily.Base(platformId) == "c64" ? [1] : [];
}
