/* Graphics backend of the portable game layer for the Sega Master System and Game Gear (Z88DK, SMSlib).
 *
 * The Master System shows the 256 x 192 frame as it is: 32 x 24 tiles. The Game Gear shows the middle 160 x 144 pixels of
 * the same picture, so there the logical screen is 20 x 18 tiles and a game places its board and text inside it.
 *
 * Tiles are real 4-bit tiles in video memory, so each pixel keeps its own logical colour; the 16 logical colours are the
 * 16 palette entries of both the background and the sprites (sega_palette.h, made from the project's palette). Colour 0
 * is clear in a sprite. Sprites are hardware sprites (at most 8 on a scan line; their order rotates so that extra ones
 * flicker instead of vanishing). Drawing goes to a copy of the name table in RAM; present() writes the changed rows.
 *
 * Video memory: tiles 0..255 the game's, 256..271 solid colours, 272..335 the white font (ASCII 32..95; lower case is
 * shown as upper case), 336..447 characters and frame pieces in other colours, made when they are first used. */
#include <string.h>
#include "retro_gfx.h"
#include "retro_sega.h"
#include "sega_palette.h"
#include "retro_hgr_font.h"

#ifndef RETRO_SEGA_KEY_LEFT
#define RETRO_SEGA_KEY_LEFT 'a'
#endif
#ifndef RETRO_SEGA_KEY_RIGHT
#define RETRO_SEGA_KEY_RIGHT 'd'
#endif
#ifndef RETRO_SEGA_KEY_UP
#define RETRO_SEGA_KEY_UP 'w'
#endif
#ifndef RETRO_SEGA_KEY_DOWN
#define RETRO_SEGA_KEY_DOWN 's'
#endif
#ifndef RETRO_SEGA_KEY_1
#define RETRO_SEGA_KEY_1 ' ' /* button 1 */
#endif
#ifndef RETRO_SEGA_KEY_2
#define RETRO_SEGA_KEY_2 'e' /* button 2 */
#endif
#ifndef RETRO_SEGA_KEY_START
#define RETRO_SEGA_KEY_START 'p' /* Pause (Master System) or Start (Game Gear) */
#endif
#ifndef RETRO_SEGA_KEY_1_START
#define RETRO_SEGA_KEY_1_START 'r' /* Start while button 1 is held */
#endif
#ifndef RETRO_SEGA_KEY_2_START
#define RETRO_SEGA_KEY_2_START RETRO_SEGA_KEY_START /* Start while button 2 is held */
#endif
#ifndef RETRO_SEGA_KEY_STOP
#define RETRO_SEGA_KEY_STOP 0 /* sent when the direction pad is released */
#endif

#ifdef __GAMEGEAR__
#define SEGA_COLS 20
#define SEGA_ROWS 18
#define COL_OFFSET 6
#define ROW_OFFSET 3
#else
#define SEGA_COLS 32
#define SEGA_ROWS 24
#define COL_OFFSET 0
#define ROW_OFFSET 0
#endif

#define GAME_TILES 256
#define SOLID_TILE 256
#define BLANK_TILE 256
#define FONT_TILE  272
#define CACHE_TILE 336
#define CACHE_SIZE 112
#define FRAME_CODE 64   /* glyph codes 64..69 are the frame pieces */
#define DIRTY 0x8000u   /* the name table ignores the top three bits */

static unsigned short names[24][32];
static unsigned char row_dirty[24];
static unsigned char cache_code[CACHE_SIZE], cache_color[CACHE_SIZE];
static unsigned char cache_used;
static unsigned char pattern[32];
static unsigned char display_on;

typedef struct SegaSprite { short x, y; unsigned char id, w, h; } SegaSprite;
static SegaSprite sprites[RETRO_GFX_MAX_SPRITES];
static unsigned char rotation;
static unsigned char pad_before;
static unsigned char held_frames;
static unsigned char events[8], event_count;

static const unsigned char reverse4[16] = {0, 8, 4, 12, 2, 10, 6, 14, 1, 9, 5, 13, 3, 11, 7, 15};

/* Frame pieces: top, bottom, left, right edges, then the two diagonals' corners (bit 7 = leftmost pixel). */
static const unsigned char frame_rows[6][8] = {
    {0xFF, 0, 0, 0, 0, 0, 0, 0}, {0, 0, 0, 0, 0, 0, 0, 0xFF},
    {0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80}, {1, 1, 1, 1, 1, 1, 1, 1},
    {0xFF, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80}, {1, 1, 1, 1, 1, 1, 1, 0xFF}};

static void screen_off(void)
{
    if (!display_on) return;
    SMS_waitForVBlank();
    SMS_displayOff();
    display_on = 0;
}

/* Builds the tile of a font character or frame piece in one colour and copies it to video memory. */
static void glyph_tile(unsigned short slot, unsigned char code, unsigned char color)
{
    unsigned char row, bits;
    unsigned char *out = pattern;
    for (row = 0; row < 8; ++row) {
        if (code >= FRAME_CODE) {
            bits = frame_rows[code - FRAME_CODE][row];
        } else {
            /* The font has the leftmost pixel in bit 0; the video processor wants it in bit 7. */
            bits = font[(unsigned int)code * 8 + row];
            bits = (unsigned char)((reverse4[bits & 15] << 4) | reverse4[bits >> 4]);
        }
        *out++ = (color & 1) ? bits : 0;
        *out++ = (color & 2) ? bits : 0;
        *out++ = (color & 4) ? bits : 0;
        *out++ = (color & 8) ? bits : 0;
    }
    SMS_loadTiles(pattern, slot, 32);
}

/* The tile that shows a character or frame piece in a colour. When the cache is full it is shown in white. */
static unsigned short glyph(unsigned char code, unsigned char color)
{
    unsigned char i;
    color &= 15;
    if (!color || !code) return BLANK_TILE;
    if (color == RETRO_WHITE && code < FRAME_CODE) return (unsigned short)(FONT_TILE + code);
    for (i = 0; i < cache_used; ++i)
        if (cache_code[i] == code && cache_color[i] == color) return (unsigned short)(CACHE_TILE + i);
    if (cache_used == CACHE_SIZE) return code < FRAME_CODE ? (unsigned short)(FONT_TILE + code) : BLANK_TILE;
    cache_code[cache_used] = code;
    cache_color[cache_used] = color;
    glyph_tile((unsigned short)(CACHE_TILE + cache_used), code, color);
    return (unsigned short)(CACHE_TILE + cache_used++);
}

/* A cell of the logical screen. */
static void cell(unsigned char col, unsigned char row, unsigned short tile)
{
    unsigned short *at;
    if (col >= SEGA_COLS || row >= SEGA_ROWS) return;
#if ROW_OFFSET
    row += ROW_OFFSET; /* not for 0: sccz80 then stores a stray byte in row */
#endif
    at = &names[row][col + COL_OFFSET];
    if ((*at & 0x1FF) == tile) return;
    *at = tile | DIRTY;
    row_dirty[row] = 1;
}

static void flush(void)
{
    unsigned char row, col, placed;
    unsigned short *at;
    for (row = 0; row < 24; ++row) {
        if (!row_dirty[row]) continue;
        row_dirty[row] = 0;
        at = names[row];
        placed = 0;
        for (col = 0; col < 32; ++col, ++at) {
            if (!(*at & DIRTY)) { placed = 0; continue; }
            *at &= 0x1FF;
            if (!placed) SMS_setNextTileatXY(col, row);
            SMS_setTile(*at);
            placed = 1;
        }
    }
}

static void load_palettes(void)
{
    unsigned char i;
#ifdef __GAMEGEAR__
    /* The Game Gear's colour memory holds 32 entries of 12 bits: background first, then sprites. */
    __asm__("di");
    outp(0xBF, 0);
    outp(0xBF, 0xC0);
    for (i = 0; i < 32; ++i) {
        outp(0xBE, sega_game_palette[i & 15] & 0xFF);
        outp(0xBE, sega_game_palette[i & 15] >> 8);
    }
    __asm__("ei");
#else
    for (i = 0; i < 16; ++i) {
        SMS_setBGPaletteColor(i, sega_game_palette[i]);
        SMS_setSpritePaletteColor(i, sega_game_palette[i]);
    }
#endif
}

int retro_gfx_open(const char *title)
{
    unsigned char i;
    (void)title;
    SMS_VDPturnOnFeature(VDPFEATURE_FRAMEIRQ);
    display_on = 1;
    screen_off();
    load_palettes();
    SMS_setBackdropColor(0);
    SMS_useFirstHalfTilesforSprites(1);
    SMS_setSpriteMode(SPRITEMODE_NORMAL);
    SMS_VRAMmemset(0, 0, 0x3800);
    for (i = 0; i < 16; ++i) {
        memset(pattern, 0, 32);
        {
            unsigned char row;
            for (row = 0; row < 32; ++row) if (i & (1 << (row & 3))) pattern[row] = 0xFF;
        }
        SMS_loadTiles(pattern, SOLID_TILE + i, 32);
    }
    for (i = 0; i < 64; ++i) glyph_tile((unsigned short)(FONT_TILE + i), i, RETRO_WHITE);
    /* Every cell of the whole name table starts blank (tile 256), including the rows that are never shown. */
    SMS_VRAMmemsetW(0x3800, BLANK_TILE, 0x700);
    {
        unsigned short *at = &names[0][0];
        unsigned short n;
        for (n = 0; n < 24 * 32; ++n) *at++ = BLANK_TILE;
    }
    memset(row_dirty, 0, sizeof row_dirty);
    cache_used = 0;
    memset(sprites, 0, sizeof sprites);
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i) sprites[i].id = 255;
    SMS_initSprites();
    SMS_finalizeSprites();
    SMS_copySpritestoSAT();
    SEGA_PSG(0x9F);
    SEGA_PSG(0xBF);
    SEGA_PSG(0xDF);
    SEGA_PSG(0xFF);
    return 0; /* the first present() turns the display on */
}

void retro_gfx_close(void)
{
    retro_gfx_present();
    SEGA_PSG(0x9F);
    SEGA_PSG(0xBF);
    SEGA_PSG(0xFF);
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    memset(info, 0, sizeof *info);
    info->native_width = SEGA_COLS * 8;
    info->native_height = SEGA_ROWS * 8;
    info->colors = 16;
    info->scale = 1;
    info->hardware_sprites = 1;
    info->pixel_aspect_x100 = 100;
}

void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64])
{
    unsigned char x, y, colour, bit, p0, p1, p2, p3;
    unsigned char *out = pattern;
    for (y = 0; y < 8; ++y) {
        p0 = p1 = p2 = p3 = 0;
        bit = 0x80;
        for (x = 0; x < 8; ++x) {
            colour = *pixels++;
            if (colour != RETRO_TRANSPARENT) {
                if (colour & 1) p0 |= bit;
                if (colour & 2) p1 |= bit;
                if (colour & 4) p2 |= bit;
                if (colour & 8) p3 |= bit;
            }
            bit >>= 1;
        }
        *out++ = p0;
        *out++ = p1;
        *out++ = p2;
        *out++ = p3;
    }
    screen_off(); /* video memory is only fast enough for a copy while nothing is shown */
    SMS_loadTiles(pattern, id, 32);
}

void retro_gfx_clear(unsigned char color)
{
    unsigned char col, row;
    unsigned short value = color ? (unsigned short)(SOLID_TILE + (color & 15)) : BLANK_TILE;
    for (row = 0; row < SEGA_ROWS; ++row)
        for (col = 0; col < SEGA_COLS; ++col) cell(col, row, value);
    /* Nothing on the screen uses a cached character any more. Kept unless the cache is nearly full, so that a game that
     * clears and redraws every frame does not build its characters again each time. */
    if (cache_used > CACHE_SIZE - 32) cache_used = 0;
    for (col = 0; col < RETRO_GFX_MAX_SPRITES; ++col) sprites[col].id = 255;
}

void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    cell(col, row, id);
}

/* Fills and frames work on whole cells: a cell is painted when its centre lies inside the rectangle. */
void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    short col, row, col0 = (short)((x + 3) >> 3), col1 = (short)((x + w + 3) >> 3);
    short row0 = (short)((y + 3) >> 3), row1 = (short)((y + h + 3) >> 3);
    unsigned short tile = color ? (unsigned short)(SOLID_TILE + (color & 15)) : BLANK_TILE;
    for (row = row0; row < row1; ++row) {
        if (row < 0 || row >= SEGA_ROWS) continue;
        for (col = col0; col < col1; ++col)
            if (col >= 0 && col < SEGA_COLS) cell((unsigned char)col, (unsigned char)row, tile);
    }
}

void retro_gfx_frame(short x, short y, short w, short h, unsigned char color)
{
    short col0 = (short)(x >> 3), col1 = (short)((x + w - 1) >> 3), row0 = (short)(y >> 3), row1 = (short)((y + h - 1) >> 3);
    short col, row;
    unsigned short top = glyph(FRAME_CODE, color), bottom = glyph(FRAME_CODE + 1, color);
    unsigned short left = glyph(FRAME_CODE + 2, color), right = glyph(FRAME_CODE + 3, color);
    for (col = col0; col <= col1; ++col) {
        cell((unsigned char)col, (unsigned char)row0, top);
        cell((unsigned char)col, (unsigned char)row1, bottom);
    }
    for (row = (short)(row0 + 1); row < row1; ++row) {
        cell((unsigned char)col0, (unsigned char)row, left);
        cell((unsigned char)col1, (unsigned char)row, right);
    }
}

void retro_gfx_line(short x1, short y1, short x2, short y2, unsigned char color)
{
    /* There is no bitmap: only level and upright lines are drawn, as cell edges. */
    if (y1 == y2) {
        for (; x1 <= x2; x1 += 8)
            cell((unsigned char)(x1 >> 3), (unsigned char)(y1 >> 3), glyph(FRAME_CODE, color));
    } else if (x1 == x2) {
        for (; y1 <= y2; y1 += 8)
            cell((unsigned char)(x1 >> 3), (unsigned char)(y1 >> 3), glyph(FRAME_CODE + 2, color));
    }
}

/* Text is redrawn every frame by most games, so characters that are already there are skipped quickly. */
void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    unsigned char code, i;
    unsigned short shown;
    if (row >= SEGA_ROWS) return;
    color &= 15;
    for (; *text && col < SEGA_COLS; ++text, ++col) {
        code = (unsigned char)*text;
        if (code >= 'a' && code <= 'z') code -= 32;
        if (code < 32 || code > 95) code = '?';
        code -= 32;
        shown = (unsigned short)(names[row + ROW_OFFSET][col + COL_OFFSET] & 0x1FF);
        if (color == RETRO_WHITE) {
            if (shown == FONT_TILE + code) continue;
        } else if (shown >= CACHE_TILE) {
            i = (unsigned char)(shown - CACHE_TILE);
            if (cache_code[i] == code && cache_color[i] == color) continue;
        }
        cell(col, row, glyph(code, color));
    }
}

#ifdef __GAMEGEAR__
/* A message the program makes at run time on the narrow screen: broken at spaces over up to `rows` rows, each row
 * blank to the right edge. */
void retro_sega_wrap(unsigned char col, unsigned char row, unsigned char color, const char *text, unsigned char rows)
{
    char line[SEGA_COLS + 1];
    unsigned char width = (unsigned char)(SEGA_COLS - col), n, cut;
    for (; rows; --rows, ++row) {
        while (*text == ' ') ++text;
        for (n = 0; n < width && text[n]; ++n) line[n] = text[n];
        cut = n;
        if (text[n] && text[n] != ' ') {
            while (cut && text[cut] != ' ') --cut;
            if (!cut) cut = n;
        }
        text += cut;
        for (n = cut; n < width; ++n) line[n] = ' ';
        line[width] = 0;
        retro_gfx_text(col, row, color, line);
    }
}
#endif

void retro_gfx_sprite_ex(unsigned char slot, short x, short y, unsigned char id, unsigned char w_tiles, unsigned char h_tiles)
{
    SegaSprite *sprite;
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

static void build_sprites(void)
{
    unsigned char i, slot, column, row, id;
    short px, py;
    SegaSprite *sprite;
    SMS_initSprites();
    rotation = (unsigned char)((rotation + 5) % RETRO_GFX_MAX_SPRITES);
    slot = rotation;
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i) {
        sprite = &sprites[slot];
        if (++slot == RETRO_GFX_MAX_SPRITES) slot = 0;
        id = sprite->id;
        if (id == 255) continue;
        py = sprite->y;
        for (row = 0; row < sprite->h; ++row, py += 8) {
            px = sprite->x;
            for (column = 0; column < sprite->w; ++column, ++id, px += 8) {
                if (px < 0 || px > SEGA_COLS * 8 - 8 || py < 0 || py > SEGA_ROWS * 8 - 8) continue;
                SMS_addSprite((unsigned char)(px + COL_OFFSET * 8), (unsigned char)(py + ROW_OFFSET * 8), id);
            }
        }
    }
    SMS_finalizeSprites();
}

static void push_key(unsigned char key)
{
    if (key && event_count < sizeof events) events[event_count++] = key;
}

/* The pad as key events: the game reads the same characters as on a keyboard. Start with a button held is that
 * button's second command (the pad has no Select button). */
static void read_pad(void)
{
    unsigned char pad = sega_pad(), pressed = (unsigned char)(pad & ~pad_before), released = (unsigned char)(pad_before & ~pad);
    const unsigned char directions = SEGA_UP | SEGA_DOWN | SEGA_LEFT | SEGA_RIGHT;
#ifdef RETRO_SEGA_ON_RELEASE
    /* A game whose Start commands must not also act: the buttons act when let go, unless Start used them. */
    static unsigned char shifted;
#endif
    pad_before = pad;
    /* A direction that stays down repeats, as a held key does on a keyboard. */
    if (!(pad & directions) || (pressed & directions)) held_frames = 0;
    else if (++held_frames >= 20) {
        held_frames = 14;
        pressed |= (unsigned char)(pad & directions);
    }
    if (released & directions) {
        /* A direction that is still held takes over; with none left the game is told to stop. */
        if (pad & SEGA_LEFT) push_key(RETRO_SEGA_KEY_LEFT);
        else if (pad & SEGA_RIGHT) push_key(RETRO_SEGA_KEY_RIGHT);
        else if (pad & SEGA_UP) push_key(RETRO_SEGA_KEY_UP);
        else if (pad & SEGA_DOWN) push_key(RETRO_SEGA_KEY_DOWN);
        else push_key(RETRO_SEGA_KEY_STOP);
    }
    if (pressed & SEGA_LEFT) push_key(RETRO_SEGA_KEY_LEFT);
    if (pressed & SEGA_RIGHT) push_key(RETRO_SEGA_KEY_RIGHT);
    if (pressed & SEGA_UP) push_key(RETRO_SEGA_KEY_UP);
    if (pressed & SEGA_DOWN) push_key(RETRO_SEGA_KEY_DOWN);
#ifndef RETRO_SEGA_ON_RELEASE
    if (pressed & SEGA_1) push_key(RETRO_SEGA_KEY_1);
    if (pressed & SEGA_2) push_key(RETRO_SEGA_KEY_2);
#endif
    if (sega_start()) {
        if (pad & SEGA_1) push_key(RETRO_SEGA_KEY_1_START);
        else if (pad & SEGA_2) push_key(RETRO_SEGA_KEY_2_START);
        else push_key(RETRO_SEGA_KEY_START);
#ifdef RETRO_SEGA_ON_RELEASE
        shifted |= (unsigned char)(pad & (SEGA_1 | SEGA_2));
#endif
    }
#ifdef RETRO_SEGA_ON_RELEASE
    if (released & SEGA_1 & ~shifted) push_key(RETRO_SEGA_KEY_1);
    if (released & SEGA_2 & ~shifted) push_key(RETRO_SEGA_KEY_2);
    shifted &= pad;
#endif
}

void retro_gfx_present(void)
{
    build_sprites();
    SMS_waitForVBlank();
    SMS_copySpritestoSAT();
    flush();
    if (!display_on) {
        SMS_displayOn();
        display_on = 1;
    }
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

/* ---- sound: the SN76489. Voice 0 is tone channel 1 (the tune), voice 1 channel 2 (effects); noise sounds use the
 * noise channel. */

#ifndef RETRO_NO_SOUND
/* Periods of MIDI notes 48..59 (C3..B3) from the 3.58 MHz clock; each octave up halves them. The ten-bit divider ends
 * at 1023, so notes below A2 sound an octave higher. */
static const unsigned int periods[12] = {855, 807, 762, 719, 679, 641, 605, 571, 539, 508, 480, 453};
static unsigned char noise_voice = 255;
#endif

void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
#ifdef RETRO_NO_SOUND
    (void)voice; (void)note; (void)noise;
#else
    unsigned char latch, octave = 0;
    unsigned int period;
    voice &= 1;
    latch = voice ? 0xA0 : 0x80;
    if (noise_voice == voice) { SEGA_PSG(0xFF); noise_voice = 255; }
    if (!note) { SEGA_PSG(latch | 0x1F); return; }
    if (noise) {
        SEGA_PSG(latch | 0x1F);
        noise_voice = voice;
        SEGA_PSG(0xE4 | ((note >> 4) % 3)); /* white noise at one of three rates */
        SEGA_PSG(0xF3);
        return;
    }
    while (note < 48) note += 12;
    note -= 48;
    while (note >= 12) { note -= 12; ++octave; }
    period = periods[note] >> octave;
    while (period > 1023) period >>= 1;
    SEGA_PSG(latch | (period & 15));
    SEGA_PSG((period >> 4) & 0x3F);
    SEGA_PSG(latch | 0x10 | (voice ? 2 : 4)); /* attenuation: the tune a little softer than the effects */
#endif
}

void retro_gfx_beep(void)
{
    unsigned char i;
    retro_gfx_tone(1, 72, 0);
    for (i = 0; i < 6; ++i) SMS_waitForVBlank();
    retro_gfx_tone(1, 0, 0);
}
