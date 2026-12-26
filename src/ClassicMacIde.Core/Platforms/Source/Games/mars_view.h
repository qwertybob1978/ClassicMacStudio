
#ifndef CMS_MARS_VIEW_H
#define CMS_MARS_VIEW_H
#if defined(MARS_EDITION_IIE) && defined(RETRO_A2_LCX)
#pragma rodata-name(push, "LCX")
#endif
#include "mars_art.h"
#include "mars_sound.h"
#if defined(MARS_EDITION_IIE) && defined(RETRO_A2_LCX)
#pragma rodata-name(pop)
#endif

static unsigned char mars_view_x, mars_view_y, mars_cursor_x, mars_cursor_y;
static unsigned char mars_columns, mars_rows, mars_map_left, mars_map_top;
/* Character cells across one map cell: 2 in the large tile edition, where a map cell is 16 x 16 pixels. */
#ifdef MARS_LARGE
#define MARS_TILE_CHARS 2
#else
#define MARS_TILE_CHARS 1
#endif
static unsigned char mars_menu, mars_choice, mars_placing, mars_store, mars_overview;
/* Context panel: what the selection decides the side panel offers (0 hints, 1 construction yard build list,
   2 unit orders) and the order armed from the panel that the next map click carries out. */
static unsigned char mars_ctx, mars_armed, mars_note_left;
static const char *mars_note;
#define MARS_ORDER_ROWS 4
static const char *const mars_order_names[MARS_ORDER_ROWS] = { "MOVE", "ATTACK", "HARVEST", "STOP" };

static unsigned char mars_ctx_type, mars_list_number;

/* 0 hints, 1 the Castrum (structures), 2 units (orders), 3 a building that trains units (its units). */
static unsigned char mars_context(void)
{
    unsigned char i, j, yard = 0, units = 0, maker = 0, type = 0;
    for (i = 0; i < MARS_CAP; ++i) {
        const MarsActor *a = &mars_actors[i];
        if (!a->hp || a->team || !mars_bit(mars_selection, i)) continue;
        if (a->type == MARS_CASTRUM) yard = 1;
        else if (mars_stats[a->type].speed) units = 1;
        else if (!maker)
            for (j = 0; j < TECH_COUNT; ++j)
                if (!mars_stats[j].structure && j != MARS_RAIDER && j != MARS_DRILL_RIG && tech_producer[j] == a->type) { maker = 1; type = a->type; break; }
    }
    mars_ctx_type = type;
    return units ? 2 : yard ? 1 : maker ? 3 : 0;
}

/* The build list follows the context: structures for the Castrum, a building's own units for a barracks, a foundry
   and the like, and everything when the list was opened by hand without a selection. */
static unsigned char mars_listed(unsigned char i)
{
    if (i == MARS_CASTRUM || i == MARS_RAIDER || i == MARS_DRILL_RIG || i >= TECH_COUNT) return 0;
    if (mars_ctx == 1) return mars_stats[i].structure;
    if (mars_ctx == 3) return !mars_stats[i].structure && tech_producer[i] == mars_ctx_type;
    return 1;
}
static unsigned char mars_list_item(unsigned char position)
{
    unsigned char i;
    for (i = 0; i < TECH_COUNT; ++i)
        if (mars_listed(i) && position-- == 0) return i;
    return MARS_NONE;
}
static unsigned char mars_list_pos(unsigned char type)
{
    unsigned char i, n = 0;
    for (i = 0; i < type && i < TECH_COUNT; ++i) if (mars_listed(i)) ++n;
    return n;
}
static unsigned char mars_list_start(unsigned char number)
{
    unsigned char pos = mars_list_pos(mars_choice);
    return pos >= number ? (unsigned char)(pos - number + 1) : 0;
}
static unsigned char mars_ui_alert, mars_dust, mars_phase, mars_mute;
#if defined(MARS_EDITION_IIE) && defined(__CC65__)
#pragma bss-name(push, "LOWBSS")
#endif
#ifdef MARS_NATIVE_MONO
/* Native 1-bit screens: one slot per visible 16 x 16 cell; bit 8 marks the cursor and bit 9 a selected unit. */
#define MARS_VIEW_CELLS (MARS_VIEW_COLS * MARS_VIEW_ROWS)
static unsigned short mars_shown[MARS_VIEW_CELLS];
/* What the minimap currently shows, so only changed cells are redrawn (a redraw of every cell made it blink). */
static unsigned char mars_mini[MARS_SIZE * MARS_SIZE], mars_mini_rect[4];
#else
#define MARS_VIEW_CELLS (24 * 21)
#endif
#if defined(MARS_NATIVE_MONO)
/* mars_shown is defined above. */
#elif defined(MARS_EDITION_VIC) && defined(__C64__) && !defined(RETRO_TEST_HOOKS)
/* The slot lies above the VIC-II banks used by this edition and below cc65's stack. */
#define mars_shown ((unsigned char *)0xC000u)
#elif defined(MARS_EDITION_C128) && defined(__CC65__) && !defined(RETRO_TEST_HOOKS)
#define mars_shown ((unsigned char *)0x1900u)
#else
static unsigned char mars_shown[MARS_VIEW_CELLS];
#endif
#if defined(MARS_EDITION_IIE) && defined(__CC65__)
#pragma bss-name(pop)
#endif
#if !defined(MARS_NATIVE_VIC) && !defined(MARS_NATIVE_MONO)
static unsigned char mars_pixels8[64];
#endif
static unsigned char mars_radar_row;
static const unsigned char *mars_song_at, *mars_fx_at;
static unsigned char mars_song_wait, mars_fx_wait;

static void mars_clear_view(void)
{
#ifdef MARS_NATIVE_MONO
    memset(mars_shown, 255, sizeof(mars_shown));
    memset(mars_mini, 255, sizeof(mars_mini));
    memset(mars_mini_rect, 255, sizeof(mars_mini_rect));
#else
    memset(mars_shown, 255, MARS_VIEW_CELLS);
#endif
}

#ifndef MARS_NATIVE_MONO
static void mars_text_num(unsigned char col, unsigned char row, const char *label, unsigned short value,
                          unsigned char color, unsigned char width)
{
    char line[33];
    unsigned char at = 0, pos;
    while (*label && at < width) line[at++] = *label++;
    for (pos = at; pos < width; ++pos) line[pos] = ' ';
    line[width] = '\0';
    pos = width;
    do { line[--pos] = (char)('0' + value % 10); value /= 10; } while (value && pos > at);
    retro_gfx_text(col, row, color, line);
}
#endif /* !MARS_NATIVE_MONO */

static unsigned char mars_beacon_at(unsigned int cell)
{
    return mars_objective == MARS_GOAL_REACH && cell == mars_cell(mars_map->beacon_x, mars_map->beacon_y);
}

static unsigned char mars_art_for(unsigned int cell)
{
    unsigned char tile, actor, offset;
    const MarsActor *a;
    const MarsStat *st;
    if (!mars_bit(mars_fog[0], cell)) return 0;
    actor = mars_occ[cell] & 127;
    if (actor) {
        a = &mars_actors[actor - 1]; st = &mars_stats[a->type];
        offset = 0;
#if !MARS_COMPACT && (!defined(MARS_EDITION_ULTIMATE) || defined(MARS_LARGE))
        if (st->structure) offset = (unsigned char)((mars_cell_y(cell) - mars_y(a)) * st->w + mars_cell_x(cell) - mars_x(a));
#endif
        if (!st->structure && st->members > 1 && a->hp * 3U < st->hp) return MARS_ART_HEADING_EAGLE;
        if (a->hp < st->hp / 3 && mars_dust == 1) return MARS_ART_EFFECT_SMOKE;
#if MARS_COMPACT || (defined(MARS_EDITION_ULTIMATE) && !defined(MARS_LARGE))
        if (a->team && mars_dust == 2) return MARS_ART_HEADING_EAGLE;
#endif
        return (unsigned char)(mars_stamp[a->type][a->team] + offset);
    }
    if (mars_beacon_at(cell)) return MARS_ART_HEADING_EAGLE;
    tile = mars_tile(cell);
#if defined(MARS_LARGE) && defined(MARS_ART_ROCK_COUNT)
    if (tile == 3) {
        /* Open rock: the same map position always shows the same variant. */
        unsigned char x = (unsigned char)mars_cell_x(cell), y = (unsigned char)mars_cell_y(cell);
        offset = (unsigned char)((unsigned char)(x * 5 + y * 3 + ((x * y) >> 1)) % MARS_ART_ROCK_COUNT);
        if (offset) return (unsigned char)(MARS_ART_ROCKS + offset - 1);
    }
#endif
    return tile == 7 ? (unsigned char)(MARS_ART_DUST + mars_dust) : tile;
}


static void mars_load_tiles(void)
{
#if !defined(MARS_NATIVE_VIC) && !defined(MARS_NATIVE_MONO)
    unsigned char tile, i, data;
    for (tile = 0; tile < MARS_ART_COUNT; ++tile) {
        for (i = 0; i < 32; ++i) {
            data = mars_pixels[tile][i];
            mars_pixels8[i * 2] = data & 15;
            mars_pixels8[i * 2 + 1] = data >> 4;
        }
        if (tile == MARS_ART_SELECTION)
            for (i = 0; i < 64; ++i) if (!mars_pixels8[i]) mars_pixels8[i] = RETRO_TRANSPARENT;
        retro_gfx_define_tile(tile, mars_pixels8);
    }
#endif
}

static void mars_center(unsigned char x, unsigned char y)
{
    mars_view_x = x > mars_columns / 2 ? (unsigned char)(x - mars_columns / 2) : 0;
    mars_view_y = y > mars_rows / 2 ? (unsigned char)(y - mars_rows / 2) : 0;
    if (mars_size > mars_columns && mars_view_x > mars_size - mars_columns) mars_view_x = mars_size - mars_columns;
    if (mars_size > mars_rows && mars_view_y > mars_size - mars_rows) mars_view_y = mars_size - mars_rows;
    mars_clear_view();
}

static void mars_cursor_move(int dx, int dy)
{
    int x = mars_cursor_x + dx, y = mars_cursor_y + dy;
    if (x >= 0 && x < mars_size) mars_cursor_x = (unsigned char)x;
    if (y >= 0 && y < mars_size) mars_cursor_y = (unsigned char)y;
    if (mars_cursor_x < mars_view_x || mars_cursor_x >= mars_view_x + mars_columns ||
        mars_cursor_y < mars_view_y || mars_cursor_y >= mars_view_y + mars_rows) mars_center(mars_cursor_x, mars_cursor_y);
}

#ifndef MARS_NATIVE_MONO
static void mars_map_view(void)
{
    unsigned char x, y, tile, cx = mars_cursor_x, cy = mars_cursor_y;
    unsigned int cell, slot;
#if defined(MARS_EDITION_IIE) && defined(__CC65__)
    retro_gfx_sprite(0, 0, 0, 255);
#endif
    for (y = 0; y < mars_rows; ++y)
        for (x = 0; x < mars_columns; ++x) {
            cell = mars_cell(x + mars_view_x, y + mars_view_y);
            slot = (unsigned int)y * mars_columns + x;
            tile = x + mars_view_x >= mars_size || y + mars_view_y >= mars_size ? 0 : mars_art_for(cell);
            if (mars_shown[slot] != tile) {
                mars_shown[slot] = tile;
                retro_gfx_tile((unsigned char)(x * MARS_TILE_CHARS + mars_map_left),
                               (unsigned char)(y * MARS_TILE_CHARS + mars_map_top), tile);
            }
        }
    if (cx >= mars_view_x && cy >= mars_view_y && cx < mars_view_x + mars_columns && cy < mars_view_y + mars_rows)
        retro_gfx_sprite(0, (short)((cx - mars_view_x) * MARS_TILE_CHARS * 8 + mars_map_left * 8),
                         (short)((cy - mars_view_y) * MARS_TILE_CHARS * 8 + mars_map_top * 8), MARS_ART_SELECTION);
    else retro_gfx_sprite(0, 0, 0, 255);
}

static void mars_radar(short x, short y, unsigned char span)
{
    unsigned char u, row = mars_radar_row, shade, tx, ty;
    unsigned int cell;
    if (row >= span) row = 0;
    if (mars_size == 64) ty = (unsigned char)(row * 64U / span);
    else ty = (unsigned char)(row * mars_size / span);
    for (u = 0; u < span; ++u) {
        tx = (unsigned char)(u * mars_size / span);
        cell = mars_cell(tx, ty);
        shade = 0;
        if (mars_bit(mars_fog[0], cell)) {
            shade = mars_ground(cell) ? 11 : 12;
            if (mars_tile(cell) == 7) shade = 8;
            if (mars_beacon_at(cell)) shade = 1;
            if (mars_occ[cell]) shade = mars_actors[(mars_occ[cell] & 127) - 1].team ? 3 : 7;
        }
        if (mars_distance(cell, mars_cell(mars_cursor_x, mars_cursor_y)) < 2) shade = 1;
        retro_gfx_fill(x + u, y + row, 1, 1, shade);
    }
    mars_radar_row = (unsigned char)(row + 1);
}

static void mars_menu_draw(unsigned char col, unsigned char row, unsigned char number)
{
    unsigned char i, count = 0, start, active;
    char line[9];
    const char *name;
    if (mars_ctx == 2 && !mars_menu) {
        for (i = 0; i < MARS_ORDER_ROWS && i < number; ++i) {
            name = mars_order_names[i];
            memset(line, ' ', 8);
            line[8] = '\0';
            line[0] = mars_armed == (i == 0 ? MARS_MOVE : MARS_ATTACK) && i < 2 ? '>' : ' ';
            for (active = 0; active < 7 && name[active]; ++active) line[active + 1] = name[active];
            retro_gfx_text(col, (unsigned char)(row + i), 7, line);
        }
        for (; i < number; ++i) retro_gfx_text(col, (unsigned char)(row + i), 1, "        ");
        return;
    }
    mars_list_number = number;
    start = mars_list_start(number);
    for (count = 0; count < number; ++count) {
        i = mars_list_item((unsigned char)(start + count));
        if (i == MARS_NONE) break;
        name = mars_stats[i].name;
        memset(line, ' ', 8);
        line[8] = '\0'; line[0] = i == mars_choice ? '>' : ' ';
        for (active = 0; active < 7 && name[active]; ++active) line[active + 1] = name[active];
        retro_gfx_text(col, (unsigned char)(row + count), i == mars_choice ? 7 : mars_available(0, i) ? 1 : 12, line);
    }
    while (count < number) retro_gfx_text(col, (unsigned char)(row + count++), 1, "        ");
}

static void mars_status(unsigned char row, unsigned char color)
{
    unsigned char i, selected = 0;
    for (i = 0; i < MARS_CAP; ++i) if (mars_bit(mars_selection, i)) ++selected;
    if (mars_placing != MARS_NONE) {
        retro_gfx_text(0, row, color, "PLACE ON ROCK  SPACE / CLICK   ");
        return;
    }
    if (mars_ui_alert) {
        retro_gfx_text(0, row, color, "CASTRUM UNDER ATTACK           ");
        return;
    }
    if (mars_note_left) {
        retro_gfx_text(0, row, color, mars_note);
        return;
    }
    if (selected == 1) {
        for (i = 0; i < MARS_CAP; ++i) if (mars_actors[i].hp && !mars_actors[i].team && mars_bit(mars_selection, i)) break;
        if (i < MARS_CAP) {
            char name[15];
            unsigned char k;
            memset(name, ' ', 14); name[14] = '\0';
            for (k = 0; k < 14 && mars_stats[mars_actors[i].type].name[k]; ++k) name[k] = mars_stats[mars_actors[i].type].name[k];
            mars_text_num(0, row, "HP", mars_actors[i].hp, color, 7);
            mars_text_num(7, row, "/", mars_stats[mars_actors[i].type].hp, color, 5);
            retro_gfx_text(12, row, color, " ");
            retro_gfx_text(13, row, color, name);
            retro_gfx_text(27, row, color, "     "); /* nothing of an earlier message may stay on the line */
            return;
        }
    }
    mars_text_num(0, row, "SEL", selected, color, 7);
    if (mars_objective == MARS_GOAL_SURVIVE)
        mars_text_num(8, row, "HOLD SEC", (unsigned short)(mars_goal_value - mars_ticks / 10), color, 13);
    else mars_text_num(8, row, "FERRITE", mars_sides[0].mined, color, 13);
    mars_text_num(22, row, "HQ", mars_actors[mars_heads[0]].hp, color, 8);
    /* The gaps between the three fields: without these, letters of an earlier message stay between the numbers. */
    retro_gfx_text(7, row, color, " ");
    retro_gfx_text(21, row, color, " ");
    retro_gfx_text(30, row, color, "  ");
}

#endif /* !MARS_NATIVE_MONO */

static const unsigned char *mars_mission_song(void)
{
#ifndef MARS_EDITION_IIE
    return (mars_mission & 1) ? mars_song_1 : mars_song_0;
#else
    return 0;
#endif
}

static void mars_sound_frame(void)
{
#ifndef RETRO_TEST_HOOKS
    unsigned char note;
    if (mars_fx_at) {
        if (mars_fx_wait) --mars_fx_wait;
        else if (*mars_fx_at == 255) {
            mars_fx_at = 0;
            retro_gfx_tone(1, 0, 0);
        } else {
            note = *mars_fx_at++;
            mars_fx_wait = *mars_fx_at++;
            retro_gfx_tone(1, note & 127, note >> 7);
        }
    }
    if (mars_song_at && !mars_fx_at && !mars_mute) {
        if (mars_song_wait) --mars_song_wait;
        else {
            if (*mars_song_at == 255) mars_song_at = mars_mission_song();
            if (mars_song_at && *mars_song_at != 255) {
                note = *mars_song_at++;
                mars_song_wait = *mars_song_at++;
                retro_gfx_tone(0, note & 127, note >> 7);
            }
        }
    }
#endif
}

static void mars_cue(unsigned char event)
{
    static const unsigned char cue[] = { 0, MARS_SFX_HARVEST, MARS_SFX_COMPLETE, MARS_SFX_READY, MARS_SFX_PLACED,
        MARS_SFX_SHOT, MARS_SFX_EXPLOSION, MARS_SFX_UNDER_ATTACK };
    if (event != MARS_EVENT_NONE) {
        mars_fx_at = mars_cues[cue[event]];
        mars_fx_wait = 0;
    }
    if (event == MARS_EVENT_ALARM) mars_ui_alert = 16;
}

#endif
