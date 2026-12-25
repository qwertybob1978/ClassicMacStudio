namespace ClassicMacIde.Core.Platforms;

/// <summary>Which platforms show the Entities (waves, paths and AI) editor.</summary>
public static class EntityEditorVisibility
{
    private static readonly string[] Platforms = ["mac", "dos-x86", "amiga", "c64", "apple2", "atari8", "zx-spectrum", "atari-st", "msx", "archimedes", "nes", "sms", "gamegear", "lynx", "megadrive"];

    public static bool IsVisible(string platformId) => Platforms.Contains(PlatformFamily.Base(platformId), StringComparer.Ordinal);
}
