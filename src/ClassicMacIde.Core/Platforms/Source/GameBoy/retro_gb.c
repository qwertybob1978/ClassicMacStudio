#include <gb/gb.h>
#include <gb/cgb.h>
#include <gb/hardware.h>
#include <string.h>
#include "retro_gb.h"
#include "retro_hgr_font.h"
#include "gb_art.h"

#define GB_FONT_TILES 95
#define GB_TEXT_PALETTE 7
#define GB_SAVE ((uint8_t *)0xA000)

static uint8_t gb_bg_palette_of[GB_ART_BG_COUNT ? GB_ART_BG_COUNT : 1];
static uint8_t gb_obj_palette_of[GB_ART_OBJ_COUNT ? GB_ART_OBJ_COUNT : 1];
static uint8_t gb_previous;
static uint8_t gb_window_on;

#ifdef GB_COLOR
static const palette_color_t gb_text_colors[4] = { RGB(31, 31, 31), RGB(21, 21, 21), RGB(10, 10, 10), RGB(0, 0, 0) };
#endif

static void gb_load_font(void)
{
    uint8_t i, row, bits, mirrored, b, pattern[8];
    for (i = 0; i < GB_FONT_TILES; ++i) {
        for (row = 0; row < 8; ++row) {
            bits = font[(uint16_t)i * 8 + row];
            mirrored = 0; /* the font has its leftmost pixel in bit 0, the Game Boy in bit 7 */
            for (b = 0; b < 8; ++b) if (bits & (1 << b)) mirrored |= (uint8_t)(0x80 >> b);
            pattern[row] = mirrored;
        }
        set_bkg_1bpp_data(i, 1, pattern);
    }
}

static void gb_load_art(void)
{
    uint8_t previous = CURRENT_BANK;
    SWITCH_ROM(BANK(gb_art));
#if GB_ART_BG_COUNT
    set_bkg_data(GB_ART_BG_BASE, GB_ART_BG_COUNT, gb_art_bg);
#endif
#if GB_ART_OBJ_COUNT
    set_sprite_data(0, GB_ART_OBJ_COUNT, gb_art_obj);
#endif
#ifdef GB_COLOR
    if (_cpu == CGB_TYPE) {
#if GB_ART_BG_COUNT
        memcpy(gb_bg_palette_of, gb_art_bg_palette_of, GB_ART_BG_COUNT);
        set_bkg_palette(0, GB_ART_BG_PALETTES, gb_art_bg_colors);
#endif
#if GB_ART_OBJ_COUNT
        memcpy(gb_obj_palette_of, gb_art_obj_palette_of, GB_ART_OBJ_COUNT);
        set_sprite_palette(0, GB_ART_OBJ_PALETTES, gb_art_obj_colors);
#endif
        set_bkg_palette(GB_TEXT_PALETTE, 1, gb_text_colors);
    }
#else
#if GB_ART_OBJ_COUNT
    memcpy(gb_obj_palette_of, gb_art_obj_dmg_palette_of, GB_ART_OBJ_COUNT);
#endif
#endif
    SWITCH_ROM(previous);
}

void gb_open(void)
{
    DISPLAY_OFF;
#ifdef GB_COLOR
    if (_cpu == CGB_TYPE) cpu_fast();
#endif
    BGP_REG = 0xE4;  /* shade 0 white to shade 3 black */
    OBP0_REG = 0xD0; /* sprites: white, light, black */
    OBP1_REG = 0xE0; /* sprites: white, dark, black */
    /* Background tiles 0..255 at 0x8800/0x9000 (so sprite tiles at 0x8000 never overwrite the font), map 9800, window 9C00. */
    LCDC_REG = (uint8_t)((LCDC_REG & ~(LCDCF_BG8000 | LCDCF_BG9C00)) | LCDCF_WIN9C00);
    gb_load_font();
    gb_load_art();
    NR52_REG = 0x80;
    NR50_REG = 0x77;
    NR51_REG = 0xFF;
    gb_window_on = 0;
    gb_cls();
    SPRITES_8x8;
    SHOW_BKG;
    SHOW_SPRITES;
    DISPLAY_ON;
}

static void gb_attribute(uint8_t x, uint8_t y, uint8_t palette, uint8_t window)
{
#ifdef GB_COLOR
    if (_cpu != CGB_TYPE) return;
    VBK_REG = VBK_ATTRIBUTES;
    if (window) set_win_tile_xy(x, y, palette); else set_bkg_tile_xy(x, y, palette);
    VBK_REG = VBK_TILES;
#else
    (void)x; (void)y; (void)palette; (void)window;
#endif
}

void gb_tile(uint8_t x, uint8_t y, uint8_t tile)
{
    set_bkg_tile_xy(x, y, tile);
    gb_attribute(x, y, tile < GB_ART_BG_BASE ? GB_TEXT_PALETTE : gb_bg_palette_of[tile - GB_ART_BG_BASE], 0);
}

void gb_tile16(uint8_t x, uint8_t y, uint8_t tile)
{
    gb_tile(x, y, tile);
    gb_tile((uint8_t)(x + 1), y, (uint8_t)(tile + 1));
    gb_tile(x, (uint8_t)(y + 1), (uint8_t)(tile + 2));
    gb_tile((uint8_t)(x + 1), (uint8_t)(y + 1), (uint8_t)(tile + 3));
}

void gb_cls(void)
{
    uint8_t x, y;
    for (y = 0; y < GB_MAP; ++y)
        for (x = 0; x < GB_MAP; ++x) gb_tile(x, y, 0);
    gb_hide_sprites();
    gb_scroll(0, 0);
    gb_status_off();
}

void gb_text(uint8_t x, uint8_t y, const char *text)
{
    while (*text && x < GB_MAP) {
        char c = *text++;
        if (c < ' ' || c > '~') c = ' ';
        gb_tile(x++, y, (uint8_t)(c - ' '));
    }
}

void gb_center(uint8_t y, const char *text)
{
    gb_text((uint8_t)((GB_COLS - strlen(text)) / 2), y, text);
}

static void gb_digits(char *out, uint32_t value, uint8_t width)
{
    uint8_t i = width;
    out[width] = 0;
    do {
        out[--i] = (char)('0' + value % 10);
        value /= 10;
    } while (value && i);
    while (i) out[--i] = ' ';
}

void gb_number(uint8_t x, uint8_t y, uint32_t value, uint8_t width)
{
    char out[11];
    gb_digits(out, value, width);
    gb_text(x, y, out);
}

static void gb_window_text(uint8_t x, const char *text)
{
    while (*text && x < GB_COLS) {
        set_win_tile_xy(x, 0, (uint8_t)(*text++ - ' '));
        gb_attribute(x, 0, GB_TEXT_PALETTE, 1);
        ++x;
    }
}

void gb_status(const char *text)
{
    uint8_t x;
    char line[GB_COLS + 1];
    for (x = 0; x < GB_COLS; ++x) line[x] = ' ';
    line[GB_COLS] = 0;
    for (x = 0; x < GB_COLS && text[x]; ++x) line[x] = text[x];
    gb_window_text(0, line);
    if (!gb_window_on) {
        move_win(7, GB_WINDOW_Y);
        SHOW_WIN;
        gb_window_on = 1;
    }
}

void gb_status_number(uint8_t x, uint32_t value, uint8_t width)
{
    char out[11];
    gb_digits(out, value, width);
    gb_window_text(x, out);
}

void gb_status_off(void)
{
    HIDE_WIN;
    gb_window_on = 0;
}

void gb_sprite(uint8_t slot, int16_t x, int16_t y, uint8_t tile)
{
    uint8_t palette = gb_obj_palette_of[tile];
    if (x <= -8 || x >= 160 || y <= -8 || y >= 144) {
        move_sprite(slot, 0, 0);
        return;
    }
    set_sprite_tile(slot, tile);
#ifdef GB_COLOR
    set_sprite_prop(slot, palette);
#else
    set_sprite_prop(slot, palette ? S_PALETTE : 0);
#endif
    move_sprite(slot, (uint8_t)(x + 8), (uint8_t)(y + 16));
}

void gb_hide(uint8_t slot)
{
    move_sprite(slot, 0, 0);
}

void gb_hide_sprites(void)
{
    uint8_t slot;
    for (slot = 0; slot < 40; ++slot) move_sprite(slot, 0, 0);
}

void gb_scroll(uint8_t x, uint8_t y)
{
    SCX_REG = x;
    SCY_REG = y;
}

/* ---- the calls retro_sound.h plays through ---------------------------------------------------------------------- */

void retro_gfx_present(void)
{
    vsync();
}

int retro_gfx_poll_key(void)
{
    uint8_t now = joypad();
    uint8_t fresh = (uint8_t)(now & ~gb_previous);
    gb_previous = now;
    if (fresh & J_UP) return 'w';
    if (fresh & J_DOWN) return 's';
    if (fresh & J_LEFT) return 'a';
    if (fresh & J_RIGHT) return 'd';
    if (fresh & J_A) return ' ';
    if (fresh & J_B) return 'e';
    if (fresh & J_SELECT) return 'm';
    if (fresh & J_START) return 'p';
    return 0;
}

/* Period registers of the pulse channels for MIDI 36 (C2) to 96 (C7): 2048 - 131072 / frequency. */
static const uint16_t gb_periods[61] = {
    44, 156, 262, 363, 457, 547, 631, 710, 786, 854, 923, 986, 1046, 1102, 1155, 1205, 1253, 1297, 1339, 1379, 1417,
    1452, 1486, 1517, 1546, 1575, 1602, 1627, 1650, 1673, 1694, 1714, 1732, 1750, 1767, 1783, 1798, 1812, 1825, 1837,
    1849, 1860, 1871, 1881, 1890, 1899, 1907, 1915, 1923, 1930, 1936, 1943, 1949, 1954, 1959, 1964, 1969, 1974, 1978,
    1982, 1985
};

void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
    uint16_t period;
    voice &= 0x7F;
    if (note == 0) {
        if (voice == 0) NR12_REG = 0;
        else { NR22_REG = 0; NR42_REG = 0; }
        return;
    }
    if (noise) {
        NR41_REG = 0;
        NR42_REG = 0xA2;
        NR43_REG = (uint8_t)(note > 72 ? 0x21 : note > 60 ? 0x42 : 0x63);
        NR44_REG = 0x80;
        return;
    }
    if (note < 36) note = 36;
    if (note > 96) note = 96;
    period = gb_periods[note - 36];
    if (voice == 0) {
        NR10_REG = 0;
        NR11_REG = 0x80;
        NR12_REG = 0x80;
        NR13_REG = (uint8_t)period;
        NR14_REG = (uint8_t)(0x80 | (period >> 8));
    } else {
        NR21_REG = 0x40;
        NR22_REG = 0xB0;
        NR23_REG = (uint8_t)period;
        NR24_REG = (uint8_t)(0x80 | (period >> 8));
    }
}

void retro_gfx_beep(void)
{
    retro_gfx_tone(1, 72, 0);
}

int gb_wait_key(void)
{
    int key;
    for (;;) {
        key = retro_gfx_poll_key();
        if (key) return key;
        vsync();
    }
}

/* ---- battery save ----------------------------------------------------------------------------------------------- */

static uint8_t gb_checksum(const uint8_t *data, uint8_t size)
{
    uint8_t i, sum = 0x5A;
    for (i = 0; i < size; ++i) sum = (uint8_t)((uint8_t)(sum << 1 | sum >> 7) ^ data[i]);
    return sum;
}

void gb_save(const void *data, uint8_t size)
{
    ENABLE_RAM;
    SWITCH_RAM(0);
    GB_SAVE[0] = 'C';
    GB_SAVE[1] = 'S';
    GB_SAVE[2] = size;
    memcpy(GB_SAVE + 4, data, size);
    GB_SAVE[3] = gb_checksum((const uint8_t *)data, size);
    DISABLE_RAM;
}

uint8_t gb_load(void *data, uint8_t size)
{
    uint8_t found;
    ENABLE_RAM;
    SWITCH_RAM(0);
    found = (uint8_t)(GB_SAVE[0] == 'C' && GB_SAVE[1] == 'S' && GB_SAVE[2] == size &&
                      GB_SAVE[3] == gb_checksum(GB_SAVE + 4, size));
    if (found) memcpy(data, GB_SAVE + 4, size);
    DISABLE_RAM;
    return found;
}
