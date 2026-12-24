using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The Atari ST and STE platform: colour (320 x 200, 16 colours) and monochrome (640 x 400) profiles, built with the
/// m68k-atari-mintelf GCC into a TOS program (.PRG), run in Hatari and exported to ST and MSA floppy images.
/// </summary>
public static class AtariSt
{
    public const string Id = "atari-st";

    public const string StColor = "atari-st-color";
    public const string StMono = "atari-st-mono";
    public const string SteColor = "atari-ste-color";
    public const string SteMono = "atari-ste-mono";

    public const string HelloTemplateId = "tos-program";
    public const string GemTemplateId = "gem-window";
    public const string SteSoundTemplateId = "ste-sound";

    public static bool IsMono(string? profileId) => profileId is StMono or SteMono;

    public static bool IsSte(string? profileId) => profileId is SteColor or SteMono;

    /// <summary>The DOS 8.3 base name of a project's program (TOS file names are at most eight characters).</summary>
    public static string ProgramName(string projectName)
    {
        var name = SourceBuildPlan.ProgramNameFor(projectName).ToUpperInvariant();
        return name.Length > 8 ? name[..8] : name;
    }

    private static readonly IReadOnlyList<RetroProjectTemplate> Templates =
    [
        new(HelloTemplateId, "TOS program", "A console program for TOS that prints text and waits for a key.", RetroSoftwareType.Desktop),
        new(GemTemplateId, "GEM window", "A GEM desktop application with a window, built with gemlib (AES and VDI).", RetroSoftwareType.Desktop),
        new(SteSoundTemplateId, "Sound demo (YM2149 and STE DMA)", "Plays a tune on the YM2149 and, on an STE, a sample through DMA sound.", RetroSoftwareType.Desktop),
        new("portable-puzzle", "Switchboard puzzle", "A turn-based grid puzzle.", RetroSoftwareType.Game),
        PortableGameTemplate.Harbor,
        PortableGameTemplate.Watershed,
        PortableGameTemplate.Touchline,
        PortableGameTemplate.Depot,
        PortableGameTemplate.Hcm,
        PortableGameTemplate.CryptDelve,
        PortableGameTemplate.PongDuel,
        PortableGameTemplate.Bellroot,
        PortableGameTemplate.Floodplain,
        .. PortableGameTemplate.TableGames,
    ];

    private static RetroHardwareSpec Hardware(string id, string name, string video, int width, int height, int depth, PaletteModel palette, string notes) =>
        new(id, name, "Motorola 68000 8 MHz", 1024, video, new GraphicsProfile(width, height, depth, palette), CanBuildAndRun: true, Notes: notes);

    public static DescribedRetroPlatform Describe() => new(
        Id,
        "Atari ST / STE",
        "TOS and GEM programs and games for the Atari ST and STE, built with the m68k-atari-mintelf GCC and run in Hatari with EmuTOS.",
        [
            new RetroPlatformVersion("tos-st", "Atari ST", [
                Hardware(StColor, "Atari ST, colour monitor (320 x 200, 16 of 512)", "ST low resolution, 16 colours", 320, 200, 4, PaletteModel.Clut,
                    "Builds a .PRG; runs in Hatari (--machine st, RGB monitor)."),
                Hardware(StMono, "Atari ST, monochrome monitor (640 x 400)", "ST high resolution, 1 bit per pixel", 640, 400, 1, PaletteModel.Fixed,
                    "Builds a .PRG; runs in Hatari (--machine st, monochrome monitor)."),
            ]),
            new RetroPlatformVersion("tos-ste", "Atari STE", [
                Hardware(SteColor, "Atari STE, colour monitor (320 x 200, 16 of 4096)", "STE low resolution, 16 colours, DMA sound", 320, 200, 4, PaletteModel.Clut,
                    "Builds a .PRG; runs in Hatari (--machine ste, RGB monitor)."),
                Hardware(SteMono, "Atari STE, monochrome monitor (640 x 400)", "ST high resolution, DMA sound", 640, 400, 1, PaletteModel.Fixed,
                    "Builds a .PRG; runs in Hatari (--machine ste, monochrome monitor)."),
            ]),
        ],
        Templates,
        [RetroEditorIds.Palette, RetroEditorIds.Sprite, RetroEditorIds.Tile, RetroEditorIds.Level]);

    public static SourceRetroPlatform CreatePlatform() => new(
        Describe(),
        [
            Profile(StColor, "Atari ST — 320 × 200 colour", false),
            Profile(StMono, "Atari ST — 640 × 400 monochrome", true),
            Profile(SteColor, "Atari STE — 320 × 200 colour", false),
            Profile(SteMono, "Atari STE — 640 × 400 monochrome", true),
        ],
        Main);

    private static MacTargetProfile Profile(string id, string name, bool mono) =>
        new(id, name, MacArchitecture.M68k, mono ? 640 : 320, mono ? 400 : 200,
            mono ? DisplayColorMode.Monochrome : DisplayColorMode.Color, mono ? 1 : 4, TargetVerificationState.Candidate,
            graphicsBackendId: "atarist", isFullScreen: true) { PlatformId = Id };

    /// <summary>The starter program of the templates that are not portable games.</summary>
    public static string Main(string templateId, string projectName) => templateId switch
    {
        GemTemplateId => GemMain(projectName),
        SteSoundTemplateId => SoundMain(projectName),
        _ => HelloMain(projectName),
    };

    /// <summary>Adds the runtime headers a template's sources include.</summary>
    internal static void AddRuntime(Dictionary<string, string> files, string templateId)
    {
        if (templateId == SteSoundTemplateId || files.Keys.Any(name => name is "retro_gfx_atarist.c" or "retro_game_atarist.c"))
        {
            files["st_sound.h"] = Assets.EditorAssetExport.RuntimeFile("st_sound.h");
        }

        if (files.Keys.Any(name => name is "retro_gfx_atarist.c" or "retro_game_atarist.c"))
        {
            files["st_system.h"] = Assets.EditorAssetExport.RuntimeFile("st_system.h");
        }
    }

    private static string CText(string value) =>
        new(value.Where(c => c is >= ' ' and < (char)127 and not ('"' or '\\')).ToArray());

    private static string HelloMain(string projectName) =>
        $$"""
        /* {{CText(projectName)}} - a TOS console program for the Atari ST and STE (m68k-atari-mintelf GCC). */
        #include <stdio.h>
        #include <osbind.h>

        int main(void)
        {
            printf("\033EHello from {{CText(projectName)}}\r\n\r\n");
            printf("Resolution %d\r\n", (int)Getrez());
            printf("Press a key to leave.\r\n");
            (void)Cnecin();
            return 0;
        }
        """;

    private static string GemMain(string projectName) =>
        $$"""
        /* {{CText(projectName)}} - a GEM application: one window that redraws itself and closes with its close box. */
        #include <gem.h>
        #include <mint/osbind.h>

        static short vdi_handle, window;

        static void open_workstation(void)
        {
            short work_in[11], work_out[57];
            short i;
            short cw, ch, bw, bh;
            for (i = 0; i < 10; ++i) work_in[i] = 1;
            work_in[10] = 2;
            vdi_handle = graf_handle(&cw, &ch, &bw, &bh);
            v_opnvwk(work_in, &vdi_handle, work_out);
        }

        static void draw(short x, short y, short w, short h)
        {
            short clip[4], box[4];
            short bx, by, bw, bh, list[4];
            wind_update(BEG_UPDATE);
            v_hide_c(vdi_handle);
            wind_get(window, WF_FIRSTXYWH, &list[0], &list[1], &list[2], &list[3]);
            while (list[2] && list[3]) {
                short left = list[0] > x ? list[0] : x, top = list[1] > y ? list[1] : y;
                short right = list[0] + list[2] < x + w ? list[0] + list[2] : x + w;
                short bottom = list[1] + list[3] < y + h ? list[1] + list[3] : y + h;
                if (right > left && bottom > top) {
                    clip[0] = left; clip[1] = top; clip[2] = right - 1; clip[3] = bottom - 1;
                    vs_clip(vdi_handle, 1, clip);
                    wind_get(window, WF_WORKXYWH, &bx, &by, &bw, &bh);
                    box[0] = bx; box[1] = by; box[2] = bx + bw - 1; box[3] = by + bh - 1;
                    vsf_color(vdi_handle, 0);
                    vsf_interior(vdi_handle, 1);
                    v_bar(vdi_handle, box);
                    v_gtext(vdi_handle, bx + 8, by + 24, "Hello from {{CText(projectName)}}");
                    v_gtext(vdi_handle, bx + 8, by + 48, "Close the window to quit.");
                }
                wind_get(window, WF_NEXTXYWH, &list[0], &list[1], &list[2], &list[3]);
            }
            v_show_c(vdi_handle, 1);
            wind_update(END_UPDATE);
        }

        int main(void)
        {
            short dx, dy, dw, dh, message[8];
            short kind = NAME | CLOSER | MOVER;
            static char title[] = " {{CText(projectName)}} ";

            if (appl_init() < 0) return 1;
            graf_mouse(ARROW, 0);
            open_workstation();
            wind_get(0, WF_WORKXYWH, &dx, &dy, &dw, &dh);
            window = wind_create(kind, dx, dy, dw, dh);
            if (window >= 0) {
                wind_set(window, WF_NAME, (short)((long)title >> 16), (short)((long)title & 0xFFFF), 0, 0);
                wind_open(window, dx + 16, dy + 16, dw - 32, dh - 32);
                for (;;) {
                    evnt_mesag(message);
                    if (message[0] == WM_REDRAW) draw(message[4], message[5], message[6], message[7]);
                    else if (message[0] == WM_TOPPED) wind_set(window, WF_TOP, 0, 0, 0, 0);
                    else if (message[0] == WM_MOVED) wind_set(window, WF_CURRXYWH, message[4], message[5], message[6], message[7]);
                    else if (message[0] == WM_CLOSED) break;
                }
                wind_close(window);
                wind_delete(window);
            }
            v_clsvwk(vdi_handle);
            appl_exit();
            return 0;
        }
        """;

    private static string SoundMain(string projectName) =>
        $$"""
        /* {{CText(projectName)}} - the sound hardware: a YM2149 scale on three channels and, on an STE, a DMA sample. */
        #include <stdio.h>
        #include <osbind.h>
        #include "st_sound.h"

        static signed char sample[6144];

        int main(void)
        {
            static const unsigned char scale[8] = { 60, 62, 64, 65, 67, 69, 71, 72 };
            unsigned i, f;

            printf("\033E{{CText(projectName)}}\r\n\r\nYM2149 scale\r\n");
            for (i = 0; i < 8; ++i) {
                st_tone(0, scale[i], 0, 13);
                st_tone(1, (unsigned char)(scale[i] - 12), 0, 10);
                for (f = 0; f < 12; ++f) Vsync();
            }
            st_sound_off();

            if (st_is_ste()) {
                printf("STE: DMA sample (12.5 kHz)\r\n");
                for (i = 0; i < sizeof sample; ++i) sample[i] = (signed char)(((i / 14) & 1) ? 64 - (int)(i / 100) : -64 + (int)(i / 100));
                st_dma_play(sample, sizeof sample, 1);
                for (f = 0; f < 40; ++f) Vsync();
                st_dma_stop();
            } else {
                printf("This is an ST: there is no DMA sound.\r\n");
            }

            printf("\r\nPress a key to leave.\r\n");
            (void)Cnecin();
            return 0;
        }
        """;
}
