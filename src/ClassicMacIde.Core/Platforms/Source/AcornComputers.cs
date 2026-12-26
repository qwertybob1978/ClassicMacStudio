using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The Acorn platforms: the Archimedes (ARM2 and ARM3, RISC OS 3, 26-bit APCS) and the Risc PC and A7000 (RISC OS 5,
/// 32-bit APCS). One runtime (<c>Platforms/Source/RiscOs</c>) serves both: a small C library on RISC OS SWIs, a
/// full-screen 256-colour canvas for the games and a Wimp toolkit with a console window for desktop applications.
/// </summary>
public static class AcornComputers
{
    public const string ArchimedesId = "archimedes";
    public const string RiscPcId = "riscpc";

    public const string A3000 = "arc-a3000";
    public const string A440 = "arc-a440";
    /// <summary>The Archimedes profile whose games draw native art in mode 28 on a VGA monitor.</summary>
    public const string A440Vga = "arc-a440-vga";

    public const string RiscPc610 = "riscpc-610";
    public const string RiscPcStrongArm = "riscpc-sa";
    public const string A7000 = "a7000";

    public const string HelloWindowTemplateId = "hello-window";
    public const string TextTemplateId = "text-screen";

    /// <summary>True for the platforms of this module.</summary>
    public static bool Includes(string? platformId) => platformId is ArchimedesId or RiscPcId;

    /// <summary>True when the platform's programs use the 26-bit procedure call standard.</summary>
    public static bool Is26Bit(string platformId) => platformId == ArchimedesId;

    public static SourceRetroPlatform CreateArchimedes() => Create(
        ArchimedesId, "Acorn Archimedes",
        "RISC OS 3 applications and games for the ARM2 and ARM3 machines (26-bit ARM). Built with the GCCSDK APCS-26 compiler " +
        "in WSL; runs in ArcEm with a ROM you install (the free ArcLibre ROM or your own RISC OS 3).",
        new RetroPlatformVersion("riscos-3", "RISC OS 3", [
            Hardware(A3000, "Archimedes A3000 (ARM2 8 MHz, 1 MB)", "ARM2 8 MHz", 1024,
                "VIDC1a, 256 colours from a 4096-colour palette, 8 sound channels"),
            Hardware(A440, "Archimedes A440/1 (ARM3 25 MHz, 4 MB)", "ARM3 25 MHz", 4096,
                "VIDC1a, 256 colours from a 4096-colour palette, 8 sound channels"),
            new(A440Vga, "Archimedes A440/1 with VGA monitor (640 x 480)", "ARM3 25 MHz", 4096,
                "VIDC1a, mode 28: 640 x 480, 256 colours (needs a VGA or multisync monitor)",
                new GraphicsProfile(640, 480, 8, PaletteModel.Fixed), CanBuildAndRun: true,
                Notes: "Games with native 16 x 16 art on a 640 x 480 screen."),
        ]),
        MacArchitecture.Arm26);

    public static SourceRetroPlatform CreateRiscPc() => Create(
        RiscPcId, "Acorn Risc PC and A7000",
        "RISC OS 5 applications and games for the Risc PC (ARM610, StrongARM) and A7000 (32-bit ARM). Built with the same " +
        "compiler with the 32-bit calling standard; runs in RPCEmu with a RISC OS 5 ROM you install.",
        new RetroPlatformVersion("riscos-5", "RISC OS 5", [
            Hardware(RiscPc610, "Risc PC 600 (ARM610 33 MHz)", "ARM610 33 MHz", 8192, "VIDC20, up to 24-bit colour"),
            Hardware(RiscPcStrongArm, "Risc PC StrongARM (233 MHz)", "StrongARM SA-110 233 MHz", 32768, "VIDC20, up to 24-bit colour"),
            Hardware(A7000, "Acorn A7000 (ARM7500 32 MHz)", "ARM7500 32 MHz", 8192, "VIDC20 core, up to 24-bit colour"),
            new(RiscPcHires, "Risc PC, high resolution (640 x 480)", "StrongARM SA-110 233 MHz", 32768, "VIDC20, mode 28: 640 x 480, 256 colours",
                new GraphicsProfile(640, 480, 8, PaletteModel.Fixed), CanBuildAndRun: true,
                Notes: "Games with native 16 x 16 art on a 640 x 480 screen."),
        ]),
        MacArchitecture.Arm32);

    /// <summary>The Risc PC profile whose games draw native art on the 640 x 480 screen (mode 28).</summary>
    public const string RiscPcHires = "riscpc-hires";

    private static RetroHardwareSpec Hardware(string id, string name, string cpu, int ram, string video) =>
        new(id, name, cpu, ram, video, new GraphicsProfile(320, 256, 8, PaletteModel.Fixed), CanBuildAndRun: true,
            Notes: "Games use a 320 x 256 screen in 256 colours; desktop applications are Wimp tasks.");

    private static SourceRetroPlatform Create(
        string id, string name, string description, RetroPlatformVersion version, MacArchitecture architecture)
    {
        var meta = new DescribedRetroPlatform(id, name, description, [version], [
            new(HelloWindowTemplateId, "Hello, Wimp", "A RISC OS desktop application: icon bar icon, menu and a window.", RetroSoftwareType.Desktop),
            new(TextTemplateId, "Text screen program", "A full-screen character program in C.", RetroSoftwareType.Desktop),
            new("portable-puzzle", "Switchboard puzzle", "A turn-based grid puzzle.", RetroSoftwareType.Game),
            PortableGameTemplate.Harbor,
            PortableGameTemplate.Watershed,
            PortableGameTemplate.Touchline,
            PortableGameTemplate.Depot,
            PortableGameTemplate.Hcm,
            .. PortableGameTemplate.TableGames,
        ], [RetroEditorIds.Palette, RetroEditorIds.Sprite, RetroEditorIds.Tile, RetroEditorIds.Level, RetroEditorIds.Map, RetroEditorIds.TextGameGraph]);
        var profiles = version.Hardware.Select(hardware => new MacTargetProfile(
            hardware.Id, hardware.DisplayName, architecture, hardware.Graphics.Width, hardware.Graphics.Height,
            DisplayColorMode.Color, hardware.Graphics.ColorDepthBits, TargetVerificationState.Candidate,
            graphicsBackendId: "text", isFullScreen: true) { PlatformId = id }).ToArray();
        return new SourceRetroPlatform(meta, profiles, MainSource);
    }

    /// <summary>The main.c of the two desktop templates (any other id gets the text program).</summary>
    public static string MainSource(string templateId, string projectName)
    {
        var title = new string(projectName.Where(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '-').ToArray());
        if (title.Length > 30) title = title[..30];
        return (templateId == HelloWindowTemplateId ? WimpMain : TextMain).Replace("@TITLE@", title);
    }

    /// <summary>The runtime files a template needs beside its own sources, as file name and content.</summary>
    public static IReadOnlyDictionary<string, string> RuntimeFiles(bool screen = false, bool wimp = false, bool console = false)
    {
        var names = new List<string> { "riscos.h", "riscos_libc.c", "stddef.h", "stdio.h", "stdlib.h", "string.h", "time.h", "limits.h", "stdint.h" };
        if (screen) names.AddRange(["riscos_screen.h", "riscos_screen.c", "riscos_font.h"]);
        if (wimp || console) names.AddRange(["riscos_wimp.h", "riscos_wimp.c"]);
        if (console) names.AddRange(["riscos_console.h", "riscos_console.c"]);
        return names.ToDictionary(name => name, Read);
    }

    /// <summary>The start-up code, built into build/ with the calling standard of the platform.</summary>
    public static string StartupAssembler(string platformId) =>
        Read("riscos_crt0.s").Replace("DCD\tCMS_MODE", "DCD\t" + (Is26Bit(platformId) ? "26" : "32"), StringComparison.Ordinal);

    internal static string Read(string name)
    {
        using var stream = typeof(AcornComputers).Assembly.GetManifestResourceStream("ClassicMacIde.RiscOs." + name)
            ?? throw new InvalidOperationException($"The embedded RISC OS source '{name}' is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private const string TextMain = """
        /* A full-screen RISC OS text program. printf and puts write to the screen; riscos.h has the system calls. */
        #include <stdio.h>
        #include "riscos.h"

        int main(void)
        {
            puts("@TITLE@");
            puts("");
            puts("Press any key to return to RISC OS.");
            while (riscos_inkey() < 0) {
                riscos_wait_vsync();
            }
            return 0;
        }
        """;

    private const string WimpMain = """
        /* A RISC OS desktop application: an icon on the icon bar (Menu button: its menu), and a window.
         * The program cooperates with the other tasks: it only runs when the Window Manager gives it an event. */
        #include <string.h>
        #include "riscos_wimp.h"

        #define WIDTH 640
        #define HEIGHT 320

        static int window;
        static int clicks;

        static void draw(int left, int top)
        {
            char line[32] = "Clicks in the window: ";
            int n = (int)strlen(line), value = clicks, digits = 1;
            while (value >= 10) { value /= 10; ++digits; }
            value = clicks;
            line[n + digits] = 0;
            while (digits > 0) { line[n + --digits] = (char)('0' + value % 10); value /= 10; }
            wimp_colour(7);
            wimp_text(left + 32, top - 48, "@TITLE@", (int)strlen("@TITLE@"));
            wimp_text(left + 32, top - 112, line, (int)strlen(line));
        }

        int main(void)
        {
            static const char *const items[] = { "Open", "Quit" };
            WimpBlock block;
            int running = 1, x, y, more;

            wimp_start("@TITLE@");
            window = wimp_create_window("@TITLE@", WIDTH, HEIGHT);
            wimp_iconbar("application");
            wimp_open_centred(window, WIDTH, HEIGHT);
            while (running) {
                switch (wimp_poll(&block)) {
                case WIMP_REDRAW:
                    for (more = wimp_redraw(&block, &x, &y); more; more = wimp_next_rectangle(&block)) draw(x, y);
                    break;
                case WIMP_OPEN:
                    wimp_open(&block);
                    break;
                case WIMP_CLOSE:
                    wimp_close(window);
                    break;
                case WIMP_CLICK:
                    if (block.w[3] == window) {
                        ++clicks;
                        wimp_force_redraw(window, 0, -HEIGHT, WIDTH, 0);
                    } else if (block.w[2] == 2) {          /* Menu button on the icon */
                        wimp_menu("@TITLE@", items, 2, block.w[0], 96 + 2 * 44);
                    } else {
                        wimp_open_centred(window, WIDTH, HEIGHT);
                    }
                    break;
                case WIMP_MENU:
                    if (block.w[0] == 0) wimp_open_centred(window, WIDTH, HEIGHT);
                    if (block.w[0] == 1) running = 0;
                    break;
                case WIMP_MESSAGE:
                    if (wimp_quit_requested(&block)) running = 0;
                    break;
                }
            }
            wimp_stop();
            return 0;
        }
        """;
}
