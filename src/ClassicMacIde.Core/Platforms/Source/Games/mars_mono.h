
/* Mars Conquest on the native 1-bit screens: Hercules (720 x 348) and the compact Macintosh (512 x 342).
 *
 * Nothing here goes through the portable 256 x 192 canvas of retro_gfx.h. The game draws straight into a screen sized
 * 1-bit bitmap (one bit per pixel, bit 7 of a byte is the leftmost pixel, 1 = ink) and the platform file (the
 * Hercules or the Macintosh backend of this project) copies the changed rows to the display:
 *
 *   mars_mono_screen()  the bitmap, MONO_STRIDE bytes per row, MONO_H rows
 *   mars_mono_dirty()   tells the backend which rows changed
 *   mars_mono_pointer() mouse position in screen pixels and the held buttons
 *
 * The Atari ST with a monochrome monitor (640 x 400) is a third such screen.
 *
 * The art is the game's own 1-bit set (mars.cmsprites: 16 x 16 terrain and unit cells, 32 x 32 buildings) exported to
 * mars_art.h as mars_pixels[id][32] (16 rows of two bytes). Ink is lit on the Hercules and black on the Macintosh. */
#include "mars_mono_font.h"

#if defined(MARS_EDITION_DOS)
/* Hercules: 35 x 21 map cells of 16 x 16, a 160 pixel wide side panel with a 144 x 144 minimap. */
#define MONO_W 720
#define MONO_H 348
#define MARS_PANEL_X 560
#define MARS_MINI_SCALE 3
#define MARS_LIST_ROWS 12
#define MARS_LIST_NAME 11
#define MARS_LIST_WIDTH 18
#define MARS_FRAME_DIVISOR 5
#define MARS_CAPTION "HERCULES COMMAND POST"
#elif defined(MARS_EDITION_STMONO)
/* Atari ST monochrome monitor (640 x 400): 30 x 24 map cells, a 160 pixel wide side panel with a 128 x 128 minimap. */
#define MONO_W 640
#define MONO_H 400
#define MARS_PANEL_X 480
#define MARS_MINI_SCALE 2
#define MARS_LIST_ROWS 14
#define MARS_LIST_NAME 11
#define MARS_LIST_WIDTH 18
#define MARS_FRAME_DIVISOR 6
#define MARS_CAPTION "MONOCHROME COMMAND DESK"
#else
/* Macintosh Plus, SE and Classic: 23 x 20 map cells, a 144 pixel wide side panel with a 128 x 128 minimap (64 x 64 map). */
#define MONO_W 512
#define MONO_H 342
#define MARS_PANEL_X 368
#define MARS_MINI_SCALE 2
#define MARS_LIST_ROWS 14
#define MARS_LIST_NAME 9
#define MARS_LIST_WIDTH 15
#define MARS_FRAME_DIVISOR 6
#define MARS_CAPTION "AURELIAN COMMAND DESK"
#endif
#define MONO_STRIDE ((MONO_W + 7) / 8)
#define MARS_CELL 16
#define MARS_MAP_X_PX 0
#define MARS_MAP_Y_PX 12
#define MARS_PANEL_W (MONO_W - MARS_PANEL_X)
#define MARS_MINI_CELLS MARS_SIZE
#define MARS_MINI_PX (MARS_MINI_SCALE * MARS_MINI_CELLS)
#ifdef MARS_EDITION_DOS
#define MARS_SURVEY_SCALE 6
#else
#define MARS_SURVEY_SCALE 4
#endif
#define MARS_RADAR_X (MARS_PANEL_X + (MARS_PANEL_W - MARS_MINI_PX) / 2)
#define MARS_RADAR_Y 18
#define MARS_RADAR_SPAN MARS_MINI_PX
#define MARS_INFO_Y (MARS_RADAR_Y + MARS_MINI_PX + 8)
#define MARS_MENU_Y (MARS_INFO_Y + 34)
#define MARS_MENU_ROW_H 10
#define MARS_MENU_END (MARS_MENU_Y + MARS_LIST_ROWS * MARS_MENU_ROW_H)
#define MARS_MENU_ROW 0

enum { MONO_CLEAR, MONO_SET, MONO_XOR };

#ifdef RETRO_TEST_HOOKS
/* The host test build keeps the bitmap in memory and never shows it. */
static unsigned char mono_host_screen[(unsigned)MONO_STRIDE * MONO_H];
static unsigned char *mars_mono_screen(void) { return mono_host_screen; }
static void mars_mono_dirty(short top, short bottom) { (void)top; (void)bottom; }
static unsigned char mars_mono_pointer(short *x, short *y) { (void)x; (void)y; return 0; }
#else
extern unsigned char *mars_mono_screen(void);
extern void mars_mono_dirty(short top, short bottom);
extern unsigned char mars_mono_pointer(short *x, short *y);
#endif

static void mono_apply(unsigned char *at, unsigned char mask, unsigned char mode)
{
    if (mode == MONO_SET) *at |= mask;
    else if (mode == MONO_CLEAR) *at &= (unsigned char)~mask;
    else *at ^= mask;
}

static void mono_clear(void)
{
    memset(mars_mono_screen(), 0, (unsigned)MONO_STRIDE * MONO_H);
    mars_mono_dirty(0, MONO_H - 1);
}

static void mono_span(unsigned char *row, short x, short w, unsigned char mode)
{
    short last = (short)(x + w - 1), first_byte = (short)(x >> 3), last_byte = (short)(last >> 3), b;
    unsigned char head = (unsigned char)(0xFF >> (x & 7)), tail = (unsigned char)(0xFF << (7 - (last & 7)));
    if (w <= 0 || x < 0 || last >= MONO_W) return;
    if (first_byte == last_byte) { mono_apply(row + first_byte, (unsigned char)(head & tail), mode); return; }
    mono_apply(row + first_byte, head, mode);
    for (b = (short)(first_byte + 1); b < last_byte; ++b) mono_apply(row + b, 0xFF, mode);
    mono_apply(row + last_byte, tail, mode);
}

static void mono_rect(short x, short y, short w, short h, unsigned char mode)
{
    short r;
    unsigned char *screen = mars_mono_screen();
    if (y < 0 || y + h > MONO_H) return;
    for (r = 0; r < h; ++r) mono_span(screen + (unsigned)(y + r) * MONO_STRIDE, x, w, mode);
    mars_mono_dirty(y, (short)(y + h - 1));
}

static void mono_frame(short x, short y, short w, short h, unsigned char mode)
{
    mono_rect(x, y, w, 1, mode);
    mono_rect(x, (short)(y + h - 1), w, 1, mode);
    mono_rect(x, (short)(y + 1), 1, (short)(h - 2), mode);
    mono_rect((short)(x + w - 1), (short)(y + 1), 1, (short)(h - 2), mode);
}

/* One 16 x 16 cell (two bytes per row); x is a multiple of 8. */
static void mono_blit16(short x, short y, const unsigned char *rows)
{
    unsigned char *at = mars_mono_screen() + (unsigned)y * MONO_STRIDE + (x >> 3);
    unsigned char r;
    for (r = 0; r < 16; ++r, at += MONO_STRIDE) { at[0] = rows[r * 2]; at[1] = rows[r * 2 + 1]; }
    mars_mono_dirty(y, (short)(y + 15));
}

static unsigned char mono_reverse(unsigned char v)
{
    v = (unsigned char)((v >> 4) | (v << 4));
    v = (unsigned char)(((v & 0xCC) >> 2) | ((v & 0x33) << 2));
    return (unsigned char)(((v & 0xAA) >> 1) | ((v & 0x55) << 1));
}

/* 8 x 8 text, x a multiple of 8, padded with spaces to `width` characters (0 = no padding). */
static void mono_text(short x, short y, const char *text, unsigned char width, unsigned char inverse)
{
    unsigned char *at = mars_mono_screen() + (unsigned)y * MONO_STRIDE + (x >> 3);
    unsigned char r, code, count = 0, bits;
    while (*text || count < width) {
        code = *text ? (unsigned char)*text++ : ' ';
        if (code < 32 || code > 126) code = '?';
        if ((x >> 3) + count >= MONO_STRIDE) break;
        for (r = 0; r < 8; ++r) {
            bits = mono_reverse(mono_font[code - 32][r]);
            at[(unsigned)r * MONO_STRIDE] = inverse ? (unsigned char)~bits : bits;
        }
        ++at; ++count;
    }
    mars_mono_dirty(y, (short)(y + 7));
}

static void mono_label(short x, short y, const char *label, unsigned short value, unsigned char width, unsigned char inverse)
{
    char line[40], digits[6];
    unsigned char at = 0, count = 0;
    while (label[at] && at < width) { line[at] = label[at]; ++at; }
    do { digits[count++] = (char)('0' + value % 10); value /= 10; } while (value && count < 5);
    while (count && at < width) line[at++] = digits[--count];
    while (at < width) line[at++] = ' ';
    line[width] = '\0';
    mono_text(x, y, line, 0, inverse);
}

/* The engine and the shared main loop draw through these names on the other screens. */
#define retro_gfx_clear(color) mono_clear()
#define retro_gfx_sprite(slot, x, y, id) ((void)0)

static unsigned char mars_native_pointer(short *x, short *y) { return mars_mono_pointer(x, y); }

static void mars_native_open(void)
{
    mars_map_left = 0; mars_map_top = 0; mars_columns = MARS_VIEW_COLS; mars_rows = MARS_VIEW_ROWS;
}
static void mars_native_stage(void) {}
static void mars_native_close(void) {}

/* ---- Map ---------------------------------------------------------------------------------------------------- */

static void mars_map_view(void)
{
    unsigned char x, y, tile, actor;
    unsigned int cell, slot;
    unsigned short want;
    short px, py;
    for (y = 0; y < mars_rows; ++y)
        for (x = 0; x < mars_columns; ++x) {
            slot = (unsigned int)y * mars_columns + x;
            want = 0;
            if (x + mars_view_x < mars_size && y + mars_view_y < mars_size) {
                cell = mars_cell(x + mars_view_x, y + mars_view_y);
                tile = mars_art_for(cell);
                want = tile;
                if (tile) {
                    if (x + mars_view_x == mars_cursor_x && y + mars_view_y == mars_cursor_y) want |= 0x100;
                    actor = mars_occ[cell] & 127;
                    if (actor && mars_bit(mars_selection, actor - 1)) want |= 0x200;
                }
            }
            if (mars_shown[slot] == want) continue;
            mars_shown[slot] = want;
            px = (short)(MARS_MAP_X_PX + x * MARS_CELL);
            py = (short)(MARS_MAP_Y_PX + y * MARS_CELL);
            mono_blit16(px, py, mars_pixels[want & 255]);
            if (want & 0x100) mono_frame(px, py, 16, 16, MONO_XOR);
            if (want & 0x200) {
                /* Corner brackets, inverted over the art so they show on dark and light cells. */
                mono_rect((short)(px + 1), (short)(py + 1), 4, 1, MONO_XOR);
                mono_rect((short)(px + 1), (short)(py + 2), 1, 3, MONO_XOR);
                mono_rect((short)(px + 11), (short)(py + 1), 4, 1, MONO_XOR);
                mono_rect((short)(px + 14), (short)(py + 2), 1, 3, MONO_XOR);
                mono_rect((short)(px + 1), (short)(py + 14), 4, 1, MONO_XOR);
                mono_rect((short)(px + 1), (short)(py + 11), 1, 3, MONO_XOR);
                mono_rect((short)(px + 11), (short)(py + 14), 4, 1, MONO_XOR);
                mono_rect((short)(px + 14), (short)(py + 11), 1, 3, MONO_XOR);
            }
        }
}

/* ---- Minimap and survey map: one pattern per kind of cell, `scale` pixels square ---------------------------- */

/* 0 unexplored, 1 ground, 2 rock, 3 ferrite, 4 own unit or building, 5 enemy, 6 map cursor. */
static unsigned char mars_kind(unsigned char tx, unsigned char ty)
{
    unsigned int cell = mars_cell(tx, ty);
    if (!mars_bit(mars_fog[0], cell)) return 0;
    if (mars_occ[cell]) return mars_actors[(mars_occ[cell] & 127) - 1].team ? 5 : 4;
    if (mars_tile(cell) == 7 || mars_beacon_at(cell)) return 3;
    return mars_ground(cell) ? 1 : 2;
}

static void mars_kind_draw(short x, short y, unsigned char kind, unsigned char scale)
{
    short i;
    mono_rect(x, y, scale, scale, MONO_CLEAR);
    switch (kind) {
    case 0: break;
    case 1: mono_rect((short)(x + scale / 2), (short)(y + scale / 2), 1, 1, MONO_SET); break;
    case 2: mono_rect(x, y, scale, scale, MONO_SET); mono_rect((short)(x + scale / 2), (short)(y + scale / 2), 1, 1, MONO_CLEAR); break;
    case 3: for (i = 0; i < scale; ++i) mono_rect((short)(x + i), (short)(y + i), 1, 1, MONO_SET);
            for (i = 0; i < scale; ++i) mono_rect((short)(x + scale - 1 - i), (short)(y + i), 1, 1, MONO_SET);
            break;
    case 4: mono_rect(x, y, scale, scale, MONO_SET); break;
    default: mono_frame(x, y, scale, scale, MONO_SET);
             if (scale > 2) mono_rect((short)(x + 1), (short)(y + 1), (short)(scale - 2), (short)(scale - 2), MONO_CLEAR);
             break;
    }
}

static void mars_mini_cell(short x, short y, unsigned char u, unsigned char row)
{
    unsigned char kind = mars_kind(u, row);
    unsigned int at = (unsigned int)row * MARS_MINI_CELLS + u;
    if (mars_mini[at] == kind) return;
    mars_mini[at] = kind;
    mars_kind_draw((short)(x + u * MARS_MINI_SCALE), (short)(y + row * MARS_MINI_SCALE), kind, MARS_MINI_SCALE);
}

static void mars_mini_border(short x, short y, unsigned char left, unsigned char top, unsigned char w, unsigned char h)
{
    unsigned char u, v;
    for (v = top; v < top + h && v < mars_size; ++v)
        for (u = left; u < left + w && u < mars_size; ++u)
            if (v == top || v == top + h - 1 || u == left || u == left + w - 1) { mars_mini[(unsigned int)v * MARS_MINI_CELLS + u] = 254; mars_mini_cell(x, y, u, v); }
}

static void mars_radar(short x, short y, unsigned char span)
{
    unsigned char row, u, steps = 4, rows = mars_size;
    (void)span;
    /* Only the cells whose kind changed are redrawn, so the view frame does not flicker. */
    while (steps--) {
        row = mars_radar_row;
        if (row >= rows) row = 0;
        for (u = 0; u < mars_size; ++u) mars_mini_cell(x, y, u, row);
        mars_radar_row = (unsigned char)(row + 1);
    }
    /* The part of the map the window shows: wipe the old frame's cells when it moved, then draw the frame. */
    if (mars_mini_rect[0] != 255 && (mars_mini_rect[0] != mars_view_x || mars_mini_rect[1] != mars_view_y ||
                                     mars_mini_rect[2] != mars_columns || mars_mini_rect[3] != mars_rows))
        mars_mini_border(x, y, mars_mini_rect[0], mars_mini_rect[1], mars_mini_rect[2], mars_mini_rect[3]);
    mars_mini_rect[0] = mars_view_x; mars_mini_rect[1] = mars_view_y; mars_mini_rect[2] = mars_columns; mars_mini_rect[3] = mars_rows;
    mono_frame((short)(x + mars_view_x * MARS_MINI_SCALE), (short)(y + mars_view_y * MARS_MINI_SCALE),
               (short)(mars_columns * MARS_MINI_SCALE), (short)(mars_rows * MARS_MINI_SCALE), MONO_SET);
}

/* ---- Side panel --------------------------------------------------------------------------------------------- */

static void mars_menu_draw(short x, short y, unsigned char number)
{
    unsigned char i, count = 0, start, k;
    char line[MARS_LIST_WIDTH + 1];
    const char *name;
    unsigned short value;
    if (mars_ctx == 2 && !mars_menu) {
        for (count = 0; count < number; ++count) {
            if (count >= MARS_ORDER_ROWS) { mono_text(x, (short)(y + count * MARS_MENU_ROW_H), "", MARS_LIST_WIDTH, 0); continue; }
            memset(line, ' ', MARS_LIST_WIDTH);
            line[MARS_LIST_WIDTH] = '\0';
            line[0] = count < 2 && mars_armed == (count == 0 ? MARS_MOVE : MARS_ATTACK) ? '>' : ' ';
            for (k = 0; k < MARS_LIST_NAME && mars_order_names[count][k]; ++k) line[k + 1] = mars_order_names[count][k];
            mono_text(x, (short)(y + count * MARS_MENU_ROW_H), line, 0, (unsigned char)(line[0] == '>'));
        }
        return;
    }
    mars_list_number = number;
    start = mars_list_start(number);
    for (count = 0; count < number; ++count) {
        i = mars_list_item((unsigned char)(start + count));
        if (i == MARS_NONE) break;
        name = mars_stats[i].name;
        memset(line, ' ', MARS_LIST_WIDTH);
        line[MARS_LIST_WIDTH] = '\0';
        line[0] = i == mars_choice ? '>' : (mars_available(0, i) ? ' ' : '-');
        for (k = 0; k < MARS_LIST_NAME && name[k]; ++k) line[k + 1] = name[k];
        value = mars_stats[i].cost;
        k = MARS_LIST_WIDTH;
        do { line[--k] = (char)('0' + value % 10); value /= 10; } while (value && k > MARS_LIST_NAME + 1);
        mono_text(x, (short)(y + count * MARS_MENU_ROW_H), line, 0, (unsigned char)(i == mars_choice));
    }
    while (count < number) { mono_text(x, (short)(y + count * MARS_MENU_ROW_H), "", MARS_LIST_WIDTH, 0); ++count; }
}

static void mars_status(short x, short y, unsigned char width)
{
    unsigned char i, selected = 0;
    char line[80];
    for (i = 0; i < MARS_CAP; ++i) if (mars_bit(mars_selection, i)) ++selected;
    if (mars_placing != MARS_NONE) { mono_text(x, y, "Place on rock: click/SPACE, X cancels", width, 0); return; }
    if (mars_ui_alert) { mono_text(x, y, "THE CASTRUM IS UNDER ATTACK", width, 1); return; }
    if (mars_note_left) { mono_text(x, y, mars_note, width, 1); return; }
    memset(line, ' ', width);
    line[width] = '\0';
    mono_text(x, y, line, 0, 0);
    if (selected == 1) {
        for (i = 0; i < MARS_CAP; ++i) if (mars_actors[i].hp && !mars_actors[i].team && mars_bit(mars_selection, i)) break;
        if (i < MARS_CAP) {
            mono_text(x, y, mars_stats[mars_actors[i].type].name, 0, 0);
            mono_label((short)(x + 13 * 8), y, "Health ", mars_actors[i].hp, 12, 0);
            mono_label((short)(x + 26 * 8), y, "of ", mars_stats[mars_actors[i].type].hp, 8, 0);
            return;
        }
    }
    mono_label(x, y, "Selected ", selected, 12, 0);
    if (mars_objective == MARS_GOAL_SURVIVE)
        mono_label((short)(x + 13 * 8), y, "Hold s ", (unsigned short)(mars_goal_value - mars_ticks / 10), 15, 0);
    else mono_label((short)(x + 13 * 8), y, "Ferrite ", mars_sides[0].mined, 15, 0);
    mono_label((short)(x + 29 * 8), y, "HQ ", mars_actors[mars_heads[0]].hp, 8, 0);
}

static void mars_native_panel(unsigned char update)
{
    short x = (short)(MARS_PANEL_X + 8), y;
    unsigned char row;
    if (update) {
        mono_rect(0, 11, MONO_W, 1, MONO_SET);
        mono_rect(MARS_PANEL_X, 11, 1, MONO_H - 11, MONO_SET);
        mono_text(MARS_PANEL_X, 2, " COMMAND DESK", (unsigned char)(MARS_PANEL_W / 8), 1);
        mars_status(8, 2, (unsigned char)((MARS_PANEL_X - 8) / 8));
        mono_frame((short)(MARS_RADAR_X - 2), (short)(MARS_RADAR_Y - 2), (short)(MARS_MINI_PX + 4), (short)(MARS_MINI_PX + 4), MONO_SET);
        mono_label(x, MARS_INFO_Y, "Credits ", mars_sides[0].credits, (unsigned char)(MARS_LIST_WIDTH), 0);
        mono_label(x, (short)(MARS_INFO_Y + 10), mars_sides[0].power < 0 ? "Power -" : "Power +", (unsigned short)abs(mars_sides[0].power),
                   (unsigned char)(MARS_LIST_WIDTH), 0);
        mono_rect(MARS_PANEL_X, (short)(MARS_INFO_Y + 22), (short)MARS_PANEL_W, 1, MONO_SET);
        if (mars_menu || mars_ctx) mars_menu_draw(x, MARS_MENU_Y, MARS_LIST_ROWS);
        else {
            static const char *const orders[] = { "ORDERS", "B  Build menu", "F  All units", "A  Attack", "S  Stop", "H  Harvest",
                "V  Survey map", "G  Store group", "1-3 Groups", "R  Upgrade", "M  Sound", "Q  Quit" };
            for (row = 0; row < MARS_LIST_ROWS; ++row)
                mono_text(x, (short)(MARS_MENU_Y + row * MARS_MENU_ROW_H), row < 12 ? orders[row] : "", MARS_LIST_WIDTH, (unsigned char)(row == 0));
        }
        y = (short)(MARS_MENU_END + 2);
        if (mars_sides[0].queue.type != MARS_NONE) mono_label(x, y, "Building ETA ", mars_sides[0].queue.left / 10, (unsigned char)MARS_LIST_WIDTH, 0);
        else mono_text(x, y, "Production idle", MARS_LIST_WIDTH, 0);
    }
    mars_radar(MARS_RADAR_X, MARS_RADAR_Y, MARS_RADAR_SPAN);
}

/* ---- Survey map and story screens ---------------------------------------------------------------------------- */

static void mars_overview_draw(void)
{
    unsigned char x, y;
    short left = (short)((MONO_W - MARS_SIZE * MARS_SURVEY_SCALE) / 2), top = 20;
    for (y = 0; y < mars_size; ++y)
        for (x = 0; x < mars_size; ++x) mars_kind_draw((short)(left + x * MARS_SURVEY_SCALE), (short)(top + y * MARS_SURVEY_SCALE), mars_kind(x, y), MARS_SURVEY_SCALE);
    mono_frame((short)(left + mars_cursor_x * MARS_SURVEY_SCALE - 1), (short)(top + mars_cursor_y * MARS_SURVEY_SCALE - 1), MARS_SURVEY_SCALE + 2, MARS_SURVEY_SCALE + 2, MONO_XOR);
    mono_frame((short)(left - 3), (short)(top - 3), MARS_SIZE * MARS_SURVEY_SCALE + 6, MARS_SIZE * MARS_SURVEY_SCALE + 6, MONO_SET);
    mono_text(8, 4, "SURVEY MAP", 0, 1);
    mono_text(8, (short)(top + MARS_SIZE * MARS_SURVEY_SCALE + 8), "Dot: ground  Block: rock  X: ferrite  Solid: own  Ring: foe  V: back", 0, 0);
}

static void mars_briefing(const char *const *lines)
{
    unsigned char i = 0;
    short y = 96;
    mono_clear();
    mono_frame(16, 12, (short)(MONO_W - 32), 60, MONO_SET);
    mono_frame(18, 14, (short)(MONO_W - 36), 56, MONO_SET);
    mono_blit16(32, 28, mars_pixels[MARS_ART_HEADING_EAGLE]);
    mono_text(64, 26, "M A R S   C O N Q U E S T", 0, 0);
    mono_text(64, 44, MARS_CAPTION, 0, 0);
    while (lines[i][0] && y < MONO_H - 30) { mono_text(32, y, lines[i++], 0, 0); y = (short)(y + 12); }
    mono_text(32, (short)(MONO_H - 20), "ENTER continue     Q quit", 0, 1);
    retro_gfx_present();
}
