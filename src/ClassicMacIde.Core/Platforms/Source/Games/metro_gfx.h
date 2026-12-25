#ifndef CMS_METRO_GFX_H
#define CMS_METRO_GFX_H

/* Metro Planner on the graphics layer: the 32 x 18 city map fills rows 1..18, row 19 holds the demand bars, the tax
 * and approval figures and the population history, row 20 the tool palette, rows 21..23 the information, message and
 * help lines. The tiles come from metro_art.h (generated from the sprite sheet metro.cmsprites). */
#include "retro_art.h"
#include "metro_art.h"
#ifdef RETRO_GFX_MONO_ART
#include "mono_art.h"
#endif

#define MAP_ROW 1
#define TOOLBAR_ROW 20

static unsigned char shown[MN];
static unsigned char toolbar_drawn;
static unsigned char drawn_tool = 255;

static const char *const month_names[12] = { "JAN", "FEB", "MAR", "APR", "MAY", "JUN", "JUL", "AUG", "SEP", "OCT", "NOV", "DEC" };
static const unsigned char tool_icon[TOOL_COUNT] =
    { MA_RES1, MA_COM1, MA_IND1, MA_ROAD, MA_WIRE, MA_PLANT, MA_PARK, MA_POLICE, MA_FIRE, MA_ICON_BULL };

static int metro_open(const char *title)
{
    unsigned short i;
    if (retro_gfx_open(title)) return 0;
    for (i = 0; i < MA_COUNT; ++i) art_define((unsigned char)i, art_metro[i]);
    for (i = 0; i < MN; ++i) shown[i] = 255;
#ifdef RETRO_GFX_MONO_ART
    mono_art_register(); /* Hercules and compact Macintosh: the whole native screen with its own pictures */
#endif
    return 1;
}

static unsigned char heat_tile(unsigned char value)
{
    return (unsigned char)(MA_HEAT0 + (value >> 6));
}

static unsigned char tile_at(unsigned short i)
{
    unsigned char k = kind[i], x = (unsigned char)(i % MW), horizontal, vertical;
    if (view != VIEW_NORMAL && k != K_WATER) {
        if (view == VIEW_POWER && is_zone(k)) return (flg[i] & F_POWER) ? MA_HEAT0 : MA_HEAT3;
        if (view == VIEW_POLLUTION) return heat_tile(pol[i]);
        if (view == VIEW_CRIME && is_zone(k)) return heat_tile(crime_at(i));
        if (view == VIEW_VALUE) return (unsigned char)(MA_HEAT3 - (lv[i] >> 6));
    }
    switch (k) {
    case K_GRASS: return MA_GRASS;
    case K_WATER: return MA_WATER;
    case K_FOREST: return MA_FOREST;
    case K_ROAD:
        horizontal = (unsigned char)((x > 0 && kind[i - 1] == K_ROAD) || (x < MW - 1 && kind[i + 1] == K_ROAD));
        vertical = (unsigned char)((i >= MW && kind[i - MW] == K_ROAD) || (i + MW < MN && kind[i + MW] == K_ROAD));
        return horizontal && !vertical ? MA_ROAD_H : vertical && !horizontal ? MA_ROAD_V : MA_ROAD;
    case K_RES: return (unsigned char)(MA_RES0 + lvl[i]);
    case K_COM: return (unsigned char)(MA_COM0 + lvl[i]);
    case K_IND: return (unsigned char)(MA_IND0 + lvl[i]);
    case K_WIRE: return MA_WIRE;
    case K_PLANT: return MA_PLANT;
    case K_PARK: return MA_PARK;
    case K_POLICE: return MA_POLICE;
    case K_FIRE: return MA_FIRE;
    case K_RUBBLE: return MA_RUBBLE;
    default: return (unsigned char)(MA_BURN0 + ((x + (i / MW)) & 1));
    }
}

static void draw_map(void)
{
    unsigned short i;
    unsigned char t;
    for (i = 0; i < MN; ++i) {
        t = tile_at(i);
        if (t != shown[i]) {
            shown[i] = t;
            retro_gfx_tile((unsigned char)(i % MW), (unsigned char)(MAP_ROW + i / MW), t);
        }
    }
}

static void draw_bar(unsigned char col, signed char demand, unsigned char color)
{
    short x = (short)(col * 8), height = (short)((demand < 0 ? -demand : demand) * 4 / 100);
    retro_gfx_fill(x, 152, 8, 8, RETRO_BLACK);
    retro_gfx_fill(x, 156, 8, 1, RETRO_DARK_GREY);
    if (demand > 0) retro_gfx_fill((short)(x + 1), (short)(156 - height), 6, height, color);
    else if (demand < 0) retro_gfx_fill((short)(x + 1), 157, 6, height, color);
}

static void draw_history(void)
{
    unsigned char i;
    unsigned short top = 50;
    short height;
    for (i = 0; i < 12; ++i) if (hist[i] > top) top = hist[i];
    retro_gfx_fill(160, 152, 96, 8, RETRO_BLACK);
    for (i = 0; i < 12; ++i) {
        height = (short)((unsigned long)hist[i] * 8 / top);
        if (height > 0) retro_gfx_fill((short)(160 + i * 8), (short)(160 - height), 7, height, RETRO_LIGHT_GREEN);
    }
}

static void draw_toolbar(void)
{
    unsigned char i;
    char digit[2];
    digit[1] = '\0';
    for (i = 0; i < TOOL_COUNT; ++i) {
        retro_gfx_tile((unsigned char)(i * 3), TOOLBAR_ROW, tool_icon[i]);
        digit[0] = (char)(i == 9 ? '0' : '1' + i);
        retro_gfx_text((unsigned char)(i * 3 + 1), TOOLBAR_ROW, RETRO_LIGHT_GREY, digit);
        if (i == tool) retro_gfx_frame((short)(i * 24), TOOLBAR_ROW * 8, 16, 8, RETRO_YELLOW);
    }
    drawn_tool = tool;
}

static const char *view_legend(void)
{
    return view == VIEW_POWER ? "POWER: RED = NO POWER" : view == VIEW_POLLUTION ? "POLLUTION: RED = DIRTY" :
           view == VIEW_CRIME ? "CRIME: RED = HIGH" : "LAND VALUE: RED = LOW";
}

static void metro_draw(void)
{
    char line[40];
    sprintf(line, "$%ld  POP %u  %s %u", funds, (unsigned)pop, month_names[months % 12], (unsigned)(1950 + months / 12));
    gfx_line(0, 0, 32, funds < 0 ? RETRO_ORANGE : RETRO_YELLOW, line);
    draw_map();
    retro_gfx_text(0, 19, RETRO_LIGHT_GREEN, "R");
    draw_bar(1, dem_r, RETRO_LIGHT_GREEN);
    retro_gfx_text(2, 19, RETRO_LIGHT_BLUE, "C");
    draw_bar(3, dem_c, RETRO_LIGHT_BLUE);
    retro_gfx_text(4, 19, RETRO_YELLOW, "I");
    draw_bar(5, dem_i, RETRO_YELLOW);
    sprintf(line, "TAX%2u%% APR%3u", (unsigned)tax, (unsigned)approval);
    gfx_line(7, 19, 13, approval < TUNE.approval_floor ? RETRO_ORANGE : RETRO_LIGHT_GREY, line);
    draw_history();
    if (drawn_tool != tool || !toolbar_drawn) { toolbar_drawn = 1; draw_toolbar(); }
    if (view != VIEW_NORMAL) gfx_line(0, 21, 32, RETRO_WHITE, view_legend());
    else {
        sprintf(line, "%s $%u %u,%u %s", tools[tool].name, (unsigned)tools[tool].cost, (unsigned)cx, (unsigned)cy,
                kind_name(kind[IDX(cx, cy)]));
        gfx_line(0, 21, 32, RETRO_WHITE, line);
    }
    gfx_line(0, 22, 32, events >= EV_ALARM || ending > END_WIN ? RETRO_ORANGE : RETRO_LIGHT_GREEN, note);
    if (ending >= 0) gfx_line(0, 23, 32, RETRO_LIGHT_GREY, "R RESTART  C OTHER CITY  Q QUIT");
    else gfx_line(0, 23, 32, RETRO_LIGHT_GREY, "N MONTH P RUN V VIEW +- TAX Q");
}

static void metro_cursor(void)
{
    retro_gfx_sprite(0, (short)(cx * 8), (short)((MAP_ROW + cy) * 8), MA_CURSOR);
}

#endif
