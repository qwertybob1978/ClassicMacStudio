using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Platforms.Toolchains;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// Nintendo Game Boy, built with GBDK-2020 into a cartridge ROM and run in SameBoy. The games share their rules with the
/// other platforms (the <c>*_engine.h</c> files) and have their own 20 x 18 tile presentation and native art. Their art,
/// levels, rules, tables and music are asset documents; the headers the program compiles are regenerated from them.
/// </summary>
public static class GameBoy
{
    public const string Id = "gameboy";

    /// <summary>The original Game Boy (four shades).</summary>
    public const string Dmg = "gb";

    public const string TextTemplateId = "text-screen";

    private const string Runtime = "retro_gb.h";

    /// <summary>The Game Boy Color: its own cartridges (.gbc), colour palettes and the faster CPU clock.</summary>
    public const string Cgb = "gbc";

    public static bool IsColor(string? profileId) => profileId == Cgb;

    private sealed record Game(
        RetroProjectTemplate Template, string Stem, string Main, string[] Files, string Art);

    private static readonly Game[] Games =
    [
        new(PortableGameTemplate.DepotGraphics, "depot", "gb_depot_main.c", ["depot_engine.h", "depot.cmdata"], "depot"),
        new(PortableGameTemplate.Maze, "maze", "gb_maze_main.c", ["maze_engine.h", "maze.cmlevel", "maze2.cmlevel", "maze3.cmlevel"], "maze"),
        new(PortableGameTemplate.Ledge, "ledge", "gb_ledge_main.c", ["ledge_engine.h", "ledge.cmdata"], "ledge"),
        new(Graphics(PortableGameTemplate.Flip), "flip", "gb_flip_main.c", ["flip_engine.h", "flip.cmrules"], "flip"),
        new(Graphics(PortableGameTemplate.TwentyOne), "twentyone", "gb_twentyone_main.c",
            ["twentyone_engine.h", "table_rng.h", "twentyone.cmrules"], "twentyone"),
        new(Graphics(PortableGameTemplate.Reels), "reels", "gb_reels_main.c", ["reels_engine.h", "table_rng.h", "reels.cmdata"], "reels"),
    ];

    private static RetroProjectTemplate Graphics(RetroProjectTemplate text) =>
        PortableGameTemplate.GraphicsTemplates.First(template => template.Id == text.Id + PortableGameTemplate.GraphicsSuffix);

    /// <summary>True for a template this platform offers.</summary>
    public static bool Offers(string templateId) => templateId == TextTemplateId || Games.Any(game => game.Template.Id == templateId);

    public static SourceRetroPlatform Create()
    {
        var dmg = new RetroHardwareSpec(Dmg, "Game Boy (DMG)", "Sharp SM83 4.19 MHz", 8, "160 x 144, four shades, 40 sprites",
            new GraphicsProfile(160, 144, 2, PaletteModel.Fixed, HardwareSprites: true, TileWidth: 8, TileHeight: 8),
            CanBuildAndRun: true, Notes: "Builds a .gb cartridge ROM with GBDK-2020 and runs in SameBoy (its own free boot ROM).");
        var cgb = new RetroHardwareSpec(Cgb, "Game Boy Color", "Sharp SM83 4.19 / 8.39 MHz", 8, "160 x 144, 32768 colours, 40 sprites",
            new GraphicsProfile(160, 144, 15, PaletteModel.Clut, HardwareSprites: true, TileWidth: 8, TileHeight: 8),
            CanBuildAndRun: true, Notes: "Builds a colour-only .gbc cartridge ROM with GBDK-2020 and runs in SameBoy.");
        var version = new RetroPlatformVersion("gameboy", "Cartridge (no operating system)", [dmg, cgb]);
        var meta = new DescribedRetroPlatform(
            Id, "Nintendo Game Boy",
            "Games for the Game Boy, built with GBDK-2020 into cartridge ROMs and run in SameBoy.",
            [version],
            [
                new RetroProjectTemplate(TextTemplateId, "Text screen program", "A small text program in C.", RetroSoftwareType.Desktop),
                .. Games.Select(game => game.Template),
            ],
            []);
        var profiles = version.Hardware.Select(hardware => new MacTargetProfile(
            hardware.Id, hardware.DisplayName, MacArchitecture.Sm83, 160, 144, IsColor(hardware.Id) ? DisplayColorMode.Color : DisplayColorMode.Grayscale, IsColor(hardware.Id) ? 15 : 2,
            TargetVerificationState.Candidate, graphicsBackendId: Id, isFullScreen: true) { PlatformId = Id }).ToArray();
        return new SourceRetroPlatform(meta, profiles, Main);
    }

    public static string Main(string templateId, string projectName)
    {
        var title = new string(projectName.ToUpperInvariant().Where(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '-').ToArray());
        if (title.Length > 20) title = title[..20];

        return $$"""
            /* {{title}} - a text screen program for the Game Boy (GBDK-2020). */
            #include <gb/gb.h>
            #include <gb/cgb.h>
            #include <gbdk/console.h>
            #include <stdio.h>

            void main(void)
            {
                /* A colour-only cartridge starts with all-white palettes: load the four shades. */
                if (_cpu == CGB_TYPE) cgb_compatibility();
                gotoxy(0, 1);
                printf("{{title}}");
                gotoxy(0, 4);
                printf("HELLO FROM A\nGAME BOY.");
                gotoxy(0, 8);
                printf("PRESS A");
                while (!(joypad() & J_A)) vsync();
                gotoxy(0, 10);
                printf("GOODBYE.");
                for (;;) vsync();
            }
            """;
    }

    private static string Resource(string name)
    {
        var assembly = typeof(GameBoy).Assembly;
        using var stream = assembly.GetManifestResourceStream("ClassicMacIde.GameBoy." + name)
            ?? assembly.GetManifestResourceStream("ClassicMacIde.Games." + name)
            ?? throw new InvalidOperationException($"Missing Game Boy resource '{name}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>The source and asset files of a new game project.</summary>
    internal static Dictionary<string, string> GameFiles(string templateId, string? profileId)
    {
        var game = Games.FirstOrDefault(item => item.Template.Id == templateId)
            ?? throw new ArgumentException($"'{templateId}' is not a Game Boy game.", nameof(templateId));
        var files = new Dictionary<string, string> { ["main.c"] = Resource(game.Main) };
        foreach (var name in (string[])[Runtime, "retro_gb.c", "retro_hgr_font.h", "retro_gfx.h", "retro_sound.h", .. game.Files])
            files[name] = Resource(name);
        files[game.Art + SpriteDataset.FileExtension] = Resource((IsColor(profileId) ? "gbc_" : "gb_") + game.Art + SpriteDataset.FileExtension);
        var sound = GameSoundLibrary.Create(PortableGameTemplate.BaseId(templateId), Id);
        files[game.Stem + ".cmsound"] = sound.ToJson();
        foreach (var (name, content) in Generate(name => files.GetValueOrDefault(name), files.Keys))
            files[name] = content;
        return files;
    }

    /// <summary>The headers a project compiles, made from its asset documents.</summary>
    private static IEnumerable<(string Name, string Content)> Generate(Func<string, string?> read, IEnumerable<string> assets)
    {
        foreach (var asset in assets.ToArray())
        {
            var stem = Path.GetFileNameWithoutExtension(asset);
            if (read(asset) is not { } text) continue;
            switch (Path.GetExtension(asset))
            {
                case ".cmsprites":
                    var (header, source) = GameBoyArtExporter.Export(SpriteDataset.FromJson(text));
                    yield return ("gb_art.h", header);
                    yield return ("gb_art.c", source);
                    break;
                case ".cmdata" when stem == "depot":
                    yield return ("depot_data.h", DepotLevelPack.Export(DataSet.FromJson(text)));
                    break;
                case ".cmdata":
                    yield return (stem + "_data.h", DataTableExporters.ToC(DataSet.FromJson(text)));
                    break;
                case ".cmrules":
                    yield return (stem + "_rules.h", RulesPack.FromJson(text).ToC("mac"));
                    break;
                case ".cmlevel":
                    yield return (stem + "_level.h", LevelProjectAssets.MazeLevelHeader(LevelDocument.FromJson(text), Id));
                    break;
                case ".cmsound":
                    yield return (GameSoundExporter.FileName, GameSoundExporter.Header(SoundProject.FromJson(text)));
                    break;
            }
        }
    }

    /// <summary>The asset documents a game project of this platform compiles, by file name.</summary>
    private static IReadOnlyList<string> AssetNames(string projectDirectory, string sourceFolder)
    {
        if (!File.Exists(Path.Combine(projectDirectory, sourceFolder, Runtime))) return [];
        return
        [
            .. Games.SelectMany(game => new[] { game.Art + SpriteDataset.FileExtension, game.Stem + ".cmsound" }
                    .Concat(game.Files.Where(file => Path.GetExtension(file) is ".cmdata" or ".cmrules" or ".cmlevel")))
                .Distinct()
                .Where(name => GameWorkspace.FindData(projectDirectory, sourceFolder, name) is not null),
        ];
    }

    /// <summary>Rewrites the generated headers of a game project from its assets; returns the changed files.</summary>
    internal static IReadOnlyList<string> Refresh(string projectDirectory, string sourceFolder)
    {
        var names = AssetNames(projectDirectory, sourceFolder);
        string? Read(string name) => GameWorkspace.FindData(projectDirectory, sourceFolder, name) is { } path ? File.ReadAllText(path) : null;
        return Generate(Read, names).ToArray()
            .Where(file => MacProjectSourceWriter.WriteIfChanged(Path.Combine(projectDirectory, sourceFolder, file.Name), file.Content))
            .Select(file => file.Name).ToArray();
    }

    /// <summary>
    /// The editors of a Game Boy game workspace: one for each document that reaches the program. Null for any other project.
    /// </summary>
    public static IReadOnlyList<string>? CompiledEditors(string projectDirectory, string sourceFolder)
    {
        var names = AssetNames(projectDirectory, sourceFolder);
        if (names.Count == 0) return null;
        bool Any(string extension) => names.Any(name => Path.GetExtension(name) == extension);
        var editors = new List<string>();
        if (Any(SpriteDataset.FileExtension))
        {
            editors.Add(EditorIds.Sprites);
            editors.Add(EditorIds.Palette); // shown for Game Boy Color only (EditorLayouts.Capabilities)
        }
        if (Any(".cmdata")) editors.Add(EditorIds.Data);
        if (Any(".cmrules")) editors.Add(EditorIds.Rules);
        if (Any(".cmlevel")) editors.Add(EditorIds.Level);
        if (Any(".cmsound")) editors.Add(EditorIds.Sound);
        return editors;
    }

    /// <summary>The cartridge header title: at most eleven capitals and digits.</summary>
    public static string CartridgeTitle(string name)
    {
        var title = new string(name.ToUpperInvariant().Where(char.IsAsciiLetterOrDigit).ToArray());
        return title.Length == 0 ? "PROGRAM" : title.Length > 11 ? title[..11] : title;
    }

    /// <summary>
    /// The build of a profile: the cartridge ROM, then the programmer images of its board profile in <c>build/eprom</c>.
    /// Returns the ROM path.
    /// </summary>
    internal static string PlanBuild(
        string profileId, string name, IReadOnlyList<string> sources, string projectDirectory, string repositoryRoot,
        Func<string, string?>? environment, List<string> missing, List<ToolCommand> steps, List<Action> post)
    {
        var program = Path.Combine(projectDirectory, "build", name.ToLowerInvariant() + (IsColor(profileId) ? ".gbc" : ".gb"));
        if (GbdkToolchain.Locate(repositoryRoot, environment) is not { } gbdk)
        {
            missing.Add("GBDK-2020 (extract it to .local-tools/gbdk or set GBDK_HOME)");
            return program;
        }

        var banked = sources.Any(path => File.ReadAllText(path).Contains("#pragma bank", StringComparison.Ordinal));
        var game = sources.Any(path => Path.GetFileName(path) == "retro_gb.c");
        steps.Add(gbdk.CreateBuild(sources, program, projectDirectory, CartridgeTitle(name), IsColor(profileId), banked, game));
        post.Add(() => GameBoyCartridge.ExportEprom(program, Path.Combine(projectDirectory, "build", "eprom")));
        return program;
    }
}
