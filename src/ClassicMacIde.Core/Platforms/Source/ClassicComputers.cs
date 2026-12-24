using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The Atari 8-bit, ZX Spectrum and VIC-20 platforms (first stage): target profiles, a text screen program template and
/// the build of that program into a loadable file (.xex, .tap, .prg). They have no asset editors, sound model or game
/// backends yet, so <see cref="EditorLayouts"/> offers no editors for them.
/// </summary>
public static class ClassicComputers
{
    public const string Atari8Id = "atari8";
    public const string SpectrumId = "zx-spectrum";
    public const string Vic20Id = "vic20";

    public const string Atari800XL = "atari-800xl";
    public const string Atari800 = "atari-800";
    public const string Spectrum48 = "zx-48k";
    public const string Spectrum128 = "zx-128k";
    public const string Vic20Unexpanded = "vic20-unexpanded";
    public const string Vic20Ram3K = "vic20-3k";
    public const string Vic20Ram8K = "vic20-8k";
    public const string Vic20Ram32K = "vic20-32k";

    public const string TextTemplateId = "text-screen";

    /// <summary>
    /// True for the profiles the text-mode form designer (petwin) is offered on: every Atari and Spectrum profile, and
    /// the VIC-20 only with the 32 KB cartridge (the window library alone is about 15 KB).
    /// </summary>
    public static bool SupportsForms(string profileId) =>
        profileId is Atari800XL or Atari800 or Spectrum48 or Spectrum128 or Vic20Ram32K;

    /// <summary>True for the platforms of this module.</summary>
    public static bool Includes(string? platformId) => platformId is Atari8Id or SpectrumId or Vic20Id;

    private static readonly RetroProjectTemplate TextScreen =
        new(TextTemplateId, "Text screen program", "A character-mode program in C.", RetroSoftwareType.Desktop);

    /// <summary>
    /// The games listed for these platforms; <see cref="Offers"/> narrows the list to the machines each one works on. The
    /// wizard adds Crypt Delve, Pong Duel, the workshop text games and the graphical variants itself.
    /// </summary>
    private static readonly RetroProjectTemplate[] Games =
    [
        new(PortableGameTemplate.PuzzleId, "Switchboard puzzle", "A turn-based grid puzzle.", RetroSoftwareType.Game),
        PortableGameTemplate.Harbor,
        PortableGameTemplate.Watershed,
        PortableGameTemplate.Touchline,
        PortableGameTemplate.Depot,
        .. PortableGameTemplate.TableGames,
    ];

    private static readonly RetroProjectTemplate TextForm = new(
        Petwin.PetwinFormSupport.FormTemplateId, "Text-mode form (petwin)",
        "A windowed form built in the designer: windows, buttons, check boxes, lists, a menu bar and more, drawn in text cells.",
        RetroSoftwareType.Desktop);

    public static SourceRetroPlatform CreateAtari8() => Create(
        Atari8Id, "Atari 8-bit",
        "Games, text programs, a spreadsheet and a word processor for the Atari 400/800, XL and XE computers, built with cc65 into an XEX file.",
        new RetroPlatformVersion("atari-os", "Atari OS", [
            Hardware(Atari800XL, "Atari 800XL / 130XE (64 KB)", "MOS 6502C 1.77 MHz (PAL)", 64, "40 x 24 text (ANTIC/GTIA)", 320, 192, 2,
                "Builds with cc65 (atarixl) and runs in Altirra with its built-in replacement OS."),
            Hardware(Atari800, "Atari 800 (48 KB)", "MOS 6502 1.79 MHz (NTSC)", 48, "40 x 24 text (ANTIC/GTIA)", 320, 192, 2,
                "Builds with cc65 (atari) and runs in Altirra with its built-in replacement OS."),
        ]),
        MacArchitecture.Mos6502, Atari8Main);

    public static SourceRetroPlatform CreateSpectrum() => Create(
        SpectrumId, "ZX Spectrum",
        "Games, text programs, a spreadsheet and a word processor for the Sinclair ZX Spectrum, built with Z88DK into a TAP tape file.",
        new RetroPlatformVersion("sinclair-basic", "Sinclair BASIC ROM", [
            Hardware(Spectrum48, "ZX Spectrum 48K", "Zilog Z80A 3.5 MHz", 48, "32 x 24 text, 256 x 192, 15 colours", 256, 192, 4,
                "Builds with Z88DK; runs in Fuse when you have installed it."),
            Hardware(Spectrum128, "ZX Spectrum 128K", "Zilog Z80A 3.55 MHz", 128, "32 x 24 text, 256 x 192, 15 colours", 256, 192, 4,
                "The same program as the 48K build (the extra memory is not used); runs in Fuse when you have installed it."),
        ]),
        MacArchitecture.Z80, SpectrumMain);

    public static SourceRetroPlatform CreateVic20() => Create(
        Vic20Id, "Commodore VIC-20",
        "Two puzzle games and text programs for the Commodore VIC-20 in each memory configuration, and a word processor with the 32 KB cartridge, built with cc65 into a PRG file.",
        new RetroPlatformVersion("basic-v2", "BASIC V2", [
            Vic(Vic20Unexpanded, "VIC-20, unexpanded (5 KB)", 5, "Loads at $1001; about 3.3 KB for code, data and stack."),
            Vic(Vic20Ram3K, "VIC-20 + 3 KB RAM", 8, "Loads at $0401."),
            Vic(Vic20Ram8K, "VIC-20 + 8 KB RAM", 13, "Loads at $1201; also runs with 16 KB or more."),
            Vic(Vic20Ram32K, "VIC-20 + 32 KB RAM cartridge", 37, "Loads at $1201; program memory up to $7FFF."),
        ]),
        MacArchitecture.Mos6502, Vic20Main);

    private static RetroHardwareSpec Vic(string id, string name, int ram, string notes) =>
        Hardware(id, name, "MOS 6502 1.11 MHz (PAL)", ram, "22 x 23 text (VIC)", 176, 184, 4, "Builds with cc65 and runs in VICE (xvic). " + notes);

    private static RetroHardwareSpec Hardware(
        string id, string name, string cpu, int ram, string video, int width, int height, int depth, string notes) =>
        new(id, name, cpu, ram, video, new GraphicsProfile(width, height, depth, PaletteModel.Fixed), CanBuildAndRun: true, Notes: notes);

    private static SourceRetroPlatform Create(
        string id, string name, string description, RetroPlatformVersion version, MacArchitecture architecture,
        Func<string, string, string> mainSource)
    {
        var meta = new DescribedRetroPlatform(id, name, description, [version], [TextScreen, TextForm, .. Games], []);
        var profiles = version.Hardware.Select(hardware => new MacTargetProfile(
            hardware.Id, hardware.DisplayName, architecture, hardware.Graphics.Width, hardware.Graphics.Height,
            DisplayColorMode.Color, hardware.Graphics.ColorDepthBits, TargetVerificationState.Candidate,
            graphicsBackendId: "text", isFullScreen: true) { PlatformId = id }).ToArray();
        var columns = Petwin.PetwinCodeGenerator.ColumnsOf(profiles[0]);
        var rows = Petwin.PetwinCodeGenerator.RowsOf(profiles[0]);
        return new SourceRetroPlatform(meta, profiles, mainSource, new ClassicComputerForms(columns, rows));
    }

    /// <summary>True when the game template builds and works on the machine (measured; see docs/platforms).</summary>
    public static bool Offers(string platformId, string templateId, string? profileId) => ClassicGameFit.Offers(platformId, templateId, profileId);

    /// <summary>A C string literal of the project name in capitals that fits one screen line.</summary>
    private static string Title(string projectName, int columns)
    {
        var text = new string(projectName.ToUpperInvariant().Where(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '-').ToArray());
        return text.Length > columns ? text[..columns] : text;
    }

    public static string Atari8Main(string templateId, string projectName) =>
        templateId == Petwin.PetwinFormSupport.FormTemplateId ? FormMain(projectName) : Cc65Main(projectName, "Atari 8-bit", 36);

    /// <summary>No printf and no stdio: the unexpanded VIC-20 has about 3.3 KB.</summary>
    public static string Vic20Main(string templateId, string projectName) =>
        templateId == Petwin.PetwinFormSupport.FormTemplateId ? FormMain(projectName) : Cc65Main(projectName, "Commodore VIC-20", 20);

    private static string FormMain(string projectName) =>
        $$"""
        /* {{Title(projectName, 60)}} - a petwin text-mode form. The form is drawn by the designer (petwin_form.c);
           put your code in user_events.c. */
        #include "petwin_form.h"

        int main(void)
        {
            petwin_form_run();
            return 0;
        }
        """;

    private static string Cc65Main(string projectName, string machine, int columns) =>
        $$"""
        /* {{Title(projectName, 60)}} - a text screen program for the {{machine}} (cc65). */
        #include <conio.h>

        int main(void)
        {
            clrscr();
            cputsxy(1, 2, "HELLO FROM");
            cputsxy(1, 3, "{{Title(projectName, columns)}}");
            cputsxy(1, 5, "PRESS A KEY");
            cgetc();
            return 0;
        }
        """;

    public static string SpectrumMain(string templateId, string projectName) =>
        templateId == Petwin.PetwinFormSupport.FormTemplateId ? FormMain(projectName) : $$"""
        /* {{Title(projectName, 60)}} - a text screen program for the ZX Spectrum (Z88DK). */
        #include <stdio.h>
        #include <stdlib.h>

        int main(void)
        {
            putchar(12); /* clear the screen */
            puts("HELLO FROM");
            puts("{{Title(projectName, 30)}}");
            puts("");
            puts("PRESS A KEY");
            fgetc_cons();
            puts("GOODBYE");
            return 0;
        }
        """;

    /// <summary>The cc65 target of an Atari profile.</summary>
    public static string AtariTarget(string profileId) => profileId == Atari800 ? "atari" : "atarixl";

    /// <summary>The name of xvic's <c>-memory</c> setting for a VIC-20 profile.</summary>
    public static string ViceMemory(string profileId) => profileId switch
    {
        Vic20Ram3K => "3k",
        Vic20Ram8K => "8k",
        Vic20Ram32K => "all",
        _ => "none",
    };

    /// <summary>
    /// The linker configuration of the two memory sizes cc65 ships none for: +3 KB (program from $0401, screen at $1E00)
    /// and +8 KB (program from $1201, BASIC memory ends at $4000).
    /// </summary>
    public static string Vic20LinkerConfig(string profileId)
    {
        var (start, end) = profileId == Vic20Ram3K ? (0x0401, 0x1E00) : (0x1201, 0x4000);
        return $$"""
            SYMBOLS {
                __LOADADDR__:  type = import;
                __EXEHDR__:    type = import;
                __STACKSIZE__: type = weak, value = $0200;
            }
            MEMORY {
                ZP:       file = "", define = yes, start = $0002, size = $001A;
                LOADADDR: file = %O,               start = ${{start - 2:X4}}, size = $0002;
                HEADER:   file = %O,               start = ${{start:X4}}, size = $000C;
                MAIN:     file = %O, define = yes, start = ${{start + 12:X4}}, size = ${{end - start - 12:X4}} - __STACKSIZE__;
            }
            SEGMENTS {
                ZEROPAGE: load = ZP,       type = zp;
                LOADADDR: load = LOADADDR, type = ro;
                EXEHDR:   load = HEADER,   type = ro;
                STARTUP:  load = MAIN,     type = ro;
                LOWCODE:  load = MAIN,     type = ro,  optional = yes;
                ONCE:     load = MAIN,     type = ro,  optional = yes;
                CODE:     load = MAIN,     type = ro;
                RODATA:   load = MAIN,     type = ro;
                DATA:     load = MAIN,     type = rw;
                INIT:     load = MAIN,     type = bss;
                BSS:      load = MAIN,     type = bss, define   = yes;
            }
            FEATURES {
                CONDES: type    = constructor,
                        label   = __CONSTRUCTOR_TABLE__,
                        count   = __CONSTRUCTOR_COUNT__,
                        segment = ONCE;
                CONDES: type    = destructor,
                        label   = __DESTRUCTOR_TABLE__,
                        count   = __DESTRUCTOR_COUNT__,
                        segment = RODATA;
                CONDES: type    = interruptor,
                        label   = __INTERRUPTOR_TABLE__,
                        count   = __INTERRUPTOR_COUNT__,
                        segment = RODATA,
                        import  = __CALLIRQ__;
            }

            """.ReplaceLineEndings("\n");
    }

    /// <summary>The build of one of these platforms: the steps, the program they make, and the missing tool.</summary>
    internal static string PlanBuild(
        string platformId, string profileId, string name, IReadOnlyList<string> sources, string projectDirectory,
        string repositoryRoot, Func<string, string?>? environment,
        List<BuildFile> files, List<ToolCommand> steps, List<string> missing)
    {
        var buildDirectory = Path.Combine(projectDirectory, "build");
        var baseName = Path.Combine(buildDirectory, name.ToLowerInvariant());

        if (platformId == SpectrumId)
        {
            var tape = baseName + ".tap";
            var graphicsBuild = sources.Any(source => Path.GetFileName(source) == "retro_gfx_spectrum.c");
            if (Z88dkToolchain.Locate(repositoryRoot, environment) is { } z88dk)
            {
                // -create-app turns the binary into <name>.tap: a BASIC loader followed by the code.
                // Games: code from 24576 (not the default 32768) with the stack at the top of memory, 8 KB more for the program.
                var game = sources.Any(source => Path.GetFileName(source) is "retro_gfx_spectrum.c" or "retro_game_spectrum.c");
                var compile = z88dk.CreateBuild("zx", sources, baseName + ".bin", projectDirectory, graphicsBuild);
                string[] options = [];
                if (game)
                {
                    options = ["-zorg=24576", "-pragma-define:REGISTER_SP=65535", "-lndos"];
                    if (profileId == Spectrum128) options = [.. options, "-DRETRO_SPEC_128"];
                }

                // The spreadsheet and word processor need more than the 32 KB above $8000 too: they load at $6000 and
                // keep the stack below the user-defined graphics.
                string[] memory = sources.Any(source => Path.GetFileName(source) == "zx_tape.c")
                    ? ["-zorg=24576", "-pragma-define:REGISTER_SP=65368"]
                    : [];
                steps.Add(compile with { Arguments = [compile.Arguments[0], .. options, .. compile.Arguments.Skip(1), .. memory, "-create-app"] });
            }
            else
            {
                missing.Add("Z88DK (extract it to .local-tools/z88dk or set Z88DK_HOME)");
            }

            return tape;
        }

        var program = baseName + (platformId == Atari8Id ? ".xex" : ".prg");
        if (Cc65Toolchain.Locate(repositoryRoot, environment) is not { } cc65)
        {
            missing.Add("cc65 (extract it to .local-tools/cc65 or set CC65_HOME)");
            return program;
        }

        var target = platformId == Atari8Id ? AtariTarget(profileId) : "vic20";
        string[] config = [];
        if (profileId == Vic20Ram32K)
        {
            config = ["-C", "vic20-32k.cfg"];
        }
        else if (profileId is Vic20Ram3K or Vic20Ram8K)
        {
            var path = Path.Combine(buildDirectory, profileId + ".cfg");
            files.Add(new BuildFile(path, Vic20LinkerConfig(profileId)));
            config = ["-C", path];
        }

        var graphics = sources.Any(source => Path.GetFileName(source) == "retro_gfx_atari.c");
        if (graphics)
        {
            // The graphics screen and display list sit at $A000, below the OS text screen; a 1 KB C stack is enough.
            target = "atari";
            config = ["-Wl", "-D__RESERVED_MEMORY__=0x1C20", "-Wl", "-D__STACKSIZE__=0x400"];
        }

        var build = cc65.CreateBuild(target, sources, program, projectDirectory, graphics);
        steps.Add(build with { Arguments = [.. build.Arguments.Take(2), .. config, .. build.Arguments.Skip(2)] });
        return program;
    }
}

/// <summary>The form designer of the Atari 8-bit, ZX Spectrum and VIC-20: petwin, on their narrower screens.</summary>
public sealed class ClassicComputerForms(int columns, int rows) : Petwin.ISourceFormSupport
{
    private readonly Petwin.PetwinFormSupport _petwin = new();

    public DesignerWidgetRegistry CreateRegistry() => Petwin.PetwinWidgetCatalog.CreateRegistry(columns, rows);

    public IReadOnlyList<DesignerControl> CreateTemplateControls(string templateId, MacTargetProfile profile) =>
        _petwin.CreateTemplateControls(templateId, profile);

    /// <summary>The sample event handlers, with this machine's menu key and texts that fit its width.</summary>
    public IReadOnlyDictionary<string, string> CreateTemplateFiles(string templateId)
    {
        var key = columns switch { 32 => "BREAK", 22 => "F1", _ => "ESC" };
        var status = columns == 40 ? key + " menu, cursors, RETURN" : key + " menu";
        if (columns == 32)
        {
            status = key + " menu, cursors, ENTER";
        }

        return _petwin.CreateTemplateFiles(templateId).ToDictionary(
            file => file.Key,
            file =>
            {
                var source = file.Value.Replace("F1 menu, cursors, RETURN", status, StringComparison.Ordinal);
                return columns == 22
                    ? source.Replace(
                        "petwin text-mode form\\nbuilt in the designer", "petwin form, made\\nin the designer",
                        StringComparison.Ordinal)
                    : source;
            });
    }

    public bool AppliesTo(ClassicMacProject project, string directory) => _petwin.AppliesTo(project, directory);

    public IReadOnlyList<string> WriteSources(ClassicMacProject project, MacTargetProfile profile, string directory) =>
        _petwin.WriteSources(project, profile, directory);

    public bool OffersTemplate(string templateId, string profileId) =>
        templateId != Petwin.PetwinFormSupport.FormTemplateId || ClassicComputers.SupportsForms(profileId);
}
