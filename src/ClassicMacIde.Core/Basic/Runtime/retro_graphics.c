/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#include <conio.h>
#include "retro_graphics.h"
#include "retro_console_hw.h"
#include "c64gfx.h"

static unsigned char drawing = 1;       /* VIC colour of the next shape */
static unsigned char panel_ink, panel_paper;
static unsigned char picture_paper;

static unsigned char ink(unsigned char color)
{
    if (color != RCON_KEEP) drawing = c64gfx_from_cga(color);
    return drawing;
}

static unsigned char panel_rows(void)
{
    unsigned char row = c64gfx_split_row();
    return row ? (unsigned char)(25 - row) : 1;
}

static void panel_put(unsigned char column, unsigned char row, char c)
{
    c64gfx_panel_put(column, row, c);
}

static void panel_colors(unsigned char foreground, unsigned char background)
{
    if (foreground != RCON_KEEP) panel_ink = c64gfx_from_cga(foreground);
    if (background != RCON_KEEP) panel_paper = c64gfx_from_cga(background);
    c64gfx_panel_color(panel_ink, panel_paper);
}

static const rcon_panel panel = {
    panel_rows, panel_put, c64gfx_panel_scroll, c64gfx_clear_panel, panel_colors
};

unsigned char rgfx_screen(unsigned char mode, unsigned char background)
{
    unsigned char paper;
    if (mode == 0) {
        rgfx_close();
        return 1;
    }
    paper = background == RCON_KEEP ? 0 : c64gfx_from_cga(background);
    if (!c64gfx_mode()) {
        /* The panel starts in the text screen's colours. */
        panel_ink = textcolor(1);
        textcolor(panel_ink);
        panel_paper = (unsigned char)(*(volatile unsigned char *)0xD021 & 15);
    }
    if (!c64gfx_open(mode, paper)) return 0;
    picture_paper = paper;
    c64gfx_panel_color(panel_ink, panel_paper);
    rcon_hw_panel = &panel;
    rcon_resize();
    return 1;
}

unsigned char rgfx_split(unsigned char row)
{
    if (!c64gfx_split(row)) return 0;
    rcon_resize();
    return 1;
}

void rgfx_close(void)
{
    if (!c64gfx_mode()) return;
    c64gfx_close();
    rcon_hw_panel = 0;
    rcon_resize();
    rcon_clear();
}

void rgfx_pset(int x, int y, unsigned char color)
{
    c64gfx_plot(x, y, ink(color));
}

void rgfx_preset(int x, int y)
{
    c64gfx_unplot(x, y);
}

void rgfx_line(int x0, int y0, int x1, int y1, unsigned char color)
{
    c64gfx_line(x0, y0, x1, y1, ink(color));
}

void rgfx_box(int x0, int y0, int x1, int y1, unsigned char color)
{
    c64gfx_box(x0, y0, x1, y1, ink(color));
}

void rgfx_bar(int x0, int y0, int x1, int y1, unsigned char color)
{
    c64gfx_bar(x0, y0, x1, y1, ink(color));
}

void rgfx_circle(int x, int y, int radius, unsigned char color)
{
    c64gfx_circle(x, y, radius, ink(color));
}

unsigned char rgfx_text(int row, int column, const char *text, unsigned char color)
{
    if (row < 1 || row > 25 || column < 1 || column > 40) return c64gfx_mode() == C64GFX_HIRES;
    return c64gfx_text((unsigned char)(column - 1), (unsigned char)(row - 1), text, ink(color), picture_paper);
}

int rgfx_point(int x, int y)
{
    return c64gfx_mode() ? c64gfx_to_cga(c64gfx_point(x, y)) : -1;
}

void rgfx_cls(unsigned char what)
{
    if (!c64gfx_mode()) {
        rcon_clear();
        return;
    }
    if (what != 2) c64gfx_clear_picture();
    if (what != 1) rcon_clear();
}
