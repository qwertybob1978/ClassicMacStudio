namespace ClassicMacIde.Core.Platforms;

/// <summary>Which asset editors a platform offers; the IDE shows only these for a project of that platform.</summary>
public sealed record PlatformEditorSet(bool Sprites, bool Tiles, bool Flow, bool Palette = false);

/// <summary>Each platform has its own set of editors (an Amiga project never shows a C64 editor).</summary>
public static class PlatformEditors
{
    public static PlatformEditorSet For(string platformId) => WithPalette(platformId, Base(PlatformFamily.Base(platformId)));

    private static PlatformEditorSet WithPalette(string platformId, PlatformEditorSet set) =>
        set with { Palette = Assets.PaletteCapabilities.For(platformId).CanEditColors };

    private static PlatformEditorSet Base(string platformId) => platformId switch
    {
        "c64" => new(Sprites: true, Tiles: true, Flow: true),
        "amiga" => new(Sprites: true, Tiles: true, Flow: true),
        "apple2" => new(Sprites: true, Tiles: true, Flow: true),
        "atari-st" => new(Sprites: true, Tiles: true, Flow: true),
        "archimedes" => new(Sprites: true, Tiles: true, Flow: true),
        "dos-x86" => new(Sprites: true, Tiles: false, Flow: true),
        "cpm-z80" => new(Sprites: false, Tiles: false, Flow: true),
        // The DOS desktop is plain C: no form, no flow chart. Its games are edited in their own DOS projects.
        "dos-desktop" => new(Sprites: false, Tiles: false, Flow: false),
        "amiga-desktop" => new(Sprites: false, Tiles: false, Flow: false),
        "mac" => new(Sprites: true, Tiles: false, Flow: true),
        "atari8" or "zx-spectrum" => new(Sprites: true, Tiles: true, Flow: false),
        "msx" => new(Sprites: true, Tiles: true, Flow: true),
        "nes" or "megadrive" => new(Sprites: true, Tiles: true, Flow: false),
        "sms" or "gamegear" => new(Sprites: true, Tiles: true, Flow: false),
        "gameboy" => new(Sprites: true, Tiles: true, Flow: false),
        "lynx" => new(Sprites: true, Tiles: true, Flow: false),
        _ => new(Sprites: false, Tiles: false, Flow: true),
    };
}
