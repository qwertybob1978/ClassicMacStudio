namespace ClassicMacIde.Core.Platforms;

/// <summary>
/// Which screenshot the New Project wizard shows for a starting template. The images are our own captures under
/// <c>docs/images</c> (games in <c>overview</c>, desktop applications in <c>apps</c>); the IDE ships them in its
/// <c>Previews</c> folder with the same relative paths.
/// </summary>
public static class TemplatePreviews
{
    private static readonly Dictionary<string, string> GameSuffix = new(StringComparer.Ordinal)
    {
        ["mac"] = "mac",
        ["dos-x86"] = "dos-vga",
        ["amiga"] = "amiga",
        ["c64"] = "c64",
        ["c64u"] = "c64", // the Ultimate runs the same VIC-II picture
        ["apple2"] = "apple2",
        ["atari-st"] = "atari-st",
    };

    // Desktop applications: template id -> platform id -> image under docs/images.
    private static readonly Dictionary<string, Dictionary<string, string>> Desktop = new(StringComparer.Ordinal)
    {
        ["word-processor"] = new()
        {
            ["mac"] = "apps/word-processor-mac-plus.png",
            ["c64"] = "apps/word-processor-c64.png",
            ["c64u"] = "apps/word-processor-c64.png",
            ["amiga"] = "apps/word-processor-amiga-1200.png",
            ["dos-x86"] = "apps/word-processor-dos-hercules.png",
            ["atari8"] = "apps/word-processor-atari8.png",
            ["zx-spectrum"] = "apps/word-processor-zx-spectrum.png",
            ["vic20"] = "apps/word-processor-vic20.png",
            ["atari-st"] = "apps/word-processor-atari-st.png",
            ["riscpc"] = "platforms/riscpc-word-processor.png",
            ["archimedes"] = "platforms/riscpc-word-processor.png",
        },
        ["spreadsheet"] = new()
        {
            ["mac"] = "apps/spreadsheet-mac-plus.png",
            ["c64"] = "apps/spreadsheet-c64.png",
            ["c64u"] = "apps/spreadsheet-c64.png",
            ["amiga"] = "apps/spreadsheet-amiga-1200.png",
            ["dos-x86"] = "apps/spreadsheet-dos-vga.png",
            ["apple2"] = "apps/spreadsheet-apple2e.png",
            ["atari8"] = "apps/spreadsheet-atari8.png",
            ["zx-spectrum"] = "apps/spreadsheet-zx-spectrum.png",
            ["atari-st"] = "apps/spreadsheet-atari-st.png",
            ["riscpc"] = "platforms/riscpc-spreadsheet.png",
            ["archimedes"] = "platforms/riscpc-spreadsheet.png",
        },
        ["hello-window"] = new() { ["archimedes"] = "platforms/archimedes-hello-window.png" },
        ["gfxwin-form"] = new() { ["c64"] = "gfxwin-c64-form.png", ["c64u"] = "gfxwin-c64-form.png" },
        ["petwin-form"] = new()
        {
            ["c64"] = "gfxwin-c64-dialog.png", ["c64u"] = "gfxwin-c64-dialog.png",
            ["atari8"] = "apps/petwin-form-atari8.png", ["zx-spectrum"] = "apps/petwin-form-zx-spectrum.png",
            ["vic20"] = "apps/petwin-form-vic20.png",
        },
        ["lvgl-form"] = new() { ["mac"] = "mac-lvgl-form.png" },
    };

    // The game templates that have captures in docs/images/overview.
    private static readonly HashSet<string> Games = new(StringComparer.Ordinal)
    {
        "bellroot-caravan", "canyon-strike", "cellar-chase", "comet-courier", "crypt-delve", "depot-shift", "ember-ledges",
        "flip-fields", "floodplain-signals", "glass-archive", "harbor-management", "hcm", "kiln-circuit", "lucky-reels",
        "metro-planner", "orbit-pinball", "portable-puzzle", "starfall-guard", "sunset-circuit", "torchlight-crypt",
        "touchline-football", "twentyone-table", "vector-arena", "watershed-strategy",
        "mars-conquest", "lantern-reach", "thistle-raid",
    };

    // Captures that exist only outside docs/images/overview (older screenshots in docs/images/games).
    private static readonly Dictionary<(string Game, string Suffix), string> OtherCaptures = new()
    {
        [("hcm", "c64")] = "games/hcm-c64-title.png",
        [("mars-conquest", "mac")] = "overview/mars-conquest-mac-preview.png",
        [("mars-conquest", "dos-vga")] = "overview/mars-conquest-dos-vga-preview.png",
        [("mars-conquest", "amiga")] = "overview/mars-conquest-amiga-preview.png",
        [("mars-conquest", "apple2")] = "overview/mars-conquest-apple2-preview.png",
    };

    // Games whose capture is withheld because it did not show the game (see docs/games-overview.md).
    private static readonly HashSet<string> Withheld = new(StringComparer.Ordinal) { "pong-duel" };

    /// <summary>The image of a template relative to <c>docs/images</c>, or null when none was captured.</summary>
    public static string? RelativePath(string platformId, string templateId)
    {
        templateId = Source.DesktopEditions.BaseTemplate(templateId);
        if (Desktop.TryGetValue(templateId, out var byPlatform))
        {
            return byPlatform.GetValueOrDefault(platformId);
        }

        var slug = templateId.EndsWith("+gfx", StringComparison.Ordinal) ? templateId[..^4] : templateId;
        if (platformId == "gameboy")
        {
            // Game Boy captures are the handheld's own screens in docs/images/platforms.
            return Games.Contains(slug) ? $"platforms/gameboy-{slug}-{(slug == "lucky-reels" ? "title" : "play")}.png" : null;
        }
        if (slug == "mars-conquest" && platformId == PlatformFamily.UltimateId)
            return "overview/mars-conquest-ultimate-title.png";
        if (Withheld.Contains(slug) || !Games.Contains(slug) || !GameSuffix.TryGetValue(platformId, out var suffix))
        {
            return null;
        }

        return OtherCaptures.GetValueOrDefault((slug, suffix)) ?? $"overview/{slug}-{suffix}.png";
    }

    /// <summary>The existing image file for a template, looking in each of <paramref name="imageRoots"/> in turn.</summary>
    public static string? Find(string platformId, string templateId, IEnumerable<string> imageRoots)
    {
        if (RelativePath(platformId, templateId) is not { } relative)
        {
            return null;
        }

        return imageRoots.Select(root => Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar))).FirstOrDefault(File.Exists);
    }
}
