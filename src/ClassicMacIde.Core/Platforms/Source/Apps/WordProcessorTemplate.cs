using ClassicMacIde.Core.Platforms.Dos;
using ClassicMacIde.Core.Platforms.Source.Petwin;

namespace ClassicMacIde.Core.Platforms.Source.Apps;

/// <summary>
/// The word processor example application, one per platform. Every platform shares the portable editing core
/// (<c>wp_core.c</c>, <c>wp_core.h</c>) and has its own user interface written for what the machine does best:
/// a System 7 window with TextEdit styles (Mac), an LVGL form with a toolbar (MS-DOS Hercules and CGA, plus a text
/// mode variant), an LVGL form with coloured styled spans (Amiga), a petwin PETSCII form (C64 and C128), an
/// 80-column MouseText screen (Apple II), a WordStar-style terminal program (CP/M) and one small-screen interface for
/// the Atari 8-bit, ZX Spectrum and VIC-20 (<c>wp_small.c</c> over the <c>ss_term</c> layer).
/// </summary>
public static class WordProcessorTemplate
{
    public const string TemplateId = "word-processor";

    /// <summary>The MS-DOS text mode variant: runs on every PC display, MDA included.</summary>
    public const string TextTemplateId = "word-processor-text";

    /// <summary>A short styled document that every project starts with, for trying Open and the styles.</summary>
    public const string SampleDocument = "Welcome\n\u0001ABold\u0001@, \u0001Bitalic\u0001@ and \u0001Dunderlined\u0001@ text.\n" +
        "Edit this document, search with Find, then Save it under a new name.\n";

    public static bool Handles(string templateId) => templateId is TemplateId or TextTemplateId;

    /// <summary>The platforms that have the example.</summary>
    public static IReadOnlyList<string> PlatformIds { get; } = ["mac", "dos-x86", "amiga", "c64", "c64u", "apple2", "cpm-z80", "atari8", "zx-spectrum", "vic20", "atari-st", "msx", "archimedes", "riscpc", RetroMachines.OsborneId];

    /// <summary>The wizard entries for a platform (empty when the hardware cannot run the example).</summary>
    public static IReadOnlyList<RetroProjectTemplate> For(string platformId, RetroHardwareSpec hardware, RetroSoftwareType softwareType)
    {
        if (softwareType != RetroSoftwareType.Desktop || !Offered(platformId, hardware.Id, hardware.CanBuildAndRun))
        {
            return [];
        }

        var list = new List<RetroProjectTemplate>();
        if (platformId != "dos-x86" || hardware.CanBuildAndRun)
        {
            list.Add(new RetroProjectTemplate(TemplateId, "Word processor", Describe(platformId), RetroSoftwareType.Desktop));
        }

        if (platformId == "dos-x86")
        {
            list.Add(new RetroProjectTemplate(
                TextTemplateId, "Word processor (text mode)",
                "The same word processor in 80-column text mode with a menu bar and toolbar line: it runs on every PC display.",
                RetroSoftwareType.Desktop));
        }

        return list;
    }

    private static bool Offered(string platformId, string hardwareId, bool canBuild) => platformId switch
    {
        "mac" or "amiga" => canBuild,
        "dos-x86" => true,
        "c64u" => true,
        // Only the 32 KB cartridge leaves room for the program (about 15 KB) and a document.
        "vic20" => hardwareId == ClassicComputers.Vic20Ram32K,
        "c64" => hardwareId == "c64-pal" || hardwareId.EndsWith("-text", StringComparison.Ordinal) ||
                 C128Native.IsNative(hardwareId),
        Msx.Id => Msx.IsDisk(hardwareId),
        _ => PlatformIds.Contains(platformId),
    };

    public static string Describe(string platformId) => PlatformFamily.Base(platformId) switch
    {
        "archimedes" => "A WordStar-style word processor as a RISC OS desktop task: an 80-column window with menu bar, ruler, block commands and find and replace.",
        "mac" => "A System 7 word processor: menu bar, toolbar of icon buttons, TextEdit styles, fonts and sizes, scroll bar, " +
                 "Standard File dialogs, find and replace.",
        "dos-x86" => "An LVGL word processor with a toolbar, a page view and a status bar, built with Open Watcom. " +
                     "Hercules and CGA 640 profiles.",
        "amiga" => "An LVGL word processor with a colour toolbar, a styled page (two sizes, colours, underline) and a status bar.",
        "atari-st" => "A WordStar-style word processor for TOS on 80 columns (monochrome, or medium resolution on a colour monitor): menu bar, ruler, block commands and find and replace.",
        "c64" => "A petwin PETSCII word processor: menu bar, toolbar buttons, colour styles and a status line. " +
                 "The 80-column C128 profile shows a wider page and more statistics.",
        "atari8" => "A 40-column word processor for the Atari 8-bit: word wrap, mark, copy and paste, find and replace, styles, alignment and word count.",
        "zx-spectrum" => "A 32-column word processor for the ZX Spectrum: word wrap, mark, copy and paste, find and replace, styles, alignment and word count; documents are saved to tape.",
        "vic20" => "A 22-column word processor for a VIC-20 with the 32 KB RAM cartridge: word wrap, mark, copy and paste, find and replace and word count.",
        "apple2" => "An 80-column word processor for the enhanced IIe: MouseText menu bar and toolbar, dropdown menus and " +
                    "Open-Apple shortcuts.",
        Msx.Id => "A WordStar-style word processor on the 40-column MSX screen, saving to the MSX-DOS disk.",
        RetroMachines.OsborneId => "A WordStar-style word processor on the 52-column Osborne 1 screen, saving to the CP/M disk.",
        _ => "A WordStar-style word processor for the CP/M terminal: menu bar, toolbar line, ruler, block commands and " +
             "find and replace.",
    };

    /// <summary>Creates the project model and its source files for a platform.</summary>
    public static MacTemplateOutput Create(string platformId, string templateId, string projectName, MacTargetProfile profile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectName);
        ArgumentNullException.ThrowIfNull(profile);
        var files = new Dictionary<string, string>
        {
            ["wp_core.c"] = Read("wp_core.c"),
            ["wp_core.h"] = Read("wp_core.h"),
            ["wp_selftest.h"] = Read("wp_selftest.h"),
            ["welcome.wps"] = SampleDocument,
        };
        IReadOnlyList<DesignerControl> controls = [];
        var form = new MacFormProperties
        {
            ShowTitleBar = false, CenterOnScreen = true, Movable = false, Resizable = false,
            HasCloseBox = false, HasZoomBox = false, Width = profile.ScreenWidth, Height = profile.ScreenHeight,
        };
        var formTitle = projectName;
        switch (PlatformFamily.Base(platformId))
        {
            case "mac":
                files["wp_mac.c"] = Read("wp_mac.c");
                files["wp_mac.r"] = Read("wp_mac.r");
                files["wp_config.h"] = Config("#define WP_CAPACITY 30000");
                form = new MacFormProperties();
                formTitle = "Word Processor";
                break;
            case "dos-x86" when templateId == TextTemplateId:
                files["wp_dos_text.c"] = Read("wp_dos_text.c");
                files["wp_config.h"] = Config("#define WP_CAPACITY 20000");
                break;
            case "dos-x86":
                files["user_events.c"] = Read("wp_dos_events.c");
                files["wp_config.h"] = Config("#define WP_CAPACITY 6000");
                files["user_sources.txt"] = "# Extra sources compiled with the form (paths relative to the project).\r\nsrc\\wp_core.c\r\n";
                controls = DosControls(profile);
                break;
            case "amiga" when AmigaWorkbench.IsWorkbench(profile.Id):
                files["main.c"] = AmigaWorkbench.Read("wp_amigawb.c");
                files["wp_config.h"] = Config("#define WP_CAPACITY 30000");
                foreach (var (name, content) in AmigaWorkbench.Library(profile.Id))
                {
                    files[name] = content;
                }
                break;
            case "amiga":
                files["wp_amiga.c"] = Read("wp_amiga.c");
                var amigaHires = SpreadsheetApp.IsAmigaHighResolution(profile);
                files["wp_config.h"] = Config("#define WP_CAPACITY " + (amigaHires ? "32000" : "24000") +
                    (amigaHires ? "\r\n/* 640 x " + profile.ScreenHeight + " interlaced page; remove for the compact 320 x 256 page (and delete gui_config.h). */\r\n#define WP_HIRES" : ""));
                if (amigaHires)
                {
                    files["gui_config.h"] = "/* Screen of the LVGL runtime for this project (read by amiga_gui.c). */\r\n" +
                        "#ifndef GUI_CONFIG_H\r\n#define GUI_CONFIG_H\r\n#define GUI_WIDTH 640\r\n#define GUI_HEIGHT " + profile.ScreenHeight +
                        "\r\n#define GUI_INTERLACE\r\n#endif\r\n";
                }

                controls = AmigaControls(profile);
                break;
            case "c64" when DualScreenEditions.IsDual(profile.Id):
                // Dual screen edition: the text interface on the 80 column screen, the manual on the other.
                SmallScreen(files, "ss_term_cc65.c");
                files["wp_config.h"] = Config("#define WP_CAPACITY 6000");
                break;
            case "c64":
            {
                // The C128 program must fit cc65's single 35 KB bank (the petwin library alone is 15 KB), the C64 has 46 KB.
                files["user_events.c"] = Read("wp_c64_events.c");
                files["main.c"] = PetwinMain;
                files["wp_config.h"] = Config(C128Native.IsNative(profile.Id) ? "#define WP_CAPACITY 2600" : "#define WP_CAPACITY 6000");
                controls = C64Controls(profile);
                break;
            }

            case "apple2":
                files["main.c"] = Read("wp_apple2_main.c");
                // The ProDOS open() of cc65 needs a 1 KB page-aligned buffer from the heap; with the 8000 byte buffer nothing
                // was left below HIMEM and Save and Open failed with ENOMEM, so the document holds 6000 bytes.
                files["wp_config.h"] = Config("#define WP_CAPACITY 6000");
                break;
            case "cpm-z80":
                files["main.c"] = Read("wp_cpm_main.c");
                files["wp_config.h"] = Config("#define WP_CAPACITY 10000\r\n/* The Commodore 128 CP/M console is an ADM-31; remove this line for an ANSI/VT100 terminal. */\r\n#define WP_TERM_ADM31");
                break;
            case "archimedes":
                // The terminal program of the CP/M edition (ANSI sequences) in the console window of the desktop.
                files["main.c"] = "#include \"riscos_console.h\"\n#undef main\n#define main wp_program\n" + Read("wp_cpm_main.c") +
                    "\n#undef main\n#define main cms_main\nint main(void)\n{\n    riscos_console_open(\"Word Processor\");\n" +
                    "    wp_program();\n    riscos_console_close();\n    return 0;\n}\n";
                files["wp_config.h"] = Config("#define WP_CAPACITY 30000");
                foreach (var (name, content) in AcornComputers.RuntimeFiles(console: true))
                {
                    files[name] = content;
                }
                break;
            case Msx.Id:
                files["main.c"] = Read("wp_cpm_main.c");
                files["wp_config.h"] = Config("#define WP_CAPACITY 8000");
                foreach (var (name, content) in Msx.TerminalHeaders())
                {
                    files[name] = content;
                }
                break;
            case RetroMachines.OsborneId:
                files["main.c"] = Read("wp_cpm_main.c");
                files["wp_config.h"] = Config("#define WP_CAPACITY 10000\r\n#define WP_TERM_OSBORNE");
                break;
            case "atari8":
            case "vic20" when profile.Id == ClassicComputers.Vic20Ram32K:
                SmallScreen(files, "ss_term_cc65.c");
                // Document bytes; each also has a style byte. The limits are what is left of each machine's RAM.
                files["wp_config.h"] = Config("#define WP_CAPACITY " + profile.Id switch
                {
                    ClassicComputers.Atari800XL => "12000",
                    ClassicComputers.Atari800 => "8000",
                    _ => "4000",
                });
                break;
            case "zx-spectrum":
                SmallScreen(files, "ss_term_zx.c");
                files["zx_tape.c"] = Read("zx_tape.c");
                files["zx_tape.h"] = Read("zx_tape.h");
                files.Remove("wp_selftest.h");
                files["wp_config.h"] = Config("#define WP_CAPACITY 6000", selfTest: false);
                break;
            case "atari-st":
                files["main.c"] = Read("wp_cpm_main.c");
                files["wp_config.h"] = Config("#define WP_CAPACITY 20000\r\n#define WP_TERM_VT52");
                break;
            default:
                throw new ArgumentException($"Platform '{platformId}' has no word processor example for '{profile.Id}'.", nameof(platformId));
        }

        var project = new ClassicMacProject(projectName, profile.Id, formTitle, controls, "MainForm", null, form, null, platformId);
        return new MacTemplateOutput(project, files);
    }

    /// <summary>The target profile the tests and the live runs use for a platform.</summary>
    public static string DefaultProfileId(string platformId) => platformId switch
    {
        "c64u" => PlatformFamily.UltimateU64,
        "archimedes" => AcornComputers.A3000,
        "riscpc" => AcornComputers.RiscPc610,
        "mac" => "mac-plus-68k",
        "dos-x86" => "dos-8088-hercules",
        "amiga" => "amiga-1200",
        "atari-st" => AtariSt.StColor,
        "c64" => "c64-pal",
        "apple2" => "apple-iie",
        "atari8" => ClassicComputers.Atari800XL,
        "zx-spectrum" => ClassicComputers.Spectrum48,
        "vic20" => ClassicComputers.Vic20Ram32K,
        Msx.Id => Msx.Msx2Disk,
        RetroMachines.OsborneId => RetroMachines.OsborneSingle,
        _ => "c128-cpm",
    };

    /// <summary>
    /// Creates the example as a complete workspace (project file, <c>src</c>, assets, docs, build) exactly as the New
    /// Project wizard does, and returns the project file path.
    /// </summary>
    public static string CreateWorkspace(string platformId, string templateId, string directory, string? profileId = null)
    {
        var platform = DesignerPlatforms.For(platformId);
        var profile = platform.TargetProfiles.First(item => item.Id == (profileId ?? DefaultProfileId(platformId)));
        return GameWorkspace.CreateProject(platform, templateId, profile, Path.Combine(directory, "WordProcessor.cmideproj"));
    }

    private const string PetwinMain = """
        /* Word processor - starts the petwin form; the application is in user_events.c. */
        #include "petwin_form.h"

        int main(void)
        {
            petwin_form_run();
            return 0;
        }
        """;

    private static void SmallScreen(Dictionary<string, string> files, string terminal)
    {
        files["main.c"] = Read("wp_small.c");
        files["ss_term.h"] = Read("ss_term.h");
        files[terminal] = Read(terminal);
    }

    private static string Config(string body, bool selfTest = true) =>
        "/* Per-target settings of the word processor, written by the New Project wizard. */\r\n" +
        "#ifndef WP_CONFIG_H\r\n#define WP_CONFIG_H\r\n" + body + "\r\n" +
        (selfTest
            ? "/* Uncomment to type, save, clear, reload and compare a styled text at start-up and show SELFTEST PASS or FAIL. */\r\n" +
              "/* #define WP_SELFTEST */\r\n"
            : "") +
        "#endif\r\n";

    private static string Read(string fileName)
    {
        var assembly = typeof(WordProcessorTemplate).Assembly;
        using var stream = assembly.GetManifestResourceStream("ClassicMacIde.Apps." + fileName)
            ?? throw new InvalidOperationException($"Missing word processor resource '{fileName}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private sealed record Tool(string Id, string Text, string? Handler);

    private static readonly Tool[] Tools =
    [
        new("OpenButton", "Open", "OnOpenClick"), new("SaveButton", "Save", "OnSaveClick"),
        new("BoldButton", "B", "OnBoldClick"), new("ItalicButton", "I", "OnItalicClick"), new("UnderButton", "U", "OnUnderClick"),
        new("LeftButton", "L", "OnLeftClick"), new("CenterButton", "C", "OnCenterClick"), new("RightButton", "R", "OnRightClick"),
        new("FindButton", "Find", "OnFindClick"), new("ReplButton", "Repl", "OnReplClick"), new("CountButton", "Count", "OnCountClick"),
    ];

    private static IReadOnlyList<DesignerControl> DosControls(MacTargetProfile profile)
    {
        var registry = FreeRTOSx86WidgetCatalog.CreateRegistry();
        var small = profile.ScreenHeight < 300;
        var buttonHeight = small ? 22 : 28;
        var list = new List<DesignerControl>();
        double x = 6;
        foreach (var tool in Tools)
        {
            var width = Math.Max(48, tool.Text.Length * 9 + 14);
            list.Add(registry.CreateControl(tool.Id, "button", x, 4, tool.Text)
                .WithGeometry(x, 4, width, buttonHeight).WithEvent("OnClick", tool.Handler));
            x += width + (tool.Id is "SaveButton" or "UnderButton" or "RightButton" ? 14 : 4);
        }

        var pageTop = 4 + buttonHeight + 6;
        var statusHeight = 20;
        var pageHeight = profile.ScreenHeight - pageTop - statusHeight - 8;
        list.Add(registry.CreateControl("Page", "static-text", 8, pageTop, "Loading...")
            .WithGeometry(8, pageTop, profile.ScreenWidth - 16, pageHeight));
        list.Add(registry.CreateControl("Status", "static-text", 8, profile.ScreenHeight - statusHeight - 2, "Ready")
            .WithGeometry(8, profile.ScreenHeight - statusHeight - 2, profile.ScreenWidth - 16, statusHeight));
        return list;
    }

    private static IReadOnlyList<DesignerControl> AmigaControls(MacTargetProfile profile)
    {
        var registry = AmigaLvglForm.CreateRegistry();
        var list = new List<DesignerControl>();
        if (SpreadsheetApp.IsAmigaHighResolution(profile))
        {
            // 640 pixels hold the whole toolbar in one row of 30 pixel buttons; the page takes the rest of the screen.
            var x = 4;
            foreach (var tool in Tools)
            {
                var width = Math.Max(48, tool.Text.Length * 9 + 14);
                list.Add(registry.CreateControl(tool.Id, "button", x, 4, tool.Text)
                    .WithGeometry(x, 4, width, 30).WithEvent("OnClick", tool.Handler));
                x += width + (tool.Id is "SaveButton" or "UnderButton" or "RightButton" ? 14 : 4);
            }

            list.Add(registry.CreateControl("Page", "lvgl-span", 4, 40, "Loading...")
                .WithGeometry(4, 40, profile.ScreenWidth - 8, profile.ScreenHeight - 40 - 34));
            list.Add(registry.CreateControl("Status", "static-text", 4, profile.ScreenHeight - 30, "Ready")
                .WithGeometry(4, profile.ScreenHeight - 30, profile.ScreenWidth - 8, 26));
            return list;
        }

        // The button widget is at least 48 x 20 pixels, so the 320 pixel screen gets a toolbar of two rows.
        var index = 0;
        var amigaX = 2;
        foreach (var tool in Tools)
        {
            // Sized from the label (9 pixels per character at the widest) so the text always fits its button.
            if (index == 6) amigaX = 2;
            var width = Math.Max(50, tool.Text.Length * 9 + 10);
            var y = index < 6 ? 2 : 24;
            list.Add(registry.CreateControl(tool.Id, "button", amigaX, y, tool.Text)
                .WithGeometry(amigaX, y, width, 20).WithEvent("OnClick", tool.Handler));
            amigaX += width + 2;
            index++;
        }

        list.Add(registry.CreateControl("Page", "lvgl-span", 2, 48, "Loading...")
            .WithGeometry(2, 48, profile.ScreenWidth - 4, profile.ScreenHeight - 48 - 24));
        list.Add(registry.CreateControl("Status", "static-text", 2, profile.ScreenHeight - 22, "Ready")
            .WithGeometry(2, profile.ScreenHeight - 22, profile.ScreenWidth - 4, 20));
        return list;
    }

    private static IReadOnlyList<DesignerControl> C64Controls(MacTargetProfile profile)
    {
        var registry = PetwinWidgetCatalog.CreateRegistry();
        var columns = PetwinCodeGenerator.ColumnsOf(profile);
        var wide = columns >= 80;
        DesignerControl At(string id, string type, int x, int y, int w, int h, string? text = null) =>
            registry.CreateControl(id, type, PetwinGeometry.ToPixels(x), PetwinGeometry.ToPixels(y), text)
                .WithGeometry(PetwinGeometry.ToPixels(x), PetwinGeometry.ToPixels(y), PetwinGeometry.ToPixels(w), PetwinGeometry.ToPixels(h));

        var list = new List<DesignerControl>
        {
            At("Menu", PetwinWidgetCatalog.MenuBar, 0, 0, columns, 1)
                .WithProperty("items", "File=New,Open,Save,Save as,Quit\nEdit=Select all,Find,Find again,Replace,Delete line\nFormat=Bold,Italic,Underline,Left,Center,Right\nTools=Word count,Help")
                .WithEvent("OnSelect", "OnMenuSelect"),
            At("Status", PetwinWidgetCatalog.Status, 0, 24, columns, 1, "F1 menu  F3 toolbar"),
        };
        var x = 0;
        foreach (var tool in Tools)
        {
            var text = wide ? tool.Text : tool.Text switch { "Open" => "Opn", "Save" => "Sav", "Find" => "Fnd", "Repl" => "Rpl", "Count" => "Wds", var t => t };
            if (!wide && tool.Id is "CountButton" or "ReplButton")
            {
                continue;
            }

            var width = text.Length + 2;
            list.Add(At(tool.Id, PetwinWidgetCatalog.Button, x, 1, width, 1, text).WithEvent("OnClick", tool.Handler));
            x += width + (tool.Id is "SaveButton" or "UnderButton" or "RightButton" ? 1 : 0);
        }

        return list;
    }
}
