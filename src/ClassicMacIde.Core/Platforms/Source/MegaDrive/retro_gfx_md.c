/* Graphics backend of the portable game layer for the Sega Mega Drive / Genesis (m68k GCC).
 *
 * The 256 x 192 frame is centred on the 320 x 224 screen (320 x 240 on PAL consoles, built with MD_PAL) of the VDP's
 * plane A. Tiles are VDP patterns, sprites are hardware sprites (80 on screen, 20 on a line). The 16 logical colours are
 * palette line 0, taken from md.cmdata (md_palette.h). Colour 0 is see-through on a sprite, so black sprite pixels use a
 * colour slot that the tile does not need, from a copy of the palette in lines 1..3 with black there.
 *
 * Video memory (in patterns of 32 bytes): 0..255 game tiles, 256..511 their sprite copies, 512..527 solid colours,
 * 528..623 frame pieces, 624..1535 text glyphs, made when a colour and character are first used. Plane A is at 0xC000,
 * plane B (kept blank) at 0xE000, the sprite table at 0xF000 and the scroll table at 0xFC00.
 *
 * Name table and sprite table are kept in RAM and copied to the VDP in the vertical blank by retro_gfx_present(). */
#include <string.h>
#include "retro_gfx.h"
#include "retro_md.h"
#include "md_palette.h"
#include "retro_hgr_font.h"

#ifndef RETRO_MD_KEY_LEFT
#define RETRO_MD_KEY_LEFT 'a'
#endif
#ifndef RETRO_MD_KEY_RIGHT
#define RETRO_MD_KEY_RIGHT 'd'
#endif
#ifndef RETRO_MD_KEY_UP
#define RETRO_MD_KEY_UP 'w'
#endif
#ifndef RETRO_MD_KEY_DOWN
#define RETRO_MD_KEY_DOWN 's'
#endif
#ifndef RETRO_MD_KEY_A
#define RETRO_MD_KEY_A ' '
#endif
#ifndef RETRO_MD_KEY_B
#define RETRO_MD_KEY_B 'e'
#endif
#ifndef RETRO_MD_KEY_C
#define RETRO_MD_KEY_C 'r'
#endif
#ifndef RETRO_MD_KEY_START
#define RETRO_MD_KEY_START 'p'
#endif
#ifndef RETRO_MD_KEY_STOP
#define RETRO_MD_KEY_STOP 0 /* sent when the direction pad is released */
#endif

#ifdef MD_PAL
#define SCREEN_ROWS 30
#else
#define SCREEN_ROWS 28
#endif
#define OFFSET_X 4
#define OFFSET_Y ((SCREEN_ROWS - RETRO_GFX_ROWS) / 2)

#define SPRITE_COPY 256
#define SOLID_TILE  512
#define FRAME_TILE  528
#define GLYPH_TILE  624
#define GLYPH_END   1536
#define SPRITES     80

static unsigned short plane[SCREEN_ROWS * 40];
static unsigned long dirty;                 /* one bit per row of plane */
static unsigned char sprite_line[256];      /* palette line of each sprite copy */
static unsigned short glyph_tile[16][95];
static unsigned short glyphs_used;

typedef struct MdSprite { short x, y; unsigned char id, w, h; } MdSprite;
static MdSprite sprites[RETRO_GFX_MAX_SPRITES];
static unsigned short sprite_table[SPRITES * 4];
static unsigned short sprite_words;
static unsigned char pad_before;
static unsigned char held_frames;
static unsigned char events[8], event_count;

/* The colour slot of palette line 1, 2 and 3 that holds black. */
static const unsigned char black_slot[4] = {0, 11, 15, 4};

static void vdp_register(unsigned char number, unsigned char value)
{
    MD_VDP_CTRL = (unsigned short)(0x8000 | (number << 8) | value);
}

static void vram_address(unsigned short address)
{
    MD_VDP_CTRL32 = 0x40000000UL | ((unsigned long)(address & 0x3FFF) << 16) | (address >> 14);
}

static void load_tile(unsigned short tile, const unsigned long rows[8])
{
    unsigned char y;
    vram_address((unsigned short)(tile * 32));
    for (y = 0; y < 8; ++y) {
        MD_VDP_DATA = (unsigned short)(rows[y] >> 16);
        MD_VDP_DATA = (unsigned short)rows[y];
    }
}

static void put(short col, short row, unsigned short entry)
{
    unsigned short at;
    if (col < 0 || col >= RETRO_GFX_COLS || row < 0 || row >= RETRO_GFX_ROWS) return;
    row += OFFSET_Y;
    at = (unsigned short)(row * 40 + col + OFFSET_X);
    if (plane[at] == entry) return;
    plane[at] = entry;
    dirty |= 1UL << row;
}

/* A frame piece of one colour: 0 top, 1 bottom, 2 left, 3 right. */
static unsigned short frame_piece(unsigned char piece, unsigned char color)
{
    return (unsigned short)(FRAME_TILE + (color & 15) * 6 + piece);
}

int retro_gfx_open(const char *title)
{
    static const unsigned char setup[19] = {
        0x04, 0x04, 0x30, 0x00, 0x07, 0x78, 0x00, 0x00, 0x00, 0x00, 0xFF, 0x00, 0x81, 0x3F, 0x00, 0x02, 0x01, 0x00, 0x00};
    unsigned long rows[8], ink;
    unsigned short i, n;
    unsigned char line, x, y;
    (void)title;
    for (i = 0; i < sizeof setup; ++i) vdp_register((unsigned char)i, setup[i]); /* display off while loading */
    vram_address(0);
    for (n = 0; n < 0x8000; ++n) MD_VDP_DATA = 0;
    /* Palette line 0 are the game colours; lines 1..3 the same with black in one slot. */
    MD_VDP_CTRL32 = 0xC0000000UL;
    for (line = 0; line < 4; ++line)
        for (i = 0; i < 16; ++i) MD_VDP_DATA = (line && i == black_slot[line]) || !i ? md_palette[0] : md_palette[i];
    MD_VDP_CTRL32 = 0x40000010UL;
    MD_VDP_DATA = 0;
    MD_VDP_DATA = 0;
    for (i = 0; i < 16; ++i) {
        for (y = 0; y < 8; ++y) rows[y] = 0x11111111UL * i;
        load_tile((unsigned short)(SOLID_TILE + i), rows);
        ink = 0x11111111UL * i;
        for (x = 0; x < 6; ++x) {
            for (y = 0; y < 8; ++y) {
                unsigned long pixels = 0;
                if ((x == 0 && y == 0) || (x == 1 && y == 7) || (x == 4 && y == 0) || (x == 5 && y == 7)) pixels = ink;
                if (x == 2 || x == 4) pixels |= ink & 0xF0000000UL;
                if (x == 3 || x == 5) pixels |= ink & 0x0000000FUL;
                rows[y] = pixels;
            }
            load_tile(frame_piece(x, (unsigned char)i), rows);
        }
    }
    /* Plane B stays black: every cell shows the empty tile. */
    vram_address(0xE000);
    for (n = 0; n < 64 * 32; ++n) MD_VDP_DATA = SOLID_TILE;
    memset(glyph_tile, 0, sizeof glyph_tile);
    glyphs_used = 0;
    memset(sprite_line, 0, sizeof sprite_line);
    retro_gfx_clear(RETRO_BLACK);
    dirty = 0xFFFFFFFFUL;
    sprite_table[0] = 0;
    sprite_table[1] = 0;
    sprite_words = 4;
    MD_PSG = 0x9F;
    MD_PSG = 0xBF;
    MD_PSG = 0xDF;
    MD_PSG = 0xFF;
#ifdef MD_PAL
    vdp_register(1, 0x4C); /* display on, 30 rows */
#else
    vdp_register(1, 0x44);
#endif
    return 0;
}

void retro_gfx_close(void)
{
    retro_gfx_present();
    MD_PSG = 0x9F;
    MD_PSG = 0xBF;
    MD_PSG = 0xDF;
    MD_PSG = 0xFF;
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    memset(info, 0, sizeof *info);
    info->native_width = RETRO_GFX_WIDTH;
    info->native_height = RETRO_GFX_HEIGHT;
    info->colors = 16;
    info->scale = 1;
    info->hardware_sprites = 1;
}

void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64])
{
    unsigned long back[8], front[8];
    unsigned short used = 0;
    unsigned char x, y, colour, line, black;
    const unsigned char *pixel = pixels;
    for (x = 0; x < 64; ++x)
        if (pixels[x] != RETRO_TRANSPARENT) used |= (unsigned short)(1U << (pixels[x] & 15));
    for (line = 1; line < 4 && (used & (1U << black_slot[line])); ++line) {}
    if (line == 4 || !(used & 1)) line = 0;
    black = line ? black_slot[line] : RETRO_DARK_GREY;
    for (y = 0; y < 8; ++y) {
        unsigned long b = 0, f = 0;
        for (x = 0; x < 8; ++x) {
            colour = *pixel++;
            b <<= 4;
            f <<= 4;
            if (colour == RETRO_TRANSPARENT) continue;
            colour &= 15;
            b |= colour;
            f |= colour ? colour : black;
        }
        back[y] = b;
        front[y] = f;
    }
    sprite_line[id] = line;
    load_tile(id, back);
    load_tile((unsigned short)(SPRITE_COPY + id), front);
}

void retro_gfx_clear(unsigned char color)
{
    unsigned short i;
    for (i = 0; i < SCREEN_ROWS * 40; ++i) plane[i] = SOLID_TILE;
    if (color & 15) {
        unsigned char col, row;
        for (row = 0; row < RETRO_GFX_ROWS; ++row)
            for (col = 0; col < RETRO_GFX_COLS; ++col)
                plane[(row + OFFSET_Y) * 40 + col + OFFSET_X] = (unsigned short)(SOLID_TILE + (color & 15));
    }
    dirty = 0xFFFFFFFFUL;
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i) sprites[i].id = 255;
}

void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    put(col, row, id);
}

/* Fills and frames work on whole cells: a cell is painted when its centre lies inside the rectangle. */
void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    short col, row, col0 = (short)((x + 3) >> 3), col1 = (short)((x + w + 3) >> 3);
    short row0 = (short)((y + 3) >> 3), row1 = (short)((y + h + 3) >> 3);
    for (row = row0; row < row1; ++row)
        for (col = col0; col < col1; ++col) put(col, row, (unsigned short)(SOLID_TILE + (color & 15)));
}

void retro_gfx_frame(short x, short y, short w, short h, unsigned char color)
{
    short col0 = (short)(x >> 3), col1 = (short)((x + w - 1) >> 3), row0 = (short)(y >> 3), row1 = (short)((y + h - 1) >> 3);
    short col, row;
    for (col = col0; col <= col1; ++col) {
        put(col, row0, frame_piece(0, color));
        put(col, row1, frame_piece(1, color));
    }
    for (row = (short)(row0 + 1); row < row1; ++row) {
        put(col0, row, frame_piece(2, color));
        put(col1, row, frame_piece(3, color));
    }
}

void retro_gfx_line(short x1, short y1, short x2, short y2, unsigned char color)
{
    /* Only level and upright lines are drawn, as cell edges. */
    if (y1 == y2) {
        for (; x1 <= x2; x1 += 8) put((short)(x1 >> 3), (short)(y1 >> 3), frame_piece(0, color));
    } else if (x1 == x2) {
        for (; y1 <= y2; y1 += 8) put((short)(x1 >> 3), (short)(y1 >> 3), frame_piece(2, color));
    }
}

static unsigned short glyph(unsigned char code, unsigned char color)
{
    unsigned long rows[8];
    unsigned short *slot;
    unsigned char x, y, bits;
    if (code == ' ' || !color) return SOLID_TILE;
    if (code < 32 || code > 126) code = '?';
    slot = &glyph_tile[color][code - 32];
    if (*slot) return *slot;
    if (glyphs_used >= GLYPH_END - GLYPH_TILE) return glyph_tile[RETRO_WHITE][code - 32];
    for (y = 0; y < 8; ++y) {
        unsigned long pixels = 0;
        bits = font[(code - 32) * 8 + y]; /* the leftmost pixel is in bit 0 */
        for (x = 0; x < 8; ++x) pixels = (pixels << 4) | ((bits >> x) & 1 ? color : 0);
        rows[y] = pixels;
    }
    *slot = (unsigned short)(GLYPH_TILE + glyphs_used++);
    load_tile(*slot, rows);
    return *slot;
}

void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    for (; *text && col < RETRO_GFX_COLS; ++text, ++col) put(col, row, glyph((unsigned char)*text, (unsigned char)(color & 15)));
}

void retro_gfx_sprite_ex(unsigned char slot, short x, short y, unsigned char id, unsigned char w_tiles, unsigned char h_tiles)
{
    MdSprite *sprite;
    if (slot >= RETRO_GFX_MAX_SPRITES) return;
    sprite = &sprites[slot];
    sprite->x = x;
    sprite->y = y;
    sprite->id = id;
    sprite->w = w_tiles;
    sprite->h = h_tiles;
}

void retro_gfx_sprite(unsigned char slot, short x, short y, unsigned char id)
{
    retro_gfx_sprite_ex(slot, x, y, id, 1, 1);
}

/* One hardware sprite per 8 x 8 tile; the first in the table is in front, so the highest slot goes first. */
static void build_sprites(void)
{
    short slot, column, row, x, y;
    unsigned short count = 0, id, *out = sprite_table;
    const MdSprite *sprite;
    for (slot = RETRO_GFX_MAX_SPRITES - 1; slot >= 0; --slot) {
        sprite = &sprites[slot];
        if (sprite->id == 255) continue;
        id = sprite->id;
        for (row = 0; row < sprite->h; ++row) {
            y = (short)(sprite->y + row * 8);
            for (column = 0; column < sprite->w; ++column, ++id) {
                x = (short)(sprite->x + column * 8);
                if (x <= -8 || x >= RETRO_GFX_WIDTH || y <= -8 || y >= RETRO_GFX_HEIGHT || id > 255 || count >= SPRITES) continue;
                *out++ = (unsigned short)(y + OFFSET_Y * 8 + 128);
                *out++ = (unsigned short)(count + 1); /* 1 x 1 tiles, link to the next */
                *out++ = (unsigned short)(0x8000 | (sprite_line[id] << 13) | (SPRITE_COPY + id));
                *out++ = (unsigned short)(x + OFFSET_X * 8 + 128);
                ++count;
            }
        }
    }
    if (count) {
        out[-3] &= 0xFF00; /* the last sprite ends the list */
    } else {
        *out++ = 0;
        *out++ = 0;
        *out++ = 0;
        *out++ = 0;
    }
    sprite_words = (unsigned short)(out - sprite_table);
}

static void copy_to_vdp(void)
{
    unsigned short row, col, i;
    const unsigned short *source;
    vram_address(0xF000);
    for (i = 0; i < sprite_words; ++i) MD_VDP_DATA = sprite_table[i];
    for (row = 0; row < SCREEN_ROWS; ++row) {
        if (!(dirty & (1UL << row))) continue;
        vram_address((unsigned short)(0xC000 + row * 128));
        source = plane + row * 40;
        for (col = 0; col < 40; ++col) MD_VDP_DATA = *source++;
    }
    dirty = 0;
}

static void push_key(unsigned char key)
{
    if (key && event_count < sizeof events) events[event_count++] = key;
}

/* The controller as key events: the game reads the same characters as on a keyboard. */
static void read_pad(void)
{
    const unsigned char directions = MD_UP | MD_DOWN | MD_LEFT | MD_RIGHT;
    unsigned char pad = md_pad(), pressed = (unsigned char)(pad & ~pad_before), released = (unsigned char)(pad_before & ~pad);
    pad_before = pad;
    /* A direction that stays down repeats, as a held key does on a keyboard. */
    if (!(pad & directions) || (pressed & directions)) held_frames = 0;
    else if (++held_frames >= 20) {
        held_frames = 14;
        pressed |= (unsigned char)(pad & directions);
    }
    if (released & directions) {
        /* A direction that is still held takes over; with none left the game is told to stop. */
        if (pad & MD_LEFT) push_key(RETRO_MD_KEY_LEFT);
        else if (pad & MD_RIGHT) push_key(RETRO_MD_KEY_RIGHT);
        else if (pad & MD_UP) push_key(RETRO_MD_KEY_UP);
        else if (pad & MD_DOWN) push_key(RETRO_MD_KEY_DOWN);
        else {
            push_key(RETRO_MD_KEY_STOP);
#ifdef RETRO_MD_REHOLD_A
            /* The stop key also lifts the throttle: a button that is still held takes over again. */
            if (pad & MD_A) push_key(RETRO_MD_KEY_A);
#endif
        }
    }
    if (pressed & MD_LEFT) push_key(RETRO_MD_KEY_LEFT);
    if (pressed & MD_RIGHT) push_key(RETRO_MD_KEY_RIGHT);
    if (pressed & MD_UP) push_key(RETRO_MD_KEY_UP);
    if (pressed & MD_DOWN) push_key(RETRO_MD_KEY_DOWN);
#ifdef RETRO_MD_SHIFT_A
    /* A game with more commands than the pad has buttons: C is a shift key for A and B. */
    if (pressed & MD_A) push_key((pad & MD_C) ? RETRO_MD_SHIFT_A : RETRO_MD_KEY_A);
    if (pressed & MD_B) push_key((pad & MD_C) ? RETRO_MD_SHIFT_B : RETRO_MD_KEY_B);
#else
    if (pressed & MD_A) push_key(RETRO_MD_KEY_A);
    if (pressed & MD_B) push_key(RETRO_MD_KEY_B);
    if (pressed & MD_C) push_key(RETRO_MD_KEY_C);
#endif
    if (pressed & MD_START) push_key(RETRO_MD_KEY_START);
}

void retro_gfx_present(void)
{
    build_sprites();
    md_wait();
    copy_to_vdp();
    read_pad();
}

int retro_gfx_poll_key(void)
{
    unsigned char key, i;
    if (!event_count) read_pad();
    if (!event_count) return 0;
    key = events[0];
    --event_count;
    for (i = 0; i < event_count; ++i) events[i] = events[i + 1];
    return key;
}

int retro_gfx_input_key(void)
{
    return retro_gfx_poll_key();
}

/* ---- sound: the SN76489 PSG inside the VDP. Voice 0 is channel 0 (the tune), voice 1 channel 1 (effects); noise sounds
 * use the noise channel. */

#ifndef RETRO_NO_SOUND
/* Dividers of MIDI notes 45..56 (A2..G#3); each octave up halves them. */
static const unsigned short periods[12] = {
#ifdef MD_PAL
    1008, 951, 898, 847, 800, 755, 713, 673, 635, 599, 566, 534
#else
    1017, 960, 906, 855, 807, 762, 719, 679, 641, 605, 571, 539
#endif
};
static unsigned char noise_voice = 255;
#endif

void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
#ifdef RETRO_NO_SOUND
    (void)voice; (void)note; (void)noise;
#else
    unsigned char channel, octave = 0;
    unsigned short period;
    voice &= 1;
    channel = (unsigned char)(voice << 5);
    if (noise_voice == voice) { MD_PSG = 0xFF; noise_voice = 255; }
    if (!note) { MD_PSG = (unsigned char)(0x9F | channel); return; }
    if (noise) {
        MD_PSG = (unsigned char)(0x9F | channel);
        noise_voice = voice;
        MD_PSG = (unsigned char)(0xE4 | (note < 48 ? 2 : note < 72 ? 1 : 0)); /* white noise, three rates */
        MD_PSG = 0xF3;
        return;
    }
    while (note < 45) note += 12;
    note -= 45;
    while (note >= 12) { note -= 12; ++octave; }
    period = (unsigned short)(periods[note] >> octave);
    MD_PSG = (unsigned char)(0x80 | channel | (period & 15));
    MD_PSG = (unsigned char)((period >> 4) & 63);
    MD_PSG = (unsigned char)(0x90 | channel | (voice ? 2 : 4)); /* volume: 0 is loudest */
#endif
}

void retro_gfx_beep(void)
{
    unsigned char i;
    retro_gfx_tone(1, 72, 0);
    for (i = 0; i < 6; ++i) md_wait();
    retro_gfx_tone(1, 0, 0);
}
