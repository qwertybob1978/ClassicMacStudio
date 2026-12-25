using System.Reflection;

namespace ClassicMacIde.Core.Platforms.Source.Apps;

/// <summary>
/// The "Spreadsheet" desktop-application template: one portable formula engine (sheet.c / sheet.h) plus a user
/// interface written for each platform. The engine scales with the machine (grid size, number type), so each
/// platform shows its own strengths: a System 7 window on the Mac, a 640x480 VGA GUI on DOS, an Intuition screen on
/// the Amiga and character-cell interfaces on the 8-bit machines.
/// </summary>
public static class SpreadsheetApp
{
    public const string TemplateId = "spreadsheet";

    public const string DisplayName = "Spreadsheet";

    /// <summary>True for the template id handled by this class.</summary>
    public static bool IsSpreadsheet(string templateId) => templateId == TemplateId;

    /// <summary>The template as the wizard shows it for the given platform.</summary>
    public static RetroProjectTemplate Template(string platformId) => new(
        TemplateId, DisplayName, Description(platformId), RetroSoftwareType.Desktop);

    public static string Description(string platformId) => PlatformFamily.Base(platformId) switch
    {
        "mac" => "A working spreadsheet in a System 7 window: menu bar, toolbar, formula bar, scroll bars and a QuickDraw bar chart. 26 x 100 cells, double precision.",
        "dos-x86" => "A working spreadsheet for 640x480 VGA: toolbar, formula bar, mouse selection and a bar chart. 26 x 100 cells, double precision.",
        "amiga" => "A working spreadsheet on a 16-colour Intuition screen: toolbar, formula bar and a coloured bar chart. 26 x 100 cells, double precision.",
        "c64" => "A working spreadsheet for the 40-column screen (Commodore 64) or the 80-column screen (Commodore 128): VisiCalc-style commands and a text bar chart.",
        "apple2" => "A working spreadsheet for the Apple II 80-column screen with MouseText toolbar, formula bar and a text bar chart.",
        "msx" => "A working spreadsheet on the 40-column MSX screen with VisiCalc-style slash commands, saving to the MSX-DOS disk.",
        "atari8" => "A working spreadsheet for the Atari 40-column screen: VisiCalc-style commands and a text bar chart. Fixed-point numbers, 12 x 40 cells (800XL, 130XE) or 10 x 30 (Atari 800).",
        "zx-spectrum" => "A working spreadsheet for the Spectrum's 32-column screen with VisiCalc-style commands, a text bar chart and sheets saved to tape. Fixed-point numbers, 10 x 30 cells.",
        "atari-st" => "A working spreadsheet for TOS: the 80-column screen of the monochrome or medium-resolution monitor, VisiCalc-style slash commands and a text bar chart.",
        RetroMachines.OsborneId => "A working spreadsheet on the 52-column Osborne 1 screen with VisiCalc-style slash commands, saving to the CP/M disk.",
        "cpm-z80" => "A working spreadsheet for a CP/M terminal (ANSI/VT100 or the C128 CP/M ADM-31 terminal) with VisiCalc-style slash commands.",
        "trs80" => "A working spreadsheet on the 80 x 24 screen of the Model 4 with VisiCalc-style slash commands, a text bar chart and sheets saved on the boot disk.",
        "archimedes" => "A working spreadsheet as a RISC OS desktop task: an 80-column window, VisiCalc-style commands, 26 x 100 cells with two decimals.",
        _ => "A working spreadsheet with formulas.",
    };

    public static bool AppliesTo(string platformId) =>
        PlatformFamily.Base(platformId) is "mac" or "dos-x86" or "amiga" or "c64" or "apple2" or "cpm-z80" or "atari8" or "zx-spectrum" or "atari-st" or "msx" or "archimedes";

    /// <summary>The editable source files of the template for a platform, by project-relative name inside the source folder.</summary>
    public static Dictionary<string, string> SourceFiles(string platformId, MacTargetProfile? profile = null)
    {
        (string Resource, string Name)[] files = PlatformFamily.Base(platformId) switch
        {
            "mac" => [("sheet.c", "sheet.c"), ("sheet.h", "sheet.h"), ("ss_mac.c", "ss_mac.c")],
            "dos-x86" => [("sheet.c", "sheet.c"), ("sheet.h", "sheet.h"), ("ss_dos.c", "ss_dos.c")],
            "amiga" when AmigaWorkbench.IsWorkbench(profile?.Id) => [("sheet.c", "sheet.c"), ("sheet.h", "sheet.h")],
            "amiga" => [("sheet.c", "sheet.c"), ("sheet.h", "sheet.h"), ("ss_amiga.c", "main.c")],
            "c64" or "apple2" or "atari8" => TextFiles("ss_term_cc65.c"),
            "zx-spectrum" => [.. TextFiles("ss_term_zx.c"), ("zx_tape.c", "zx_tape.c"), ("zx_tape.h", "zx_tape.h"), ("ss_zx_file.c", "ss_zx_file.c")],
            "cpm-z80" => TextFiles("ss_term_cpm.c"),
            "atari-st" => TextFiles("ss_term_st.c"),
            "archimedes" => TextFiles("ss_term_riscos.c"),
            "msx" => TextFiles("ss_term_msx.c"),
            RetroMachines.Trs80Id => [.. TextFiles("ss_term_trs80.c"), ("ss_trs80_file.c", "ss_trs80_file.c")],
            _ when RetroMachines.Find(platformId) is { SpreadsheetTerminal: { } terminal } => TextFiles(terminal),
            _ => throw new ArgumentException($"There is no spreadsheet for '{platformId}'.", nameof(platformId)),
        };
        var result = new Dictionary<string, string>();
        foreach (var (resource, name) in files)
        {
            result[name] = resource == "ss_term_riscos.c" ? AcornComputers.Read(resource) : Read(resource);
        }

        if (platformId == "amiga")
        {
            result["ss_config.h"] = AmigaConfig(profile);
            if (AmigaWorkbench.IsWorkbench(profile?.Id))
            {
                result["main.c"] = AmigaWorkbench.Read("ss_amigawb.c");
                foreach (var (name, content) in AmigaWorkbench.Library(profile?.Id))
                {
                    result[name] = content;
                }
            }
        }
        else
        {
            result["ss_config.h"] = TextConfig();
        }

        if (platformId == RetroMachines.SorcererId)
        {
            result["ss_sorcerer_file.c"] = Read("ss_sorcerer_file.c");
            result["sorcerer_screen.h"] = PortableGameTemplate.Resources("sorcerer_screen.h")["sorcerer_screen.h"];
        }

        if (platformId is not ("zx-spectrum" or RetroMachines.SorcererId)) // the self-test reopens a file, which a tape cannot do by itself
        {
            result["ss_selftest.h"] = Read("ss_selftest.h");
        }

        if (AcornComputers.Includes(platformId))
        {
            foreach (var (name, content) in AcornComputers.RuntimeFiles(console: true))
            {
                result[name] = content;
            }
        }

        if (platformId == Msx.Id)
        {
            foreach (var (name, content) in Msx.TerminalHeaders())
            {
                result[name] = content;
            }
        }

        return result;
    }

    /// <summary>
    /// True when the Amiga profile is a high-resolution one (640 pixels wide, at least 480 high: the interlaced and
    /// productivity modes of the OCS, ECS and AGA machines). Those get the larger spreadsheet and word processor;
    /// the 320 x 256 and 640 x 256 profiles (A500, A600, A2000, Kickstart 1.3) keep the compact one.
    /// </summary>
    public static bool IsAmigaHighResolution(MacTargetProfile? profile) =>
        profile is { ScreenWidth: >= 640, ScreenHeight: >= 480 };

    /// <summary>The settings header of the character-cell spreadsheet (ss_config.h): only the self-test switch.</summary>
    public static string TextConfig() =>
        "/* Settings of the spreadsheet, written by the New Project wizard. */\r\n#ifndef SS_CONFIG_H\r\n#define SS_CONFIG_H\r\n" +
        "/* Uncomment to save, reload and compare the example sheet at start-up and show SELFTEST PASS or FAIL. */\r\n" +
        "/* #define SS_SELFTEST */\r\n#endif\r\n";

    /// <summary>The per-profile settings header of the Amiga spreadsheet (ss_config.h).</summary>
    public static string AmigaConfig(MacTargetProfile? profile)
    {
        var text = "/* Per-profile settings of the Amiga spreadsheet, written by the New Project wizard. */\r\n" +
                   "#ifndef SS_CONFIG_H\r\n#define SS_CONFIG_H\r\n";
        if (IsAmigaHighResolution(profile))
        {
            text += "/* 640 x " + profile!.ScreenHeight + " interlaced: taller cells and toolbar, about twice the rows. Remove for the compact 640 x 256 screen. */\r\n" +
                    "#define SS_HIRES_LACE\r\n#define SS_SCREEN_H " + profile.ScreenHeight + "\r\n";
        }

        text += "/* Uncomment to save, reload and compare the example sheet at start-up and show PASS or FAIL. */\r\n" +
                "/* #define SS_SELFTEST */\r\n#endif\r\n";
        return text;
    }

    private static (string, string)[] TextFiles(string terminal) =>
    [
        ("sheet.c", "sheet.c"), ("sheet.h", "sheet.h"), ("ss_text.c", "ss_text.c"),
        ("ss_term.h", "ss_term.h"), (terminal, terminal), ("ss_main_text.c", "main.c"),
    ];

    /// <summary>The Retro68 build for a spreadsheet, including additional project sources.</summary>
    public static string MacCMake(string appName) => $$"""
        cmake_minimum_required(VERSION 3.13)
        project({{appName}} C)
        file(GLOB APP_SOURCES CONFIGURE_DEPENDS "${CMAKE_CURRENT_SOURCE_DIR}/*.c")
        {{MacProjectSourceWriter.SkipLegacyFormSources}}
        add_application({{appName}} ${APP_SOURCES})
        set_target_properties({{appName}} PROPERTIES
            COMPILE_OPTIONS -ffunction-sections
            LINK_FLAGS "-Wl,-gc-sections -Wl,--mac-single"
        )
        """;

    private static string Read(string name)
    {
        var assembly = typeof(SpreadsheetApp).Assembly;
        using var stream = assembly.GetManifestResourceStream("ClassicMacIde.Apps." + name)
            ?? throw new InvalidOperationException($"The embedded spreadsheet source '{name}' is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
