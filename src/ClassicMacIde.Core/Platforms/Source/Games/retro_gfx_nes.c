/* Graphics backend of the portable game layer for the Nintendo Entertainment System and Famicom (cc65).
 *
 * The 256 x 192 frame is rows 2..25 of the 32 x 30 name table. Tiles are real CHR tiles (CHR-RAM, filled when the game
 * defines them), sprites are hardware sprites (at most 8 on a scan line; the order rotates so that extra ones flicker
 * instead of vanishing). There are four palettes of black and three colours, chosen per game in nes.cmdata and built
 * into nes_palette.h; a tile uses one of them. The background changes palette only per 16 x 16 block, so the last tile
 * drawn into a block decides its colours.
 *
 * Writes to the screen are queued and copied by the vertical blank handler, NES_QUEUE cells per frame; a change of more
 * than RING cells turns the screen off and writes it whole.
 *
 * CHR layout (pattern table 0, shared by background and sprites): 0..181 game tiles, 182..187 frame pieces,
 * 188..191 solid colours, 192..255 the font (ASCII 32..95; lower case is shown as upper case). */
#include <string.h>
#include "retro_gfx.h"
#include "retro_nes.h"
#include "nes_palette.h"
#include "retro_hgr_font.h"

/* The backend does not recurse, so its locals can live at fixed addresses: much faster on the 6502. */
#pragma static-locals (on)

#ifndef RETRO_NES_KEY_LEFT
#define RETRO_NES_KEY_LEFT 'a'
#endif
#ifndef RETRO_NES_KEY_RIGHT
#define RETRO_NES_KEY_RIGHT 'd'
#endif
#ifndef RETRO_NES_KEY_UP
#define RETRO_NES_KEY_UP 'w'
#endif
#ifndef RETRO_NES_KEY_DOWN
#define RETRO_NES_KEY_DOWN 's'
#endif
#ifndef RETRO_NES_KEY_A
#define RETRO_NES_KEY_A ' '
#endif
#ifndef RETRO_NES_KEY_B
#define RETRO_NES_KEY_B 'e'
#endif
#ifndef RETRO_NES_KEY_START
#define RETRO_NES_KEY_START 'p'
#endif
#ifndef RETRO_NES_KEY_SELECT
#define RETRO_NES_KEY_SELECT 'r'
#endif
#ifndef RETRO_NES_KEY_STOP
#define RETRO_NES_KEY_STOP 0 /* sent when the direction pad is released */
#endif

#define GAME_TILES 182
#define FRAME_TILE 182
#define SOLID_TILE 188
#define FONT_TILE  192
#define ROW_OFFSET 2
#define RING 384
#define BLOCKS 240

static unsigned char screen[1024];      /* the name table and its attribute table as the PPU should have them */
static unsigned short ring[RING];       /* offsets into screen that still have to reach the PPU */
static unsigned short ring_head, ring_count;
static unsigned char repaint;           /* 1 = write the whole screen with rendering off */
static unsigned char tile_info[GAME_TILES]; /* bits 0..1 palette, bit 7 = the tile is all black */
static unsigned char art_block[BLOCKS]; /* a tile with colours was drawn into this 16 x 16 block */

typedef struct NesSprite { short x, y; unsigned char id, w, h; } NesSprite;
static NesSprite sprites[RETRO_GFX_MAX_SPRITES];
static unsigned char rotation;
static unsigned char pad_before;
static unsigned char held_frames;
static unsigned char events[8], event_count;

static const unsigned char reverse4[16] = {0, 8, 4, 12, 2, 10, 6, 14, 1, 9, 5, 13, 3, 11, 7, 15};

static void ppu_address(unsigned int address)
{
    (void)NES_PPUSTATUS;
    NES_PPUADDR = (unsigned char)(address >> 8);
    NES_PPUADDR = (unsigned char)address;
}

static void screen_off(void)
{
    if (!nes_mask) return;
    nes_wait();
    nes_mask = 0;
    NES_PPUMASK = 0;
}

/* Writes everything while the screen is off, then turns it on at the next vertical blank. */
static void screen_on(void)
{
    unsigned int i;
    unsigned char *source = screen;
    ppu_address(0x3F00);
    for (i = 0; i < 32; ++i) NES_PPUDATA = nes_palette[i];
    ppu_address(0x2000);
    for (i = 0; i < 1024; ++i) NES_PPUDATA = *source++;
    ring_head = ring_count = 0;
    repaint = 0;
    nes_queued = 0;
    nes_palette_dirty = 0;
    nes_wait();
    nes_mask = 0x1E; /* background and sprites, including the left column; the handler writes the register */
}

static void put(unsigned short at, unsigned char value)
{
    unsigned short tail;
    if (screen[at] == value) return;
    screen[at] = value;
    if (repaint) return;
    if (ring_count == RING) { repaint = 1; return; }
    tail = (unsigned short)(ring_head + ring_count);
    if (tail >= RING) tail -= RING;
    ring[tail] = at;
    ++ring_count;
}

static void block_palette(unsigned char col, unsigned char row, unsigned char palette, unsigned char art)
{
    unsigned char block = (unsigned char)((row >> 1) * 16 + (col >> 1));
    unsigned char shift = (unsigned char)(((row & 2) << 1) | (col & 2));
    unsigned short at = (unsigned short)(960 + (row >> 2) * 8 + (col >> 2));
    if (art) art_block[block] = 1;
    else if (art_block[block]) return;
    put(at, (unsigned char)((screen[at] & ~(3 << shift)) | (palette << shift)));
}

/* A cell of the logical 32 x 24 screen. */
static void cell(unsigned char col, unsigned char row, unsigned char tile, unsigned char palette, unsigned char art)
{
    if (col >= RETRO_GFX_COLS || row >= RETRO_GFX_ROWS) return;
    row = (unsigned char)(row + ROW_OFFSET);
    put((unsigned short)(row * 32 + col), tile);
    if (palette < 4) block_palette(col, row, palette, art);
}

static void chr_tile(unsigned char id, const unsigned char low[8], const unsigned char high[8])
{
    unsigned char i;
    ppu_address((unsigned int)id * 16);
    for (i = 0; i < 8; ++i) NES_PPUDATA = low[i];
    for (i = 0; i < 8; ++i) NES_PPUDATA = high[i];
}

/* Frame pieces in colour 3: top, bottom, left, right edges, then the two diagonals' corners. */
static void frame_tiles(void)
{
    static const unsigned char rows[6][8] = {
        {0xFF, 0, 0, 0, 0, 0, 0, 0}, {0, 0, 0, 0, 0, 0, 0, 0xFF},
        {0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80}, {1, 1, 1, 1, 1, 1, 1, 1},
        {0xFF, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80}, {1, 1, 1, 1, 1, 1, 1, 0xFF}};
    unsigned char i;
    for (i = 0; i < 6; ++i) chr_tile((unsigned char)(FRAME_TILE + i), rows[i], rows[i]);
}

int retro_gfx_open(const char *title)
{
    unsigned char i, row, low[8], high[8];
    unsigned int n;
    const unsigned char *glyph;
    (void)title;
    screen_off();
    ppu_address(0);
    for (n = 0; n < 8192; ++n) NES_PPUDATA = 0;
    /* The font is stored with the leftmost pixel in bit 0; the PPU wants it in bit 7. */
    ppu_address((unsigned int)FONT_TILE * 16);
    for (i = 0; i < 64; ++i) {
        glyph = font + (unsigned int)i * 8;
        for (row = 0; row < 8; ++row) low[row] = (unsigned char)((reverse4[glyph[row] & 15] << 4) | reverse4[glyph[row] >> 4]);
        for (row = 0; row < 8; ++row) NES_PPUDATA = low[row];
        for (row = 0; row < 8; ++row) NES_PPUDATA = low[row];
    }
    for (i = 0; i < 4; ++i) {
        memset(low, (i & 1) ? 0xFF : 0, 8);
        memset(high, (i & 2) ? 0xFF : 0, 8);
        chr_tile((unsigned char)(SOLID_TILE + i), low, high);
    }
    frame_tiles();
    for (i = 0; i < 32; ++i) nes_palette[i] = nes_game_palette[i & 15];
    NES_APU[0x15] = 0x0F;
    NES_APU[0x01] = 0x08;
    NES_APU[0x05] = 0x08;
    memset(sprites, 0, sizeof sprites);
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i) sprites[i].id = 255;
    retro_gfx_clear(RETRO_BLACK);
    repaint = 1; /* the first present() shows the finished picture */
    return 0;
}

void retro_gfx_close(void)
{
    retro_gfx_present();
    NES_APU[0x15] = 0;
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    memset(info, 0, sizeof *info);
    info->native_width = RETRO_GFX_WIDTH;
    info->native_height = RETRO_GFX_HEIGHT;
}

void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64])
{
    unsigned char low[8], high[8], x, y, palette, best = 0, colour, value, used = 0, was_on, bit, l, h;
    unsigned char histogram[16];
    unsigned int cost, least = 0xFFFF;
    const unsigned char *pixel, *map;
    if (id >= GAME_TILES) return;
    memset(histogram, 0, sizeof histogram);
    pixel = pixels;
    for (x = 0; x < 64; ++x) {
        colour = pixel[x];
        if (colour != RETRO_TRANSPARENT) ++histogram[colour & 15];
    }
    for (palette = 0; palette < 4; ++palette) {
        cost = 0;
        map = nes_cost[palette];
        for (x = 1; x < 16; ++x) {
            for (y = histogram[x]; y; --y) cost += map[x];
        }
        if (cost < least) { least = cost; best = palette; }
    }
    map = nes_map[best];
    pixel = pixels;
    for (y = 0; y < 8; ++y) {
        l = h = 0;
        bit = 0x80;
        for (x = 0; x < 8; ++x) {
            colour = pixel[x];
            if (colour != RETRO_TRANSPARENT) {
                value = map[colour & 15];
                used |= value;
                if (value & 1) l |= bit;
                if (value & 2) h |= bit;
            }
            bit >>= 1;
        }
        low[y] = l;
        high[y] = h;
        pixel += 8;
    }
    tile_info[id] = (unsigned char)(best | (used ? 0 : 0x80));
    was_on = nes_mask;
    screen_off();
    chr_tile(id, low, high);
    if (was_on) repaint = 1;
}

void retro_gfx_clear(unsigned char color)
{
    unsigned char value = color ? (unsigned char)(SOLID_TILE + nes_solid[color & 15] % 4) : FONT_TILE;
    unsigned short i;
    memset(screen, FONT_TILE, 960);
    memset(screen + 960, color ? (unsigned char)((nes_solid[color & 15] >> 2) * 0x55) : 0, 64);
    if (color) for (i = ROW_OFFSET * 32; i < (ROW_OFFSET + RETRO_GFX_ROWS) * 32; ++i) screen[i] = value;
    memset(art_block, 0, sizeof art_block);
    repaint = 1;
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i) sprites[i].id = 255;
}

void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    unsigned char info;
    if (id >= GAME_TILES) return;
    info = tile_info[id];
    cell(col, row, id, (info & 0x80) ? 255 : (unsigned char)(info & 3), 1);
}

/* Fills and frames work on whole cells: a cell is painted when its centre lies inside the rectangle. */
void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    short col, row, col0 = (short)((x + 3) >> 3), col1 = (short)((x + w + 3) >> 3);
    short row0 = (short)((y + 3) >> 3), row1 = (short)((y + h + 3) >> 3);
    unsigned char solid = nes_solid[color & 15];
    for (row = row0; row < row1; ++row) {
        if (row < 0 || row >= RETRO_GFX_ROWS) continue;
        for (col = col0; col < col1; ++col) {
            if (col < 0 || col >= RETRO_GFX_COLS) continue;
            if (!color) cell((unsigned char)col, (unsigned char)row, FONT_TILE, 255, 0);
            else cell((unsigned char)col, (unsigned char)row, (unsigned char)(SOLID_TILE + (solid & 3)), (unsigned char)(solid >> 2), 0);
        }
    }
}

void retro_gfx_frame(short x, short y, short w, short h, unsigned char color)
{
    short col0 = (short)(x >> 3), col1 = (short)((x + w - 1) >> 3), row0 = (short)(y >> 3), row1 = (short)((y + h - 1) >> 3);
    short col, row;
    unsigned char palette = nes_ink[color & 15];
    for (col = col0; col <= col1; ++col) {
        cell((unsigned char)col, (unsigned char)row0, FRAME_TILE, palette, 0);
        cell((unsigned char)col, (unsigned char)row1, FRAME_TILE + 1, palette, 0);
    }
    for (row = (short)(row0 + 1); row < row1; ++row) {
        cell((unsigned char)col0, (unsigned char)row, FRAME_TILE + 2, palette, 0);
        cell((unsigned char)col1, (unsigned char)row, FRAME_TILE + 3, palette, 0);
    }
}

void retro_gfx_line(short x1, short y1, short x2, short y2, unsigned char color)
{
    /* The NES has no bitmap: only level and upright lines are drawn, as cell edges. */
    if (y1 == y2) {
        for (; x1 <= x2; x1 += 8)
            cell((unsigned char)(x1 >> 3), (unsigned char)(y1 >> 3), FRAME_TILE, nes_ink[color & 15], 0);
    } else if (x1 == x2) {
        for (; y1 <= y2; y1 += 8)
            cell((unsigned char)(x1 >> 3), (unsigned char)(y1 >> 3), FRAME_TILE + 2, nes_ink[color & 15], 0);
    }
}

/* Text is redrawn every frame by most games, so characters that are already there are skipped quickly. A line of
 * "width" cells is padded with blanks. */
void retro_nes_line(unsigned char col, unsigned char row, unsigned char width, unsigned char color, const char *text)
{
    unsigned char code, palette, screen_row, end;
    unsigned char *shown;
    unsigned short at;
    if (row >= RETRO_GFX_ROWS || col >= RETRO_GFX_COLS) return;
    end = (unsigned char)(width > RETRO_GFX_COLS - col ? RETRO_GFX_COLS : col + width);
    /* The two status rows at the top share their 16 x 16 colour blocks: one ink for both. */
    palette = nes_ink[row < 2 ? RETRO_WHITE : color & 15];
    screen_row = (unsigned char)(row + ROW_OFFSET);
    at = (unsigned short)(screen_row * 32 + col);
    shown = screen + at;
    for (; col < end; ++col, ++at, ++shown) {
        code = (unsigned char)*text;
        if (code) ++text;
        else code = ' ';
        if (code >= 'a' && code <= 'z') code -= 32;
        if (code < 32 || code > 95) code = '?';
        code = (unsigned char)(code + (FONT_TILE - 32));
        if (*shown != code) put(at, code);
        else if (!repaint) continue;
        if (code != FONT_TILE) block_palette(col, screen_row, palette, 0);
    }
}

void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    unsigned char width = 0;
    while (width < RETRO_GFX_COLS && text[width]) ++width;
    retro_nes_line(col, row, width, color, text);
}

void retro_gfx_sprite_ex(unsigned char slot, short x, short y, unsigned char id, unsigned char w_tiles, unsigned char h_tiles)
{
    NesSprite *sprite;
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
    NesSprite *sprite;
    if (slot >= RETRO_GFX_MAX_SPRITES) return;
    sprite = &sprites[slot];
    sprite->x = x;
    sprite->y = y;
    sprite->id = id;
    sprite->w = 1;
    sprite->h = 1;
}

static void build_sprites(void)
{
    unsigned char i, column, row, id, used, offset, px, py, limit;
    NesSprite *sprite;
    /* Every entry off the screen first (its y position). */
    i = 0;
    do {
        nes_oam[i] = 0xFF;
        i += 4;
    } while (i);
    rotation = (unsigned char)((rotation + 20) & 252);
    used = 0;
    offset = rotation;
    sprite = sprites;
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i, ++sprite) {
        id = sprite->id;
        if (id == 255 || sprite->y >= RETRO_GFX_HEIGHT || sprite->y < -ROW_OFFSET * 8 || (sprite->x >> 8)) continue;
        py = (unsigned char)(sprite->y + ROW_OFFSET * 8 - 1);
        for (row = 0; row < sprite->h; ++row, py += 8) {
            px = (unsigned char)sprite->x;
            limit = 0;
            for (column = 0; column < sprite->w; ++column, ++id, px += 8) {
                if (px < (unsigned char)sprite->x || px > 248) limit = 1;
                if (limit || id >= GAME_TILES || used >= 64) continue;
                nes_oam[offset] = py;
                nes_oam[(unsigned char)(offset + 1)] = id;
                nes_oam[(unsigned char)(offset + 2)] = tile_info[id] & 3;
                nes_oam[(unsigned char)(offset + 3)] = px;
                offset += 4;
                ++used;
            }
        }
    }
}

static void drain(void)
{
    unsigned char n = 0;
    unsigned short at;
    while (ring_count && n < NES_QUEUE) {
        at = ring[ring_head];
        if (++ring_head == RING) ring_head = 0;
        --ring_count;
        nes_queue_high[n] = (unsigned char)(0x20 + (at >> 8));
        nes_queue_low[n] = (unsigned char)at;
        nes_queue_value[n] = screen[at];
        ++n;
    }
    nes_queued = n;
}

static void push_key(unsigned char key)
{
    if (key && event_count < sizeof events) events[event_count++] = key;
}

/* The controller as key events: the game reads the same characters as on a keyboard. */
static void read_pad(void)
{
    unsigned char pad = nes_pad(), pressed = (unsigned char)(pad & ~pad_before), released = (unsigned char)(pad_before & ~pad);
    pad_before = pad;
    /* A direction that stays down repeats, as a held key does on a keyboard. */
    if (!(pad & (NES_UP | NES_DOWN | NES_LEFT | NES_RIGHT)) || (pressed & (NES_UP | NES_DOWN | NES_LEFT | NES_RIGHT))) held_frames = 0;
    else if (++held_frames >= 20) {
        held_frames = 14;
        pressed |= (unsigned char)(pad & (NES_UP | NES_DOWN | NES_LEFT | NES_RIGHT));
    }
    if (released & (NES_UP | NES_DOWN | NES_LEFT | NES_RIGHT)) {
        /* A direction that is still held takes over; with none left the game is told to stop. */
        if (pad & NES_LEFT) push_key(RETRO_NES_KEY_LEFT);
        else if (pad & NES_RIGHT) push_key(RETRO_NES_KEY_RIGHT);
        else if (pad & NES_UP) push_key(RETRO_NES_KEY_UP);
        else if (pad & NES_DOWN) push_key(RETRO_NES_KEY_DOWN);
        else push_key(RETRO_NES_KEY_STOP);
    }
    if (pressed & NES_LEFT) push_key(RETRO_NES_KEY_LEFT);
    if (pressed & NES_RIGHT) push_key(RETRO_NES_KEY_RIGHT);
    if (pressed & NES_UP) push_key(RETRO_NES_KEY_UP);
    if (pressed & NES_DOWN) push_key(RETRO_NES_KEY_DOWN);
#ifdef RETRO_NES_SHIFT_A
    /* A game with more commands than the controller has buttons: Select is a shift key for A and B. */
    if (pressed & NES_A) push_key((pad & NES_SELECT) ? RETRO_NES_SHIFT_A : RETRO_NES_KEY_A);
    if (pressed & NES_B) push_key((pad & NES_SELECT) ? RETRO_NES_SHIFT_B : RETRO_NES_KEY_B);
    if (pressed & NES_START) push_key(RETRO_NES_KEY_START);
#else
    if (pressed & NES_A) push_key(RETRO_NES_KEY_A);
    if (pressed & NES_B) push_key(RETRO_NES_KEY_B);
    if (pressed & NES_START) push_key(RETRO_NES_KEY_START);
    if (pressed & NES_SELECT) push_key(RETRO_NES_KEY_SELECT);
#endif
}

void retro_gfx_present(void)
{
    if (repaint || !nes_mask) {
        screen_off();
        build_sprites();
        screen_on();
    } else {
        while (nes_ready) {}
        build_sprites();
        drain();
        nes_ready = 1;
    }
    nes_wait();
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

/* ---- sound: the APU. Voice 0 is pulse 1 (the tune), voice 1 pulse 2 (effects); noise sounds use the noise channel. */

#ifndef RETRO_NO_SOUND
/* Pulse periods of MIDI notes 36..47 (C2..B2); each octave up halves them. */
static const unsigned int periods[12] = {
#ifdef NES_PAL
    1588, 1499, 1415, 1335, 1260, 1190, 1123, 1060, 1000, 944, 891, 841
#else
    1709, 1613, 1523, 1437, 1356, 1280, 1208, 1140, 1076, 1016, 959, 905
#endif
};
static unsigned char noise_voice = 255;
#endif

void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
#ifdef RETRO_NO_SOUND
    (void)voice; (void)note; (void)noise;
#else
    unsigned char base, octave = 0;
    unsigned int period;
    voice &= 1;
    base = voice ? 4 : 0;
    if (noise_voice == voice) { NES_APU[0x0C] = 0x30; noise_voice = 255; }
    if (!note) { NES_APU[base] = 0x30; return; }
    if (noise) {
        NES_APU[base] = 0x30;
        noise_voice = voice;
        NES_APU[0x0C] = 0x37;
        NES_APU[0x0E] = (unsigned char)(15 - ((note >> 3) & 15));
        NES_APU[0x0F] = 0;
        return;
    }
    while (note < 36) note += 12;
    note -= 36;
    while (note >= 12) { note -= 12; ++octave; }
    period = (unsigned int)(periods[note] >> octave);
    if (period > 0x7FF) period = 0x7FF;
    NES_APU[base] = voice ? 0xB8 : 0x76; /* duty, constant volume */
    NES_APU[base + 2] = (unsigned char)period;
    NES_APU[base + 3] = (unsigned char)(period >> 8);
#endif
}

void retro_gfx_beep(void)
{
    unsigned char i;
    retro_gfx_tone(1, 72, 0);
    for (i = 0; i < 6; ++i) nes_wait();
    retro_gfx_tone(1, 0, 0);
}
