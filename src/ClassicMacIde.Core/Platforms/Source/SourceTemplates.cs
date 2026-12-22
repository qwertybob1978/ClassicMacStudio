namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>Starter <c>main.c</c> programs for the source-only platforms (each compiles with its toolchain).</summary>
public static class SourceTemplates
{
    public static string Commodore64(string templateId, string projectName) => templateId == Gfxwin.GfxWinForm.TemplateId
        ? Gfxwin.GfxWinForm.MainSource.Replace("{0}", projectName, StringComparison.Ordinal)
        : templateId == "petwin-form"
        ? $$"""
            /* {{projectName}} - a petwin text-mode form. The form is drawn by the designer (petwin_form.c);
               put your code in user_events.c. */
            #include "petwin_form.h"

            int main(void)
            {
                petwin_form_run();
                return 0;
            }
            """
        : templateId == "sprite-game"
        ? $$"""
            /* {{projectName}} - a sprite bouncing across the C64 screen (cc65, VIC-II). */
            #include <c64.h>
            #include <conio.h>

            #define SPRITE_BLOCK 13
            static const unsigned char ball[63] = {
                0x00, 0x7E, 0x00, 0x03, 0xFF, 0xC0, 0x07, 0xFF, 0xE0,
                0x0F, 0xFF, 0xF0, 0x1F, 0xFF, 0xF8, 0x1F, 0xFF, 0xF8,
                0x3F, 0xFF, 0xFC, 0x3F, 0xFF, 0xFC, 0x3F, 0xFF, 0xFC,
                0x3F, 0xFF, 0xFC, 0x3F, 0xFF, 0xFC, 0x3F, 0xFF, 0xFC,
                0x1F, 0xFF, 0xF8, 0x1F, 0xFF, 0xF8, 0x0F, 0xFF, 0xF0,
                0x07, 0xFF, 0xE0, 0x03, 0xFF, 0xC0, 0x00, 0x7E, 0x00,
                0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            };

            int main(void)
            {
                unsigned char *data = (unsigned char *)(SPRITE_BLOCK * 64);
                unsigned char i;
                unsigned char x = 60, y = 100;
                signed char dx = 2, dy = 1;

                for (i = 0; i < 63; ++i) {
                    data[i] = ball[i];
                }
                *(unsigned char *)0x07F8 = SPRITE_BLOCK;
                clrscr();
                cputsxy(8, 2, "SPRITE DEMO");
                VIC.spr_color[0] = COLOR_YELLOW;
                VIC.spr_ena = 0x01;
                for (;;) {
                    while (VIC.rasterline != 250) {
                    }
                    x = (unsigned char)(x + dx);
                    y = (unsigned char)(y + dy);
                    if (x < 30 || x > 220) dx = -dx;
                    if (y < 60 || y > 220) dy = -dy;
                    VIC.spr0_x = x;
                    VIC.spr0_y = y;
                }
            }
            """
        : $$"""
            /* {{projectName}} - a text program for the Commodore 64 (cc65). */
            #include <conio.h>
            #include <stdio.h>

            int main(void)
            {
                clrscr();
                cputsxy(4, 4, "HELLO FROM {{projectName.ToUpperInvariant()}}");
                cputsxy(4, 6, "PRESS ANY KEY");
                cgetc();
                return 0;
            }
            """;

    public static string AppleII(string templateId, string projectName) => templateId == "hires-game"
        ? $$"""
            /* {{projectName}} - Hi-Res graphics on the Apple II: a box moving across the screen (cc65). */
            #include <conio.h>
            #include <apple2.h>

            #define HGR_BASE 0x2000

            static unsigned char *row_address(unsigned char y)
            {
                return (unsigned char *)(HGR_BASE + ((unsigned)(y & 7) << 10) +
                    ((unsigned)((y >> 3) & 7) << 7) + (unsigned)(y >> 6) * 40);
            }

            static void clear_screen(void)
            {
                unsigned char y, x;
                for (y = 0; y < 192; ++y) {
                    unsigned char *row = row_address(y);
                    for (x = 0; x < 40; ++x) row[x] = 0;
                }
            }

            static void draw_box(unsigned char col, unsigned char top, unsigned char value)
            {
                unsigned char y;
                for (y = top; y < top + 16; ++y) {
                    unsigned char *row = row_address(y);
                    row[col] = value;
                    row[col + 1] = value;
                }
            }

            int main(void)
            {
                unsigned char col = 0;
                clear_screen();
                *(volatile unsigned char *)0xC050 = 0; /* graphics */
                *(volatile unsigned char *)0xC052 = 0; /* full screen */
                *(volatile unsigned char *)0xC057 = 0; /* Hi-Res */
                for (;;) {
                    unsigned int wait;
                    draw_box(col, 88, 0x2A);
                    for (wait = 0; wait < 2000; ++wait) {
                    }
                    draw_box(col, 88, 0);
                    col = (unsigned char)((col + 1) % 38);
                }
            }
            """
        : $$"""
            /* {{projectName}} - an 80-column text program for the Apple II (cc65). */
            #include <conio.h>
            #include <stdio.h>

            int main(void)
            {
                clrscr();
                cputsxy(4, 4, "HELLO FROM {{projectName.ToUpperInvariant()}}");
                cputsxy(4, 6, "PRESS ANY KEY");
                cgetc();
                return 0;
            }
            """;

    public static string Amiga(string templateId, string projectName) => templateId == "game-loop"
        ? $$"""
            /* {{projectName}} - a frame loop that moves a box in an Intuition window (amiga-gcc). */
            #include <exec/types.h>
            #include <intuition/intuition.h>
            #include <graphics/rastport.h>
            #include <proto/exec.h>
            #include <proto/intuition.h>
            #include <proto/graphics.h>
            #include <proto/dos.h>

            struct IntuitionBase *IntuitionBase;
            struct GfxBase *GfxBase;

            int main(void)
            {
                struct Window *window;
                struct NewWindow nw = {0};
                LONG x = 10, dx = 3;
                BOOL running = TRUE;

                IntuitionBase = (struct IntuitionBase *)OpenLibrary("intuition.library", 33);
                GfxBase = (struct GfxBase *)OpenLibrary("graphics.library", 33);
                if (!IntuitionBase || !GfxBase) return 20;
                nw.Width = 300; nw.Height = 120;
                nw.DetailPen = 0; nw.BlockPen = 1;
                nw.Title = (UBYTE *)"{{projectName}}";
                nw.Flags = WFLG_CLOSEGADGET | WFLG_DRAGBAR | WFLG_DEPTHGADGET | WFLG_ACTIVATE;
                nw.IDCMPFlags = IDCMP_CLOSEWINDOW;
                nw.Type = WBENCHSCREEN;
                window = OpenWindow(&nw);
                if (window) {
                    while (running) {
                        struct IntuiMessage *message;
                        SetAPen(window->RPort, 0);
                        RectFill(window->RPort, x, 40, x + 20, 60);
                        x += dx;
                        if (x < 10 || x > 260) dx = -dx;
                        SetAPen(window->RPort, 2);
                        RectFill(window->RPort, x, 40, x + 20, 60);
                        Delay(1);
                        while ((message = (struct IntuiMessage *)GetMsg(window->UserPort)) != NULL) {
                            if (message->Class == IDCMP_CLOSEWINDOW) running = FALSE;
                            ReplyMsg((struct Message *)message);
                        }
                    }
                    CloseWindow(window);
                }
                CloseLibrary((struct Library *)GfxBase);
                CloseLibrary((struct Library *)IntuitionBase);
                return 0;
            }
            """
        : $$"""
            /* {{projectName}} - an Intuition window (amiga-gcc). */
            #include <exec/types.h>
            #include <intuition/intuition.h>
            #include <proto/exec.h>
            #include <proto/intuition.h>

            struct IntuitionBase *IntuitionBase;

            int main(void)
            {
                struct Window *window;
                struct NewWindow nw = {0};
                BOOL running = TRUE;

                IntuitionBase = (struct IntuitionBase *)OpenLibrary("intuition.library", 33);
                if (!IntuitionBase) return 20;
                nw.Width = 300; nw.Height = 100;
                nw.DetailPen = 0; nw.BlockPen = 1;
                nw.Title = (UBYTE *)"{{projectName}}";
                nw.Flags = WFLG_CLOSEGADGET | WFLG_DRAGBAR | WFLG_DEPTHGADGET | WFLG_ACTIVATE;
                nw.IDCMPFlags = IDCMP_CLOSEWINDOW;
                nw.Type = WBENCHSCREEN;
                window = OpenWindow(&nw);
                if (window) {
                    while (running) {
                        struct IntuiMessage *message;
                        WaitPort(window->UserPort);
                        while ((message = (struct IntuiMessage *)GetMsg(window->UserPort)) != NULL) {
                            if (message->Class == IDCMP_CLOSEWINDOW) running = FALSE;
                            ReplyMsg((struct Message *)message);
                        }
                    }
                    CloseWindow(window);
                }
                CloseLibrary((struct Library *)IntuitionBase);
                return 0;
            }
            """;

    public static string Cpm(string templateId, string projectName) => $$"""
        /* {{projectName}} - a text program for CP/M on the Z80 (Z88DK). */
        #include <stdio.h>

        int main(void)
        {
            printf("HELLO FROM {{projectName.ToUpperInvariant()}}\n");
            return 0;
        }
        """;
}
