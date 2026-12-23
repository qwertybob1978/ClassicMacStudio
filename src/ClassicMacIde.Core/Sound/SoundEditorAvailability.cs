namespace ClassicMacIde.Core.Sound;

/// <summary>Sound authoring and preview availability, plus the hardware exports each platform offers.</summary>
public static class SoundEditorAvailability
{
    public static bool IsVisible(string platformId) => platformId == "cpm-z80" || Formats(platformId).Count > 0;

    public static IReadOnlyList<SoundExportFormat> Formats(string platformId) => Platforms.PlatformFamily.Base(platformId) switch
    {
        "c64" => [SoundExportFormat.Sid, SoundExportFormat.SidPlayer, SoundExportFormat.GameSound],
        "amiga" => [SoundExportFormat.Paula, SoundExportFormat.GameSound],
        "apple2" => [SoundExportFormat.AppleSpeaker, SoundExportFormat.Psg, SoundExportFormat.GameSound],
        "dos-x86" => [SoundExportFormat.PcSpeaker, SoundExportFormat.AdLib, SoundExportFormat.OplStream, SoundExportFormat.GameSound],
        "mac" => [SoundExportFormat.MacSndNotes, SoundExportFormat.MacSndSampled, SoundExportFormat.GameSound],
        _ => [],
    };
}
