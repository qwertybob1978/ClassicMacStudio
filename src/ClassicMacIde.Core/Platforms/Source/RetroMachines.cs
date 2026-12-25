using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>Which compiler builds a <see cref="RetroMachine"/>.</summary>
public enum MachineToolchain
{
    Cc65,
    Z88dk,
}

/// <summary>One hardware configuration of a <see cref="RetroMachine"/>.</summary>
/// <param name="Target">The compiler target: <c>cl65 -t</c> or the <c>zcc +</c> name.</param>
/// <param name="CompilerArguments">Extra compiler arguments (linker configuration, subtype, output options).</param>
/// <param name="Extension">The file the build leaves in <c>build/</c>, with its dot.</param>
/// <param name="EmulatorArguments">Arguments that select this hardware in the machine's emulator.</param>
public sealed record MachineProfile(
    string Id,
    string Name,
    string Cpu,
    int RamKilobytes,
    string Video,
    int Width,
    int Height,
    int Columns,
    int Rows,
    string Target,
    string Extension,
    IReadOnlyList<string> CompilerArguments,
    IReadOnlyList<string> EmulatorArguments,
    string Notes)
{
    /// <summary>Portable text programs that do not fit this configuration (established by compiling them).</summary>
    public IReadOnlyList<string> Excluded { get; init; } = [];
}

/// <summary>
/// A machine of the expansion plan that is supported at the text stage: C programs in character mode, the portable
/// text games and the spreadsheet where they fit, one build output and one emulator. No editors, no graphics backend
/// and no music yet.
/// </summary>
public sealed record RetroMachine(
    string PlatformId,
    string DisplayName,
    string Description,
    string OsName,
    MachineToolchain Toolchain,
    MacArchitecture Architecture,
    string EmulatorId,
    IReadOnlyList<MachineProfile> Profiles)
{
    /// <summary>Bytes of static game data the asset editors allow on the machine (the roomiest configuration).</summary>
    public int AssetBudget { get; init; } = 8 * 1024;

    public string? TextBackendOverride { get; init; }

    /// <summary>The spreadsheet's terminal layer, or null when the machine has none.</summary>
    public string? SpreadsheetTerminal { get; init; }

    /// <summary>Editors this machine has besides <see cref="RetroMachines.Editors"/>; every one of its games uses them.</summary>
    public IReadOnlyList<string> ExtraEditors { get; init; } = [];
    /// <summary>Embedded runtime sources every project of the machine carries (C and headers).</summary>
    public IReadOnlyList<string> RuntimeSources { get; init; } = [];

    public bool HasSpreadsheet => SpreadsheetTerminal is not null;

    /// <summary>The character-cell backend of the portable games.</summary>
    public string TextBackend => TextBackendOverride ?? "retro_game_mcc65.c";

    public MachineProfile Profile(string profileId) =>
        Profiles.FirstOrDefault(profile => profile.Id == profileId) ?? Profiles[0];
}

/// <summary>The table of the text-stage machines and what the rest of the IDE needs to know about them.</summary>
public static class RetroMachines
{
    public const string PetId = "pet";
    public const string Plus4Id = "plus4";
    public const string OricId = "oric";
    public const string BbcId = "bbc";
    public const string CpcId = "cpc";
    public const string SorcererId = "sorcerer";

    /// <summary>The character set of an Exidy Sorcerer project: the shapes of codes 192-255.</summary>
    public const string SorcererCharset = "sorcerer_glyphs";

    /// <summary>Bytes the monitor's work area and the stack need at the top of an Exidy Sorcerer's RAM.</summary>
    public const int SorcererReserve = 0x200;
    public const string Trs80Id = "trs80";
    public const string OsborneId = "osborne1";
    public const string OsborneSingle = "osborne1-sd";
    public const string OsborneDouble = "osborne1-dd";

    /// <summary>
    /// Highest address an Osborne 1 program may reach: a 60 KB CP/M 2.2 has its BDOS near 0xDC00 (assumed, not read
    /// from a machine), and the stack grows down from there.
    /// </summary>
    public const int OsborneMemoryTop = 0xD000;

    /// <summary>Highest address a CPC program may use: AMSDOS keeps its workspace above this.</summary>
    public const int CpcMemoryTop = 0xA6FC;

    private static readonly string[] CpcArguments =
        ["-subtype=dsk", "-create-app", "-m", "-Cz--blockname", "-CzGAME", "-lm"];

    private static readonly string[] Trs80Arguments =
        ["-clib=classic", "-subtype=none", "-pragma-define:CRT_ORG_CODE=0x3000", "-pragma-define:REGISTER_SP=0xF400", "-D__TRS80M4__", "-m"];

    public const string SpreadsheetNote = "The spreadsheet is offered where it fits.";

    /// <summary>The portable games with a character-cell (40 x 16) edition.</summary>
    public static IReadOnlyList<RetroProjectTemplate> TextGames { get; } =
    [
        new(PortableGameTemplate.PuzzleId, "Switchboard puzzle", "Turn off the whole board by toggling cells and their neighbours.", RetroSoftwareType.Game),
        PortableGameTemplate.Depot, PortableGameTemplate.Harbor, PortableGameTemplate.Watershed, PortableGameTemplate.Touchline,
        PortableGameTemplate.Hcm, PortableGameTemplate.CryptDelve, PortableGameTemplate.PongDuel,
        .. WorkshopGameAssets.TextTemplates, .. PortableGameTemplate.TableGames,
    ];

    public static IReadOnlyList<RetroMachine> All { get; } =
    [
        new(PetId, "Commodore PET",
            "Text programs and games for the Commodore PET, built with cc65 into a PRG file.",
            "BASIC 4", MachineToolchain.Cc65, MacArchitecture.Mos6502, "vice-pet",
            [
                new("pet-4032", "PET 4032 (40 columns, 32 KB)", "MOS 6502 1 MHz", 32, "40 x 25 text", 320, 200, 40, 25,
                    "pet", ".prg", [], ["-model", "4032"], "Builds with cc65 and runs in VICE (xpet).")
                { Excluded = [Apps.SpreadsheetApp.TemplateId] },
                new("pet-8032", "PET 8032 (80 columns, 32 KB)", "MOS 6502 1 MHz", 32, "80 x 25 text", 640, 200, 80, 25,
                    "pet", ".prg", [], ["-model", "8032"], "Builds with cc65 and runs in VICE (xpet). Programs use the left 40 columns.")
                { Excluded = [Apps.SpreadsheetApp.TemplateId] },
            ])
        { SpreadsheetTerminal = "ss_term_cc65.c" },
        new(Plus4Id, "Commodore Plus/4 and C16",
            "Text programs and games for the Commodore Plus/4, C16 and C116 (TED), built with cc65 into a PRG file.",
            "BASIC 3.5", MachineToolchain.Cc65, MacArchitecture.Mos6502, "vice-plus4",
            [
                new("plus4-pal", "Plus/4 (64 KB, PAL)", "MOS 8501 1.77 MHz", 64, "40 x 25 text, 121 colours (TED)", 320, 200, 40, 25,
                    "plus4", ".prg", [], ["-model", "plus4pal"], "Builds with cc65 and runs in VICE (xplus4)."),
                new("c16-pal", "C16 (16 KB, PAL)", "MOS 7501 1.77 MHz", 16, "40 x 25 text, 121 colours (TED)", 320, 200, 40, 25,
                    "c16", ".prg", [], ["-model", "c16pal"], "Builds with cc65 and runs in VICE (xplus4). Only about 12 KB for the program.")
                { Excluded = [PortableGameTemplate.HcmId, PortableGameTemplate.WatershedId, PortableGameTemplate.CryptDelveId, Apps.SpreadsheetApp.TemplateId] },
                new("c16-32k-pal", "C16 expanded to 32 KB (PAL)", "MOS 7501 1.77 MHz", 32, "40 x 25 text, 121 colours (TED)", 320, 200, 40, 25,
                    "c16", ".prg", ["-C", "c16-32k.cfg"], ["-model", "c16pal", "-ramsize", "32"], "Builds with cc65 and runs in VICE (xplus4).")
                { Excluded = [PortableGameTemplate.HcmId, Apps.SpreadsheetApp.TemplateId] },
            ])
        { SpreadsheetTerminal = "ss_term_cc65.c" },
        new(OricId, "Oric Atmos and Telestrat",
            "Text programs and games for the Oric Atmos and Telestrat, built with cc65 into a TAP tape file.",
            "Oric BASIC 1.1", MachineToolchain.Cc65, MacArchitecture.Mos6502, "oricutron",
            [
                new("oric-atmos", "Oric Atmos (48 KB)", "MOS 6502A 1 MHz", 48, "40 x 28 text, 8 colours", 240, 224, 40, 27,
                    "atmos", ".tap", [], ["-ma"], "Builds with cc65; runs in Oricutron when you have installed it.")
                { Excluded = [Apps.SpreadsheetApp.TemplateId] },
                new("oric-telestrat", "Oric Telestrat", "MOS 6502A 1 MHz", 64, "40 x 28 text, 8 colours", 240, 224, 40, 27,
                    "telestrat", ".tap", [], ["-mt"], "Builds with cc65; runs in Oricutron when you have installed it."),
            ])
        { SpreadsheetTerminal = "ss_term_cc65.c" },
        new(BbcId, "BBC Micro and Master 128",
            "MODE 7 text programs and games for the BBC Micro B and Master 128, built with cc65 into a bootable DFS disk.",
            "MOS 1.2 / 3.20", MachineToolchain.Cc65, MacArchitecture.Mos6502, "b-em",
            [
                new("bbc-b", "BBC Micro Model B (32 KB, disc)", "MOS 6512 2 MHz", 32, "MODE 7: 40 x 25 teletext", 320, 250, 40, 25,
                    "none", ".bin", ["-D__BBC__"], ["-m3"], "Builds with cc65 and boots in B-em from an SSD disk. About 24 KB for the program.")
                { Excluded = [PortableGameTemplate.HcmId] },
                new("bbc-master128", "BBC Master 128", "65C12 2 MHz", 128, "MODE 7: 40 x 25 teletext", 320, 250, 40, 25,
                    "none", ".bin", ["-D__BBC__"], ["-m10"], "The same program as the Model B build. Not seen running on a Master: B-em's autoboot did not start any disk there.")
                { Excluded = [PortableGameTemplate.HcmId] },
            ])
        { TextBackendOverride = "retro_game_bbc.c" },
        new(CpcId, "Amstrad CPC",
            "Mode 1 text programs, games and a spreadsheet for the Amstrad CPC, built with Z88DK into an AMSDOS disk image.",
            "AMSDOS / Locomotive BASIC", MachineToolchain.Z88dk, MacArchitecture.Z80, "caprice32",
            [
                new("cpc6128", "Amstrad CPC6128 (128 KB, disc)", "Z80A 4 MHz", 128, "Mode 1: 40 x 25, 4 colours", 320, 200, 40, 25,
                    "cpc", ".bin", CpcArguments, ["--override=system.model=2"], "Builds with Z88DK and runs in Caprice32 from a disk image."),
                new("cpc464", "Amstrad CPC464 (64 KB, DDI-1 disc)", "Z80A 4 MHz", 64, "Mode 1: 40 x 25, 4 colours", 320, 200, 40, 25,
                    "cpc", ".bin", CpcArguments, ["--override=system.model=0"], "The same program as the CPC6128 build, loaded from disc."),
            ])
        { TextBackendOverride = "retro_game_cpc.c", SpreadsheetTerminal = "ss_term_cpc.c" },
        new(SorcererId, "Exidy Sorcerer",
            "Character programs, games and a spreadsheet for the Exidy Sorcerer (64 x 30, programmable characters), built with Z88DK into a cassette file.",
            "Power-on Monitor 1.0", MachineToolchain.Z88dk, MacArchitecture.Z80, "mame-sorcerer",
            [
                new("sorcerer-48k", "Exidy Sorcerer (48 KB)", "Z80 2.1 MHz", 48, "64 x 30 characters, monochrome", 512, 240, 64, 30,
                    "srr", ".bin", ["-create-app", "-m"], ["-ramsize", "48K"], "Builds with Z88DK into a tape file; runs in MAME."),
                new("sorcerer-32k", "Exidy Sorcerer (32 KB)", "Z80 2.1 MHz", 32, "64 x 30 characters, monochrome", 512, 240, 64, 30,
                    "srr", ".bin", ["-create-app", "-m"], ["-ramsize", "32K"], "Builds with Z88DK into a tape file; runs in MAME.")
                { Excluded = [Apps.SpreadsheetApp.TemplateId] },
            ])
        { TextBackendOverride = "retro_game_sorcerer.c", SpreadsheetTerminal = "ss_term_sorcerer.c", ExtraEditors = [EditorIds.Charset] },
        new(Trs80Id, "TRS-80 Model 4 and 4P",
            "Text and block-graphics programs, games and a spreadsheet for the TRS-80 Model 4 and 4P, built with Z88DK into a self-booting disk and a /CMD file.",
            "Model 4 native mode (no DOS)", MachineToolchain.Z88dk, MacArchitecture.Z80, "trs80gp",
            [
                new("trs80-model4", "TRS-80 Model 4 (64 KB, disk)", "Z80A 4 MHz", 64, "80 x 24 text, 160 x 72 block graphics, monochrome", 640, 240, 80, 24,
                    "z80", ".bin", Trs80Arguments, ["-m4"], "Builds with Z88DK and boots from its own disk in trs80gp."),
                new("trs80-model4p", "TRS-80 Model 4P (64 KB, disk)", "Z80A 4 MHz", 64, "80 x 24 text, 160 x 72 block graphics, monochrome", 640, 240, 80, 24,
                    "z80", ".bin", Trs80Arguments, ["-m4p"], "The same disk as the Model 4; boots in trs80gp as a Model 4P."),
            ])
        {
            TextBackendOverride = "retro_game_trs80.c",
            SpreadsheetTerminal = "ss_term_trs80.c",
            RuntimeSources = ["trs80m4.h", "trs80m4.c", "trs80m4_disk.c"],
            AssetBudget = 12 * 1024,
        },
        new(OsborneId, "Osborne 1",
            "Text programs, games and applications for the Osborne 1 under CP/M 2.2, built with Z88DK into a COM file and an Osborne floppy image.",
            "CP/M 2.2", MachineToolchain.Z88dk, MacArchitecture.Z80, "mame-osborne1",
            [
                new(OsborneSingle, "Osborne 1 (single density)", "Z80A 4 MHz", 64, "52 x 24 text", 416, 240, 52, 24,
                    "cpm", ".com", ["-m"], ["osborne1"], "Builds with Z88DK into a single-density (92 KB) disk; runs in MAME with your own ROMs."),
                new(OsborneDouble, "Osborne 1 (double-density upgrade)", "Z80A 4 MHz", 64, "52 x 24 text", 416, 240, 52, 24,
                    "cpm", ".com", ["-m"], ["osborne1"], "The same program on a double-density (185 KB) disk, for machines with the upgrade."),
            ])
        { TextBackendOverride = "retro_game_osborne.c", SpreadsheetTerminal = "ss_term_osborne.c" },
    ];

    /// <summary>The runtime sources of a machine by file name, to be copied into a new project.</summary>
    public static IReadOnlyDictionary<string, string> Runtime(string platformId) =>
        (Find(platformId)?.RuntimeSources ?? []).ToDictionary(name => name, Trs80Resource);

    private static string Trs80Resource(string name)
    {
        using var stream = typeof(RetroMachines).Assembly.GetManifestResourceStream("ClassicMacIde.Trs80." + name)
            ?? throw new InvalidOperationException($"Missing TRS-80 runtime resource '{name}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static RetroMachine? Find(string? platformId) => All.FirstOrDefault(machine => machine.PlatformId == platformId);

    public static bool Includes(string? platformId) => Find(platformId) is not null;

    /// <summary>The editors a text-stage machine can use: each one has a document that a text game compiles.</summary>
    public static IReadOnlyList<string> Editors { get; } =
        [EditorIds.Data, EditorIds.Rules, EditorIds.Scene, EditorIds.Hex, EditorIds.Config, EditorIds.Generator, EditorIds.Tiles, EditorIds.Tests];

    /// <summary>
    /// Whether an editor's document reaches the text edition of a kind of game. The text games draw characters, so the
    /// sprite, tile-art, palette, charset, level and sound documents of the graphical editions change nothing.
    /// </summary>
    public static bool EditorApplies(GameProfile game, string editorId) => editorId == EditorIds.Tests || (game.Id switch
    {
        "board-cards" => [EditorIds.Rules],
        "adventure-scene" or "museum-mystery" => [EditorIds.Scene, EditorIds.Data],
        "management" => [EditorIds.Data],
        "sports-turn" => [EditorIds.Data, EditorIds.Config],
        "strategy-hex" => [EditorIds.Hex, EditorIds.Data],
        "RPG_PARTY" => [EditorIds.Tiles, EditorIds.Data, EditorIds.Scene, EditorIds.Config],
        "TACTICS_GRID" => [EditorIds.Tiles, EditorIds.Data, EditorIds.Config],
        "roguelike" => [EditorIds.Generator],
        "puzzle-grid" => [EditorIds.Data],
        _ => Array.Empty<string>(),
    }).Contains(editorId);

    /// <summary>The editors of one machine: <see cref="Editors"/> and its own extra ones.</summary>
    public static IReadOnlyList<string> EditorsOf(string platformId) => [.. Editors, .. Find(platformId)?.ExtraEditors ?? []];

    /// <summary>False when a template is known not to fit the hardware; true for every other platform.</summary>
    public static bool Offers(string platformId, string hardwareId, string templateId) =>
        Find(platformId) is not { } machine || !machine.Profile(hardwareId).Excluded.Contains(templateId);

    /// <summary>True when the text spreadsheet (ss_text.c on the conio terminal layer) is offered for the hardware.</summary>
    public static bool Spreadsheet(string platformId, string hardwareId) =>
        Find(platformId) is { HasSpreadsheet: true } && Offers(platformId, hardwareId, Apps.SpreadsheetApp.TemplateId);

    public static SourceRetroPlatform Create(RetroMachine machine)
    {
        var hardware = machine.Profiles.Select(profile => new RetroHardwareSpec(
            profile.Id, profile.Name, profile.Cpu, profile.RamKilobytes, profile.Video,
            new GraphicsProfile(profile.Width, profile.Height, 4, PaletteModel.Fixed), CanBuildAndRun: true, Notes: profile.Notes)).ToArray();
        var templates = new List<RetroProjectTemplate>
        {
            new(ClassicComputers.TextTemplateId, "Text screen program", "A character-mode program in C.", RetroSoftwareType.Desktop),
        };
        // Crypt Delve, Pong Duel and the workshop games are appended by DescribedRetroPlatform.GetTemplates.
        templates.AddRange(TextGames.Where(game => !IsAppended(game.Id)));
        var meta = new DescribedRetroPlatform(machine.PlatformId, machine.DisplayName, machine.Description,
            [new RetroPlatformVersion(machine.PlatformId + "-os", machine.OsName, hardware)], templates, []);
        var profiles = machine.Profiles.Select(profile => new MacTargetProfile(
            profile.Id, profile.Name, machine.Architecture, profile.Width, profile.Height, DisplayColorMode.Color, 4,
            TargetVerificationState.Candidate, graphicsBackendId: "text", isFullScreen: true)
        { PlatformId = machine.PlatformId }).ToArray();
        return new SourceRetroPlatform(meta, profiles, (_, name) => MainSource(machine, name));
    }

    private static bool IsAppended(string id) =>
        id is PortableGameTemplate.CryptDelveId or PortableGameTemplate.PongDuelId ||
        WorkshopGameAssets.TextTemplates.Any(template => template.Id == id);

    /// <summary>The starter program of a machine.</summary>
    public static string MainSource(RetroMachine machine, string projectName)
    {
        var title = new string(projectName.ToUpperInvariant().Where(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '-').ToArray());
        var columns = machine.Profiles.Min(profile => profile.Columns);
        title = title.Length > columns - 4 ? title[..Math.Max(0, columns - 4)] : title;
        if (machine.PlatformId == BbcId)
        {
            return BbcRuntime.MainSource(title);
        }

        if (machine.PlatformId == SorcererId)
        {
            return SorcererMainSource(title);
        }

        if (machine.PlatformId == OsborneId)
        {
            return $$"""
              /* {{title}} - a text screen program for the Osborne 1 (CP/M 2.2, Z88DK). */
              #include <stdio.h>
              #include <cpm.h>

              int main(void)
              {
                  putchar(26); /* clear the screen */
                  puts("HELLO FROM");
                  puts("{{title}}");
                  puts("");
                  puts("PRESS A KEY");
                  while ((bdos(CPM_DCIO, 0xFF) & 0xFF) == 0) { }
                  return 0;
              }
              """;
        }

        if (machine.PlatformId == Trs80Id)
        {
            return Trs80MainSource(title);
        }

        return machine.Toolchain == MachineToolchain.Cc65
            ? $$"""
              /* {{title}} - a text screen program for the {{machine.DisplayName}} (cc65). */
              #include <conio.h>

              int main(void)
              {
                  clrscr();
                  cputsxy(1, 2, "HELLO FROM");
                  cputsxy(1, 3, "{{title}}");
                  cputsxy(1, 5, "PRESS A KEY");
                  cgetc();
                  return 0;
              }
              """
            : $$"""
              /* {{title}} - a text screen program for the {{machine.DisplayName}} (Z88DK). */
              #include <stdio.h>
              #include <stdlib.h>

              int main(void)
              {
                  putchar(12); /* clear the screen */
                  puts("HELLO FROM");
                  puts("{{title}}");
                  puts("");
                  puts("PRESS A KEY");
                  fgetc_cons();
                  return 0;
              }
              """;
    }

    /// <summary>Adds the header of the Sorcerer character set (and the set itself when the project has none yet).</summary>
    internal static void AddSorcererGlyphs(IDictionary<string, string> sources)
    {
        var name = SorcererCharset + CharsetDocument.FileExtension;
        if (!sources.TryGetValue(name, out var json))
        {
            json = PortableGameTemplate.Resources(name)[name];
            sources[name] = json;
        }

        sources[SorcererCharset + ".h"] = SorcererGlyphHeader(json);
    }

    /// <summary>The header of a Sorcerer character set. The C names do not follow the set's own name, so a set made
    /// anew in the editor still builds.</summary>
    internal static string SorcererGlyphHeader(string json)
    {
        var document = CharsetDocument.FromJson(json);
        document.Name = "sorc";
        return document.ToC();
    }

    /// <summary>The Sorcerer starter: it loads the project's character set and draws with it.</summary>
    private static string SorcererMainSource(string title) => $$"""
        /* {{title}} - a character screen program for the Exidy Sorcerer (Z88DK).
           The shapes are sorcerer_glyphs.cmchars: edit them in the Charset editor. */
        #include "sorcerer_screen.h"
        #include "sorcerer_glyphs.h"

        #define GLYPH(n) ((unsigned char)(SORC_FIRST + (n)))

        int main(void)
        {
            unsigned char i;
            sorc_load(SORC_FIRST, SORC_COUNT, sorc_glyphs);
            sorc_clear();
            for (i = 0; i < 40; ++i) {
                sorc_put((unsigned char)(12 + i), 8, GLYPH(1));
                sorc_put((unsigned char)(12 + i), 21, GLYPH(1));
            }
            sorc_put(11, 8, GLYPH(0));
            sorc_put(52, 8, GLYPH(2));
            sorc_put(11, 21, GLYPH(4));
            sorc_put(52, 21, GLYPH(5));
            for (i = 9; i < 21; ++i) {
                sorc_put(11, i, GLYPH(3));
                sorc_put(52, i, GLYPH(3));
            }
            sorc_print(16, 11, "HELLO FROM");
            sorc_print(16, 12, "{{title}}");
            for (i = 6; i < 16; ++i) sorc_put((unsigned char)(16 + 2 * (i - 6)), 15, GLYPH(i));
            sorc_print(16, 18, "PRESS A KEY");
            while (!sorc_key()) {
            }
            return 0;
        }
        """;

    private static string Trs80MainSource(string title) => $$"""
        /* {{title}} - a text and block-graphics program for the TRS-80 Model 4 and 4P (Z88DK). */
        #include <stdio.h>
        #include "trs80m4.h"

        int main(void)
        {
            unsigned char x;
            m4_init(80);                      /* 80 x 24; m4_init(40) gives wide characters */
            puts("HELLO FROM");
            puts("{{title}}");

            /* block graphics: 160 x 72 pixels */
            for (x = 0; x < 144; ++x) {
                m4_plot((unsigned char)(x + 8), (unsigned char)(60 - (x % 48 < 24 ? x % 48 : 47 - x % 48)), 1);
                m4_plot((unsigned char)(x + 8), 66, 1);
            }

            m4_text(0, 23, "PRESS A KEY", 0);
            m4_wait_key();
            m4_sound(60, 100);
            m4_text(0, 23, "DONE. PRESS RESET TO RESTART.", 0);
            return 0;                         /* the runtime halts here */
        }
        """;

    /// <summary>The build of a machine project: the steps and the program they make, or the missing compiler.</summary>
    internal static string PlanBuild(
        RetroMachine machine, string profileId, string name, IReadOnlyList<string> sources, string projectDirectory,
        string repositoryRoot, Func<string, string?>? environment, List<BuildFile> files, List<ToolCommand> steps,
        List<string> missing)
    {
        var profile = machine.Profile(profileId);
        var buildDirectory = Path.Combine(projectDirectory, "build");
        var baseName = Path.Combine(buildDirectory, name.ToLowerInvariant());
        var program = baseName + profile.Extension;
        if (machine.PlatformId == Trs80Id)
        {
            PlanTrs80(profile, baseName, sources, projectDirectory, repositoryRoot, environment, files, steps, missing);
            return program;
        }

        if (machine.Toolchain == MachineToolchain.Cc65)
        {
            if (Cc65Toolchain.Locate(repositoryRoot, environment) is { } cc65)
            {
                IReadOnlyList<string> extra = profile.CompilerArguments;
                if (machine.PlatformId == BbcId)
                {
                    var startup = Path.Combine(buildDirectory, "bbc_crt0.s");
                    var config = Path.Combine(buildDirectory, "bbc.cfg");
                    files.Add(new BuildFile(startup, BbcRuntime.StartupSource));
                    files.Add(new BuildFile(config, BbcRuntime.LinkerConfig));
                    sources = [startup, .. sources];
                    extra = [.. extra, "-C", config];
                }

                var build = cc65.CreateBuild(profile.Target, sources, program, projectDirectory);
                steps.Add(build with { Arguments = [.. build.Arguments.Take(2), .. extra, .. build.Arguments.Skip(2)] });
            }
            else
            {
                missing.Add("cc65 (extract it to .local-tools/cc65 or set CC65_HOME)");
            }
        }
        else if (Z88dkToolchain.Locate(repositoryRoot, environment) is { } z88dk)
        {
            // With -subtype=... -create-app Z88DK names its own files; a plain CP/M build writes the COM file itself.
            var build = z88dk.CreateBuild(profile.Target, sources, profile.Extension == ".com" ? program : baseName + ".bin", projectDirectory);
            steps.Add(build with { Arguments = [.. build.Arguments.Take(1), .. profile.CompilerArguments, .. build.Arguments.Skip(1)] });
        }
        else
        {
            missing.Add("Z88DK (extract it to .local-tools/z88dk or set Z88DK_HOME)");
        }

        return program;
    }

    /// <summary>The program with the bare Z80 startup of Z88DK, and the boot sector that loads it.</summary>
    private static void PlanTrs80(
        MachineProfile profile, string baseName, IReadOnlyList<string> sources, string projectDirectory,
        string repositoryRoot, Func<string, string?>? environment, List<BuildFile> files, List<ToolCommand> steps,
        List<string> missing)
    {
        if (Z88dkToolchain.Locate(repositoryRoot, environment) is not { } z88dk)
        {
            missing.Add("Z88DK (extract it to .local-tools/z88dk or set Z88DK_HOME)");
            return;
        }

        var build = z88dk.CreateBuild(profile.Target, sources, baseName + ".bin", projectDirectory);
        steps.Add(build with { Arguments = [.. build.Arguments.Take(1), .. profile.CompilerArguments, .. build.Arguments.Skip(1)] });

        var boot = Path.Combine(projectDirectory, "build", "trs80m4_boot.asm");
        files.Add(new BuildFile(boot, Trs80Resource("trs80m4_boot.asm").ReplaceLineEndings("\n")));
        var assembler = Path.Combine(z88dk.Home, "bin", OperatingSystem.IsWindows() ? "z88dk-z80asm.exe" : "z88dk-z80asm");
        steps.Add(new ToolCommand(assembler, ["-b", "-o" + Path.ChangeExtension(boot, ".boot"), boot], projectDirectory, build.Environment));
    }

    /// <summary>Fails when the linker map shows static data above <see cref="CpcMemoryTop"/>.</summary>
    public static void CheckCpcSize(string mapFile) =>
        CheckMemoryTop(mapFile, CpcMemoryTop, "an Amstrad CPC with AMSDOS");

    /// <summary>Fails when the linker map shows static data above <see cref="OsborneMemoryTop"/>.</summary>
    public static void CheckOsborneSize(string mapFile) =>
        CheckMemoryTop(mapFile, OsborneMemoryTop, "an Osborne 1 with 60 KB CP/M");

    private static void CheckMemoryTop(string mapFile, int top, string machine)
    {
        foreach (var line in File.ReadLines(mapFile))
        {
            if (!line.StartsWith("__BSS_END_tail ", StringComparison.Ordinal))
            {
                continue;
            }

            var end = Convert.ToInt32(line.Split('$')[1].Split(' ', ';')[0], 16);
            if (end > top)
            {
                throw new InvalidDataException($"The program needs {end - top} bytes more than {machine} has free.");
            }

            return;
        }
    }

    /// <summary>The RAM size of an Exidy Sorcerer profile ends the program's memory.</summary>
    public static int SorcererMemoryTop(string profileId) =>
        Find(SorcererId)!.Profile(profileId).RamKilobytes * 1024 - SorcererReserve;

    /// <summary>Fails when the linker map shows static data above what the machine has free.</summary>
    public static void CheckSorcererSize(string mapFile, string profileId) =>
        CheckMemoryTop(mapFile, SorcererMemoryTop(profileId), "this Exidy Sorcerer");

    /// <summary>
    /// The quickload file MAME reads (its "Z80 binary" format): seven bytes that are skipped, a name ended by 1Ah, the
    /// start address to run, the first and last address to fill, then the program. It loads at once; the cassette file
    /// beside it is what a real Sorcerer loads.
    /// </summary>
    public static byte[] SorcererQuickload(string name, byte[] program)
    {
        ArgumentNullException.ThrowIfNull(program);
        const int Origin = 0x100;
        var bytes = new List<byte>("CLSTUD\0"u8.ToArray());
        bytes.AddRange(System.Text.Encoding.ASCII.GetBytes(name));
        bytes.Add(0x1A);
        foreach (var address in new[] { Origin, Origin, Origin + program.Length - 1 })
        {
            bytes.Add((byte)address);
            bytes.Add((byte)(address >> 8));
        }

        bytes.AddRange(program);
        return [.. bytes];
    }

    /// <summary>The file the emulator starts when it is not the program itself, and the step that makes it.</summary>
    internal static string? DiskImage(RetroMachine machine, string profileId, string program, List<Action> post)
    {
        if (machine.PlatformId == SorcererId)
        {
            // Z88DK writes the cassette file (.srr) and its audio (.wav); MAME gets the quickload copy of the program.
            var quick = Path.ChangeExtension(program, null) + "-quick.bin";
            post.Add(() =>
            {
                CheckSorcererSize(Path.ChangeExtension(program, ".map"), profileId);
                File.WriteAllBytes(quick, SorcererQuickload(Path.GetFileNameWithoutExtension(program), File.ReadAllBytes(program)));
            });
            return quick;
        }

        if (machine.PlatformId == OsborneId)
        {
            var image = Path.ChangeExtension(program, ".imd");
            var dense = profileId == OsborneDouble;
            post.Add(() =>
            {
                CheckOsborneSize(Path.ChangeExtension(program, ".map"));
                var system = OsborneDisk.ReadSystemTracks(ToolDirectories.Environment(OsborneDisk.SystemDiskVariable), dense);
                File.WriteAllBytes(image, OsborneDisk.Create(Path.GetFileNameWithoutExtension(program),
                    File.ReadAllBytes(program), dense, system));
            });
            return image;
        }

        if (machine.PlatformId == Trs80Id)
        {
            var image = Path.ChangeExtension(program, ".jv3");
            post.Add(() =>
            {
                Trs80Disk.CheckSize(Path.ChangeExtension(program, ".map"));
                var code = File.ReadAllBytes(program);
                var boot = File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(program)!, "trs80m4_boot.boot"));
                // Sheets the emulator saved on the previous build's disk stay on the new one.
                File.WriteAllBytes(image, Trs80Disk.Create(boot, code, File.Exists(image) ? File.ReadAllBytes(image) : null));
                File.WriteAllBytes(Path.ChangeExtension(program, ".cmd"), Trs80Disk.CommandFile(code));
            });
            return image;
        }

        if (machine.PlatformId == CpcId)
        {
            // Z88DK writes the disk image itself and does not notice a program that does not fit.
            post.Add(() => CheckCpcSize(Path.ChangeExtension(program, ".map")));
            return Path.ChangeExtension(program, ".dsk");
        }

        if (machine.PlatformId != BbcId)
        {
            return null;
        }

        var disk = Path.ChangeExtension(program, ".ssd");
        post.Add(() => File.WriteAllBytes(disk,
            DfsDisk.CreateBootDisk(Path.GetFileNameWithoutExtension(program), File.ReadAllBytes(program), BbcRuntime.LoadAddress)));
        return disk;
    }
}
