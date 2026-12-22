#include "retro_gfx_game.h"
#include "hcm_art.h"

static unsigned char hcm_shift(void)
{
    return hcm_page == HCM_TITLE || hcm_page == HCM_BRIEF || hcm_page == HCM_ROOM || hcm_page == HCM_EXHIBIT ||
        hcm_page == HCM_CONFIRM || hcm_page == HCM_RESULT ? 9 : 0;
}

static void hcm_line(unsigned char row, unsigned char tone, const char *text)
{
    static const unsigned char colors[] = { RETRO_WHITE, RETRO_YELLOW, RETRO_CYAN };
    if (row > 0) row += hcm_shift();
    retro_gfx_text(1, row, colors[tone], text);
}

/* The side panel next to a picture: 14 columns from column 18, rows 1 to 9. */
static void hcm_side(unsigned char row, unsigned char tone, const char *text)
{
    static const unsigned char colors[] = { RETRO_WHITE, RETRO_YELLOW, RETRO_CYAN };
    char line[15];
    unsigned char i = 0;
    while (text[i] && i < 14) { line[i] = text[i]; ++i; }
    line[i] = 0;
    retro_gfx_text(18, (unsigned char)(1 + row), colors[tone], line);
}

/* A meter of the minutes left: green, yellow, red. */
static void hcm_bar(unsigned char value, unsigned char total)
{
    short width = (short)((unsigned short)value * 100 / (total ? total : 1));
    retro_gfx_frame(143, 32, 106, 8, RETRO_LIGHT_GREY);
    retro_gfx_fill(146, 35, width, 2, width > 50 ? RETRO_GREEN : width > 25 ? RETRO_YELLOW : RETRO_RED);
}

static void hcm_clear(void)
{
    retro_gfx_clear(RETRO_BLACK);
    retro_gfx_fill(0, 0, 256, 2, RETRO_CYAN);
    retro_gfx_fill(0, 188, 256, 2, RETRO_YELLOW);
}

static void hcm_picture(unsigned char id, unsigned char col, unsigned char row)
{
    const unsigned char HCM_ART_STORAGE *packed = hcm_pictures[id].tiles;
    const unsigned char width = hcm_pictures[id].width;
    const unsigned char height = hcm_pictures[id].height;
    unsigned char pixels[64], x, y, i;

    for (y = 0; y < height; ++y) {
        for (x = 0; x < width; ++x) {
#if HCM_ART_BITS == 1
            for (i = 0; i < 64; ++i) {
                pixels[i] = packed[i >> 3] & (0x80 >> (i & 7)) ? RETRO_WHITE : RETRO_BLACK;
            }
            packed += 8;
#elif HCM_ART_BITS == 4
            for (i = 0; i < 64; i += 2) {
                pixels[i] = *packed >> 4;
                pixels[i + 1] = *packed++ & 15;
            }
#else
            for (i = 0; i < 64; ++i) pixels[i] = *packed++;
#endif
            retro_gfx_define_tile(0, pixels);
            retro_gfx_tile(col + x, row + y, 0);
        }
    }
}

#if defined(HCM_PICTURE_PALETTES) && !defined(RETRO_TEST_HOOKS)
/* The Amiga loads each picture's own 32 colours; the 8 interface pens never change. */
void retro_gfx_amiga_palette(const unsigned char *rgb4);
#define hcm_set_palette(id) retro_gfx_amiga_palette(hcm_picture_rgb4 + (unsigned)(id) * 64)
#else
#define hcm_set_palette(id) ((void)0)
#endif

/* Pictures: places 0..6, the title, the computers and the media (see hcm_art.h). A picture of width 0 is not in this edition. */
static void hcm_illustrate(unsigned char id)
{
    unsigned char width = hcm_pictures[id].width, height = hcm_pictures[id].height;
    if (!width) return;
    hcm_set_palette(id);
    retro_gfx_frame(7, 7, 130, 73, RETRO_LIGHT_BLUE);
    hcm_picture(id, (unsigned char)(1 + (16 - width) / 2), (unsigned char)(1 + (9 - height) / 2));
}

static int hcm_open(const char *title)
{
    return retro_gfx_open(title) == 0;
}

#if (defined(__CC65__) && defined(HCM_SID)) || (defined(HCM_PAULA) && !defined(RETRO_TEST_HOOKS))
#include "hcm_music.h"
#define HCM_HAS_TUNE 1
#ifdef HCM_SID
#include <c64.h>
#else
void retro_gfx_amiga_note(unsigned short period, unsigned short frames);
#endif

static void hcm_tune(void)
{
    unsigned char i;
    retro_gfx_present();
    for (i = 0; i < sizeof hcm_notes / sizeof hcm_notes[0]; ++i) {
#ifdef HCM_SID
        unsigned char frame;
        SID.amp = 8;
        SID.v1.ad = 0x14;
        SID.v1.sr = 0x94;
        SID.v1.freq = hcm_notes[i].sid;
        SID.v1.ctrl = 0x11;
        for (frame = 0; frame < HCM_NOTE_FRAMES; ++frame) retro_gfx_present();
        SID.v1.ctrl = 0x10;
#else
        retro_gfx_amiga_note(hcm_notes[i].paula, HCM_NOTE_FRAMES);
#endif
        retro_gfx_present();
    }
#ifdef HCM_SID
    SID.v1.ctrl = 0;
    SID.amp = 0;
#endif
}
#endif
