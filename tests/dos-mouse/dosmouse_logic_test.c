/* Host test of the pure logic in dos_mouse.h (built with -DDOSMOUSE_NO_HW, so no DOS calls). Prints one line per
 * failed check and exits with the number of failures. */
#include <stdio.h>
#include "dos_mouse.h"

static int failures;

#define CHECK(condition) do { if (!(condition)) { printf("FAIL line %d: %s\n", __LINE__, #condition); ++failures; } } while (0)

int main(void)
{
    short lx, ly;
    int inside;
    static const DosMouseMap vga = { 32, 4, 1, 1, 1, 1 };       /* 320 x 200, frame at (32, 4) */
    static const DosMouseMap cga2 = { 64, 4, 2, 1, 1, 1 };      /* 640 x 200, pixels doubled horizontally */
    static const DosMouseMap herc = { 104, 30, 2, 1, 3, 2 };    /* 720 x 348, 2 x horizontally, 3:2 vertically */
    static const DosMouseHotspot spots[] = { { 0, 21, 7, 1, 'g' }, { 8, 21, 5, 1, 'b' }, { 25, 23, 6, 1, 'q' } };

    /* 320 pixel modes report x doubled: 0..639 is 0..319 */
    CHECK(dosmouse_native_x(0, 320) == 0);
    CHECK(dosmouse_native_x(1, 320) == 0);
    CHECK(dosmouse_native_x(2, 320) == 1);
    CHECK(dosmouse_native_x(638, 320) == 319);
    CHECK(dosmouse_native_x(639, 320) == 319);
    /* 640 and wider modes are one to one */
    CHECK(dosmouse_native_x(639, 640) == 639);
    CHECK(dosmouse_native_x(719, 720) == 719);

    /* text mode: 80 columns = 8 per cell, 40 columns = 16 per cell, rows 8 */
    CHECK(dosmouse_text_cell(0, 80) == 0);
    CHECK(dosmouse_text_cell(7, 80) == 0);
    CHECK(dosmouse_text_cell(8, 80) == 1);
    CHECK(dosmouse_text_cell(639, 80) == 79);
    CHECK(dosmouse_text_cell(15, 40) == 0);
    CHECK(dosmouse_text_cell(16, 40) == 1);
    CHECK(dosmouse_text_cell(639, 40) == 39);
    CHECK(dosmouse_text_cell(199, 80) == 24);   /* 25 text rows: y / 8 */
    CHECK(dosmouse_text_cell(8, 0) == 1);       /* 0 columns falls back to 80 */

    /* VGA mode 13h: raw 0..639 -> native 0..319 -> logical frame starting at x 32 */
    inside = dosmouse_logical(&vga, dosmouse_native_x(64, 320), 4, 256, 192, &lx, &ly);
    CHECK(inside && lx == 0 && ly == 0);
    inside = dosmouse_logical(&vga, dosmouse_native_x(64 + 2 * 100, 320), 4 + 50, 256, 192, &lx, &ly);
    CHECK(inside && lx == 100 && ly == 50);
    inside = dosmouse_logical(&vga, dosmouse_native_x(10, 320), 100, 256, 192, &lx, &ly);   /* left border */
    CHECK(!inside && lx == 0 && ly == 96);
    inside = dosmouse_logical(&vga, dosmouse_native_x(630, 320), 100, 256, 192, &lx, &ly);  /* right border */
    CHECK(!inside && lx == 255);
    inside = dosmouse_logical(&vga, 100, 199, 256, 192, &lx, &ly);                           /* bottom border */
    CHECK(!inside && ly == 191);
    inside = dosmouse_logical(&vga, 100, 1, 256, 192, &lx, &ly);                             /* top border */
    CHECK(!inside && ly == 0);

    /* CGA 640 monochrome: logical = (native - 64) / 2, 512 pixels wide */
    inside = dosmouse_logical(&cga2, 64, 4, 256, 192, &lx, &ly);
    CHECK(inside && lx == 0 && ly == 0);
    inside = dosmouse_logical(&cga2, 64 + 2 * 255, 4 + 191, 256, 192, &lx, &ly);
    CHECK(inside && lx == 255 && ly == 191);
    inside = dosmouse_logical(&cga2, 64 + 2 * 256, 10, 256, 192, &lx, &ly);
    CHECK(!inside && lx == 255);
    inside = dosmouse_logical(&cga2, 65, 4, 256, 192, &lx, &ly);
    CHECK(inside && lx == 0);

    /* Hercules: x doubled from 104, y stretched 3:2 from 30 */
    inside = dosmouse_logical(&herc, 104, 30, 256, 192, &lx, &ly);
    CHECK(inside && lx == 0 && ly == 0);
    inside = dosmouse_logical(&herc, 104 + 2 * 128, 30 + 3 * 96 / 2, 256, 192, &lx, &ly);
    CHECK(inside && lx == 128 && ly == 96);
    inside = dosmouse_logical(&herc, 719, 347, 256, 192, &lx, &ly);
    CHECK(!inside);
    inside = dosmouse_logical(&herc, 104 + 511, 30 + 287, 256, 192, &lx, &ly);
    CHECK(inside && lx == 255 && ly == 191);

    /* hit testing */
    CHECK(dosmouse_hit(5, 5, 5, 5, 3, 3));
    CHECK(dosmouse_hit(7, 7, 5, 5, 3, 3));
    CHECK(!dosmouse_hit(8, 7, 5, 5, 3, 3));
    CHECK(!dosmouse_hit(4, 5, 5, 5, 3, 3));
    CHECK(!dosmouse_hit(5, 8, 5, 5, 3, 3));

    /* toolbars: button starts 6, 44, 90; the strip ends at 130 */
    {
        static const short starts[] = { 6, 44, 90 };
        static const short widths[] = { 80, 16, 40 };   /* three columns from x 40 */
        CHECK(dosmouse_span_index(5, starts, 3, 130) == -1);
        CHECK(dosmouse_span_index(6, starts, 3, 130) == 0);
        CHECK(dosmouse_span_index(43, starts, 3, 130) == 0);
        CHECK(dosmouse_span_index(44, starts, 3, 130) == 1);
        CHECK(dosmouse_span_index(129, starts, 3, 130) == 2);
        CHECK(dosmouse_span_index(130, starts, 3, 130) == -1);
        CHECK(dosmouse_span_index(50, starts, 0, 130) == -1);
        /* spreadsheet columns and rows */
        CHECK(dosmouse_col_at(39, 40, widths, 3) == -1);
        CHECK(dosmouse_col_at(40, 40, widths, 3) == 0);
        CHECK(dosmouse_col_at(119, 40, widths, 3) == 0);
        CHECK(dosmouse_col_at(120, 40, widths, 3) == 1);
        CHECK(dosmouse_col_at(136, 40, widths, 3) == 2);
        CHECK(dosmouse_col_at(176, 40, widths, 3) == -1);
        CHECK(dosmouse_row_at(79, 80, 16, 10) == -1);
        CHECK(dosmouse_row_at(80, 80, 16, 10) == 0);
        CHECK(dosmouse_row_at(95, 80, 16, 10) == 0);
        CHECK(dosmouse_row_at(96, 80, 16, 10) == 1);
        CHECK(dosmouse_row_at(239, 80, 16, 10) == 9);
        CHECK(dosmouse_row_at(240, 80, 16, 10) == -1);
    }

    /* button edges */
    CHECK(dosmouse_edges(0, DOSMOUSE_LEFT) == DOSMOUSE_LEFT);
    CHECK(dosmouse_edges(DOSMOUSE_LEFT, DOSMOUSE_LEFT) == 0);
    CHECK(dosmouse_edges(DOSMOUSE_LEFT, 0) == 0);
    CHECK(dosmouse_edges(DOSMOUSE_LEFT, DOSMOUSE_LEFT | DOSMOUSE_RIGHT) == DOSMOUSE_RIGHT);

    /* hotspots: click on a cell gives the printed key */
    CHECK(dosmouse_find_hotspot(spots, 3, 0, 21) == 'g');
    CHECK(dosmouse_find_hotspot(spots, 3, 6, 21) == 'g');
    CHECK(dosmouse_find_hotspot(spots, 3, 7, 21) == 0);
    CHECK(dosmouse_find_hotspot(spots, 3, 9, 21) == 'b');
    CHECK(dosmouse_find_hotspot(spots, 3, 30, 23) == 'q');
    CHECK(dosmouse_find_hotspot(spots, 3, 9, 22) == 0);
    CHECK(dosmouse_find_hotspot(spots, 0, 0, 21) == 0);

    /* per video mode table: virtual (driver) to native for the corners and the middle of every mode */
    {
        static const struct { const char *mode; unsigned short rx, ry, nx, ny; } cases[] = {
            { "text80x25", 639, 199, 639, 199 }, { "text80x25", 8, 8, 8, 8 },
            { "cga320x200", 639, 199, 319, 199 }, { "cga320x200", 320, 100, 160, 100 },
            { "cga640x200", 639, 199, 639, 199 }, { "ega320x200", 638, 0, 319, 0 },
            { "ega640x200", 320, 100, 320, 100 }, { "ega640x350", 639, 349, 639, 349 },
            { "vga640x480", 639, 479, 639, 479 }, { "vga640x480", 320, 240, 320, 240 },
            { "vga320x200", 639, 199, 319, 199 }, { "vga320x200", 2, 3, 1, 3 },
            { "herc720x348", 719, 347, 719, 347 }, { "herc720x348", 360, 174, 360, 174 },
            { "herc720x348", 0, 0, 0, 0 } };
        unsigned i;
        for (i = 0; i < sizeof cases / sizeof cases[0]; ++i)
        {
            const DosMouseMode *m = dosmouse_find_mode(cases[i].mode);
            CHECK(m != 0);
            if (!m) continue;
            CHECK(dosmouse_to_native(cases[i].rx, m->virtual_w, m->native_w) == cases[i].nx);
            CHECK(dosmouse_to_native(cases[i].ry, m->virtual_h, m->native_h) == cases[i].ny);
        }
        CHECK(dosmouse_find_mode("nope") == 0);
        /* a Hercules driver that ignores the range and keeps 640 x 200 reports the far corner as 639/199: dosmouse_to_native stops one short, dosmouse_scale (raw max known) reaches the corner */
        CHECK(dosmouse_scale(639, 639, 719) == 719 && dosmouse_scale(199, 199, 347) == 347);
        CHECK(dosmouse_to_native(639, 640, 720) == 718);
        CHECK(dosmouse_to_native(199, 200, 348) == 346);
    }

    /* corner calibration: marks at native (16, 16) and (703, 331); driver reported 14..625 and 5..190 */
    CHECK(dosmouse_cal_map(14, 14, 625, 16, 703, 719) == 16);
    CHECK(dosmouse_cal_map(625, 14, 625, 16, 703, 719) == 703);
    CHECK(dosmouse_cal_map(320, 14, 625, 16, 703, 719) == 16 + (320 - 14) * 687 / 611);
    CHECK(dosmouse_cal_map(0, 14, 625, 16, 703, 719) == 1);          /* extrapolated just below the mark */
    CHECK(dosmouse_cal_map(0, 14, 625, 16, 703, 719) >= 0);
    CHECK(dosmouse_cal_map(639, 14, 625, 16, 703, 719) == 718);      /* extrapolated above the mark */
    CHECK(dosmouse_cal_map(1000, 14, 625, 16, 703, 719) == 719);   /* clamped */
    CHECK(dosmouse_cal_map(5, 5, 190, 16, 331, 347) == 16);
    CHECK(dosmouse_cal_map(190, 5, 190, 16, 331, 347) == 331);
    CHECK(dosmouse_cal_map(77, 9, 9, 16, 331, 347) == 77);           /* degenerate: unchanged */

    /* scaling a driver range to the screen */
    CHECK(dosmouse_scale(0, 639, 719) == 0);
    CHECK(dosmouse_scale(639, 639, 719) == 719);
    CHECK(dosmouse_scale(319, 639, 719) == 358);
    CHECK(dosmouse_scale(199, 199, 347) == 347);
    CHECK(dosmouse_scale(719, 719, 719) == 719);
    CHECK(dosmouse_scale(50, 0, 719) == 50);        /* unknown maximum: unchanged */
    CHECK(dosmouse_scale(900, 639, 719) == 719);    /* clamped */

    /* motion counters integrate and clamp */
    CHECK(dosmouse_integrate(10, 5, 1, 719) == 15);
    CHECK(dosmouse_integrate(10, -20, 1, 719) == 0);
    CHECK(dosmouse_integrate(710, 20, 1, 719) == 719);
    CHECK(dosmouse_integrate(100, 3, 2, 719) == 106);

    {
        /* follow: motion counters win, absolute position is used when the driver reports none */
        short px = 360, py = 174;
        unsigned short lastx = 0, lasty = 0;
        dosmouse_follow(&px, &py, 10, -4, 5, 5, &lastx, &lasty, 719, 347);
        CHECK(px == 370 && py == 170 && lastx == 5 && lasty == 5);
        dosmouse_follow(&px, &py, 0, 0, 5, 5, &lastx, &lasty, 719, 347);          /* nothing moved */
        CHECK(px == 370 && py == 170);
        dosmouse_follow(&px, &py, 0, 0, 100, 200, &lastx, &lasty, 719, 347);      /* absolute move */
        CHECK(px == 100 && py == 200 && lastx == 100 && lasty == 200);
        dosmouse_follow(&px, &py, 0, 0, 900, 900, &lastx, &lasty, 719, 347);      /* clamped */
        CHECK(px == 719 && py == 347);
    }

    printf("%d failures\n", failures);
    return failures;
}
