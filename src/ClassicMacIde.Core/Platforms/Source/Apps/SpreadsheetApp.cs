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

    public static string Description(string platformId) => platformId switch
    {
        "mac" => "A working spreadsheet in a System 7 window: menu bar, toolbar, formula bar, scroll bars and a QuickDraw bar chart. 26 x 100 cells, double precision.",
        "dos-x86" => "A working spreadsheet for 640x480 VGA: toolbar, formula bar, mouse selection and a bar chart. 26 x 100 cells, double precision.",
        "amiga" => "A working spreadsheet on a 16-colour Intuition screen: toolbar, formula bar and a coloured bar chart. 26 x 100 cells, double precision.",
        "c64" => "A working spreadsheet for the 40-column screen (Commodore 64) or the 80-column screen (Commodore 128): VisiCalc-style commands and a text bar chart.",
        "apple2" => "A working spreadsheet for the Apple II 80-column screen with MouseText toolbar, formula bar and a text bar chart.",
        "cpm-z80" => "A working spreadsheet for a CP/M terminal (ANSI/VT100 or the C128 CP/M ADM-31 terminal) with VisiCalc-style slash commands.",
        _ => "A working spreadsheet with formulas.",
    };

    public static bool AppliesTo(string platformId) =>
        platformId is "mac" or "dos-x86" or "amiga" or "c64" or "apple2" or "cpm-z80";

    /// <summary>The editable source files of the template for a platform, by project-relative name inside the source folder.</summary>
    public static Dictionary<string, string> SourceFiles(string platformId)
    {
        (string Resource, string Name)[] files = platformId switch
        {
            "mac" => [("sheet.c", "sheet.c"), ("sheet.h", "sheet.h"), ("ss_mac.c", "ss_mac.c")],
            "dos-x86" => [("sheet.c", "sheet.c"), ("sheet.h", "sheet.h"), ("ss_dos.c", "ss_dos.c")],
            "amiga" => [("sheet.c", "sheet.c"), ("sheet.h", "sheet.h"), ("ss_amiga.c", "main.c")],
            "c64" or "apple2" => TextFiles("ss_term_cc65.c"),
            "cpm-z80" => TextFiles("ss_term_cpm.c"),
            _ => throw new ArgumentException($"There is no spreadsheet for '{platformId}'.", nameof(platformId)),
        };
        var result = new Dictionary<string, string>();
        foreach (var (resource, name) in files)
        {
            result[name] = Read(resource);
        }

        return result;
    }

    private static (string, string)[] TextFiles(string terminal) =>
    [
        ("sheet.c", "sheet.c"), ("sheet.h", "sheet.h"), ("ss_text.c", "ss_text.c"),
        ("ss_term.h", "ss_term.h"), (terminal, terminal), ("ss_main_text.c", "main.c"),
    ];

    /// <summary>True when the source folder holds a spreadsheet application (any platform).</summary>
    public static bool IsSpreadsheetFolder(string sourceDirectory) =>
        Directory.Exists(sourceDirectory) &&
        (File.Exists(Path.Combine(sourceDirectory, "ss_mac.c")) || File.Exists(Path.Combine(sourceDirectory, "ss_dos.c")));

    /// <summary>The Retro68 CMake file of a Mac spreadsheet: every .c file in the folder.</summary>
    public static string MacCMake(string appName) => $$"""
        cmake_minimum_required(VERSION 3.13)
        project({{appName}} C)
        file(GLOB APP_SOURCES CONFIGURE_DEPENDS "${CMAKE_CURRENT_SOURCE_DIR}/*.c")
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
