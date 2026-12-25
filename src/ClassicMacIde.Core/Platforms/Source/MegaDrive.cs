using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The Sega Mega Drive (Genesis): games in C, built with the m68k GCC of SGDK and ClassicStudio's own start-up code and
/// runtime into a <c>.bin</c> cartridge ROM and run in BlastEm. The console has no keyboard and a cartridge without save
/// memory is assumed, so only games that play with a three-button controller are offered and there are no applications.
/// </summary>
public static class MegaDrive
{
    public const string Id = "megadrive";
    public const string Ntsc = "megadrive-ntsc";
    public const string Pal = "megadrive-pal";
    public const string TextTemplateId = "text-screen";
    public const string Backend = "retro_gfx_md.c";

    private const string ResourcePrefix = "ClassicMacIde.MegaDrive.";

    public static bool IsPal(string? profileId) => profileId == Pal;

    /// <summary>The portable games the console carries: patterns, hardware sprites and a controller are enough.</summary>
    public static IReadOnlyList<string> Games { get; } =
    [
        "cellar-chase", PortableGameTemplate.ArcadeBaseId, PortableGameTemplate.LedgeBaseId, PortableGameTemplate.CanyonBaseId,
        PortableGameTemplate.CryptBaseId, PortableGameTemplate.CometBaseId, PortableGameTemplate.DepotId,
        PortableGameTemplate.FlipId, PortableGameTemplate.TwentyOneId, PortableGameTemplate.ReelsId,
        PortableGameTemplate.BellrootId, PortableGameTemplate.FloodplainId, PortableGameTemplate.KilnId, PortableGameTemplate.GlassId,
        PortableGameTemplate.RaceBaseId, PortableGameTemplate.PinballBaseId, PortableGameTemplate.CryptDelveId,
    ];

    /// <summary>True for the templates a Mega Drive project can be made from.</summary>
    public static bool Offers(string templateId) => templateId == TextTemplateId || templateId == MegaDriveSgdk.TemplateId ||
        (PortableGameTemplate.IsGraphics(templateId) && Games.Contains(PortableGameTemplate.BaseId(templateId)));

    public static SourceRetroPlatform Create()
    {
        var ntsc = Hardware(Ntsc, "Mega Drive / Genesis (NTSC)", "Motorola 68000 7.67 MHz", 224);
        var pal = Hardware(Pal, "Mega Drive (PAL)", "Motorola 68000 7.60 MHz", 240);
        var meta = new DescribedRetroPlatform(
            Id, "Sega Mega Drive / Genesis",
            "Games for the Sega Mega Drive and Genesis, built with the m68k GCC of SGDK into a cartridge ROM and run in BlastEm.",
            [new RetroPlatformVersion("megadrive-cartridge", "Cartridge (no operating system)", [ntsc, pal])],
            [
                new RetroProjectTemplate(TextTemplateId, "Text screen program", "A program in C that writes text on a plane of the video chip.", RetroSoftwareType.Desktop),
                new RetroProjectTemplate(MegaDriveSgdk.TemplateId, "SGDK program", "A program in C against SGDK's library: a sprite from a rescomp resource, a tune and an effect. Needs Java for rescomp.", RetroSoftwareType.Game),
            ],
            []);
        var profiles = new[] { ntsc, pal }.Select(hardware => new MacTargetProfile(
            hardware.Id, hardware.DisplayName, MacArchitecture.M68k, 320, IsPal(hardware.Id) ? 240 : 224, DisplayColorMode.Color, 4,
            TargetVerificationState.Candidate, graphicsBackendId: Id, isFullScreen: true) { PlatformId = Id }).ToArray();
        return new SourceRetroPlatform(meta, profiles, Main);
    }

    private static RetroHardwareSpec Hardware(string id, string name, string cpu, int height) =>
        new(id, name, cpu, 64, $"VDP 320 x {height}: 8 x 8 patterns, 80 sprites, 4 palettes of 16 from 512 colours",
            new GraphicsProfile(320, height, 4, PaletteModel.Clut, HardwareSprites: true, TileWidth: 8, TileHeight: 8),
            CanBuildAndRun: true,
            Notes: "64 KB work RAM and 64 KB video RAM. Builds with the m68k GCC of SGDK and runs in BlastEm.");

    public static string Main(string templateId, string projectName)
    {
        var title = new string(projectName.ToUpperInvariant().Where(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '-').ToArray());
        if (title.Length > 28)
        {
            title = title[..28];
        }

        return $$"""
            /* {{title}} - a text program for the Sega Mega Drive. The screen is a 32 x 24 text screen. */
            #include "retro_gfx.h"

            int main(void)
            {
                retro_gfx_open("{{title}}");
                retro_gfx_text(2, 2, RETRO_YELLOW, "HELLO FROM");
                retro_gfx_text(2, 4, RETRO_WHITE, "{{title}}");
                retro_gfx_text(2, 7, RETRO_WHITE, "PRESS A");
                while (retro_gfx_poll_key() != ' ') retro_gfx_present();
                retro_gfx_text(2, 9, RETRO_WHITE, "THANK YOU");
                for (;;) retro_gfx_present();
            }
            """;
    }

    /// <summary>An embedded Mega Drive build file (start-up code, linker script or a piece of the C library).</summary>
    internal static string Resource(string name)
    {
        using var stream = typeof(MegaDrive).Assembly.GetManifestResourceStream(ResourcePrefix + name)
            ?? throw new InvalidOperationException($"Missing Mega Drive resource '{name}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }

    /// <summary>The start-up code, linker script and C library the build writes to <c>build/</c>.</summary>
    private static readonly string[] BuildFiles =
        ["md_crt0.s", "md.ld", "md_libc.c", "limits.h", "stddef.h", "stdint.h", "stdarg.h", "stdio.h", "stdlib.h", "string.h"];

    /// <summary>
    /// The build of a Mega Drive profile: the build files, one gcc run to an ELF, objcopy to the ROM image, then the header
    /// fields and checksum. Returns the .bin path.
    /// </summary>
    internal static string PlanBuild(
        string profileId, string name, IReadOnlyList<string> sources, string projectDirectory, string repositoryRoot,
        Func<string, string?>? environment, List<BuildFile> files, List<ToolCommand> steps, List<string> missing, List<Action> post)
    {
        var buildDirectory = Path.Combine(projectDirectory, "build");
        var program = Path.Combine(buildDirectory, name.ToLowerInvariant() + ".bin");
        if (MegaDriveSgdk.UsesSgdk(sources))
        {
            MegaDriveSgdk.PlanBuild(sources, program, IsPal(profileId), name, projectDirectory, repositoryRoot, environment, steps, missing, post);
            return program;
        }

        if (SgdkToolchain.Locate(repositoryRoot, environment) is not { } sgdk)
        {
            missing.Add("SGDK (extract it to .local-tools/sgdk or set SGDK_HOME)");
            return program;
        }

        var runtime = buildDirectory;
        files.AddRange(BuildFiles.Select(file => new BuildFile(Path.Combine(runtime, file), Resource(file))));
        var elf = Path.ChangeExtension(program, ".elf");
        var graphics = sources.Any(path => Path.GetFileName(path) == Backend && !File.ReadAllText(path).Contains("RETRO_TEXT_ONLY", StringComparison.Ordinal));
        steps.Add(sgdk.CreateCompile(sources, runtime, elf, projectDirectory, IsPal(profileId), graphics));
        steps.Add(sgdk.CreateImage(elf, program, projectDirectory));
        post.Add(() => MegaDriveRom.Finish(program, name, IsPal(profileId)));
        return program;
    }

    /// <summary>The colour data set and the header made from it, for a new project.</summary>
    internal static void AddPalette(Dictionary<string, string> files)
    {
        var data = MegaDrivePalette.DefaultData();
        files[MegaDrivePalette.PaletteFile] = data.ToJson();
        files[MegaDrivePalette.HeaderFile] = MegaDrivePalette.Header(data);
    }
}

/// <summary>
/// The colours of a Mega Drive game, kept in <c>md.cmdata</c> (Data editor): the red, green and blue level (0..7) of each
/// of the 16 logical colours of the game art. The build turns the data set into <c>md_palette.h</c>.
/// </summary>
public static class MegaDrivePalette
{
    public const string PaletteFile = "md.cmdata";
    public const string HeaderFile = "md_palette.h";

    private static readonly (string Name, int Red, int Green, int Blue)[] Defaults =
    [
        ("black", 0, 0, 0), ("white", 7, 7, 7), ("red", 6, 1, 1), ("cyan", 2, 6, 6), ("purple", 5, 2, 5), ("green", 1, 5, 1),
        ("blue", 1, 2, 6), ("yellow", 7, 6, 1), ("orange", 7, 4, 0), ("brown", 4, 2, 0), ("pink", 7, 4, 5), ("dark grey", 2, 2, 2),
        ("grey", 3, 3, 3), ("light green", 4, 7, 3), ("light blue", 3, 5, 7), ("light grey", 5, 5, 5),
    ];

    /// <summary>How the console shows the default colours.</summary>
    public static IReadOnlyList<ClassicMacRgbColor> DefaultColors { get; } =
        [.. Defaults.Select(c => new ClassicMacRgbColor(Level(c.Red), Level(c.Green), Level(c.Blue)))];

    private static byte Level(int value) => (byte)(value * 255 / 7);

    public static DataSet DefaultData()
    {
        static DataColumn Column(string name) => new() { Name = name, Type = DataColumnType.UInt8, Min = 0, Max = 7 };
        static string Text(int value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return new DataSet
        {
            Tables =
            [
                new DataTable
                {
                    Name = "colours",
                    Columns = [new DataColumn { Name = "name", Type = DataColumnType.String, StringLength = 16 }, Column("red"), Column("green"), Column("blue")],
                    Rows = [.. Defaults.Select(c => new List<string> { c.Name, Text(c.Red), Text(c.Green), Text(c.Blue) })],
                },
            ],
        };
    }

    /// <summary>How the console shows the colours of a data set.</summary>
    public static IReadOnlyList<ClassicMacRgbColor> Colors(DataSet data) =>
        [.. Levels(data).Select(c => new ClassicMacRgbColor(Level(c.Red), Level(c.Green), Level(c.Blue)))];

    /// <summary>The red, green and blue level of each colour; throws <see cref="InvalidDataException"/> for an unusable data set.</summary>
    private static (int Red, int Green, int Blue)[] Levels(DataSet data)
    {
        var colours = data.FindTable("colours");
        if (colours is null || colours.Rows.Count != 16)
        {
            throw new InvalidDataException($"{PaletteFile}: keep the 16 rows of 'colours'.");
        }

        int Cell(int row, string column)
        {
            var index = colours.ColumnIndex(column);
            return index >= 0 && DataSet.TryParseInteger(colours.Rows[row][index], out var value) && value is >= 0 and <= 7
                ? (int)value
                : throw new InvalidDataException($"{PaletteFile}: colours row {row + 1} needs {column} from 0 to 7.");
        }

        return [.. Enumerable.Range(0, 16).Select(i => (Cell(i, "red"), Cell(i, "green"), Cell(i, "blue")))];
    }

    /// <summary>The header of the colour RAM words; throws <see cref="InvalidDataException"/> for an unusable data set.</summary>
    public static string Header(DataSet data)
    {
        var words = Levels(data).Select(c => $"0x{(c.Blue << 9) | (c.Green << 5) | (c.Red << 1):X3}");
        return LicenseHeader.Apply(HeaderFile, $$"""
            /* Made from {{PaletteFile}} by the build: edit the colours in the Data editor, not here. */
            #ifndef CMS_MD_PALETTE_H
            #define CMS_MD_PALETTE_H

            static const unsigned short md_palette[16] = { {{string.Join(", ", words)}} };

            #endif

            """.ReplaceLineEndings("\n"));
    }
}
