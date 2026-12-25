/* Watershed Councils on the graphics layer: terrain cells of 16 x 16 (the 8 x 8 tile repeated 2 x 2), towns as
 * opaque 16 x 16 tiles and units as 16 x 16 sprites, one sprite slot per unit. */
#define RETRO_ART_WATERSHED
#include "retro_art.h"
#include "retro_gfx_game.h"
#ifdef RETRO_GFX_MONO_ART
#include "mono_art.h"
#endif

#define MAP_COL ((32 - 2 * WIDTH) / 2)
#define MAP_ROW 3
#define BIG_TILES 16

static int retro_open(const char *title)
{
    unsigned char i;
    if (retro_gfx_open(title)) return 0;
    for (i = 0; i < WATER_TOWN; ++i) art_define(i, art_watershed[i]);
    for (i = WATER_TOWN; i < WATER_ART_COUNT; ++i) art_define2x((unsigned char)(BIG_TILES + 4 * (i - WATER_TOWN)), art_watershed[i]);
#ifdef RETRO_GFX_MONO_ART
    mono_art_register(); /* Hercules and compact Macintosh: the whole native screen with its own pictures */
#endif
    return 1;
}

static void clear_screen(void)
{
    retro_gfx_clear(RETRO_BLACK);
}

static void flat_cell(unsigned char col, unsigned char row, unsigned char tile)
{
    retro_gfx_tile(col, row, tile);
    retro_gfx_tile((unsigned char)(col + 1), row, tile);
    retro_gfx_tile(col, (unsigned char)(row + 1), tile);
    retro_gfx_tile((unsigned char)(col + 1), (unsigned char)(row + 1), tile);
}

static void draw_map(void)
{
    unsigned char x, y, cell, col, row, i;
    int town;
    for (y = 0; y < HEIGHT; ++y) {
        for (x = 0; x < WIDTH; ++x) {
            cell = (unsigned char)(y * WIDTH + x);
            col = (unsigned char)(MAP_COL + 2 * x);
            row = (unsigned char)(MAP_ROW + 2 * y);
            flat_cell(col, row, explored[cell] ? watershed_terrain[cell] : WATER_FOG);
            town = sight[cell] ? town_at(cell) : -1;
            if (town >= 0) art_cell2x(col, row, (unsigned char)(BIG_TILES + (towns[town].side == PLAYER ? 0 : 4)));
        }
    }
    for (i = 0; i < UNIT_LIMIT; ++i) {
        if (units[i].cell == NO_CELL || !sight[units[i].cell]) {
            retro_gfx_sprite(i, 0, 0, 255);
            continue;
        }
        retro_gfx_sprite_ex(i, (short)(MAP_COL * 8 + 16 * (units[i].cell % WIDTH)), (short)(MAP_ROW * 8 + 16 * (units[i].cell / WIDTH)),
                            (unsigned char)(BIG_TILES + 4 * (units[i].side == RIVAL ? 4 : units[i].type == SCOUT ? 2 : 3)), 2, 2);
    }
    if (selected_unit())
        retro_gfx_frame((short)(MAP_COL * 8 + 16 * (units[selected].cell % WIDTH)), (short)(MAP_ROW * 8 + 16 * (units[selected].cell / WIDTH)),
                        16, 16, RETRO_YELLOW);
}

static void draw(void)
{
    char text[40];
    const Faction *player = &factions[PLAYER];
    const Unit *unit = selected_unit() ? &units[selected] : 0;
    gfx_line(0, 0, 20, RETRO_YELLOW, "WATERSHED COUNCILS");
    sprintf(text, "TURN %u/%u", year, (unsigned)WATERSHED_S0_TURNS);
    gfx_line(20, 0, 12, RETRO_WHITE, text);
    sprintf(text, "GOLD %u  TOWNS %u  %s %u/9", player->treasury, (unsigned)controlled(PLAYER),
            player->tech == ALL_TECH ? "DONE" : player->study == CROPS ? "CROPS" : "METAL", (unsigned)player->science);
    gfx_line(0, 1, 32, RETRO_LIGHT_GREEN, text);
    if (unit) sprintf(text, "%s MOVES %u HP %u", unit->type == SCOUT ? "SCOUT" : "GUARD", (unsigned)unit->moves, (unsigned)unit->strength);
    else sprintf(text, "NO UNIT SELECTED");
    gfx_line(0, 2, 32, RETRO_WHITE, text);
    draw_map();
    gfx_line(0, 21, 32, RETRO_LIGHT_GREY, "WASD MOVE G NEXT F FOUND E END");
    gfx_line(0, 22, 32, RETRO_LIGHT_GREY, "B GUARD N SCOUT R STUDY Q QUIT");
    gfx_line(0, 23, 32, RETRO_YELLOW, outcome > 0 ? "COUNCILS UNITED!  1 RESTART" :
             outcome < 0 ? "THE COUNCIL FELL.  1 RESTART" : notice);
    retro_gfx_present();
}
