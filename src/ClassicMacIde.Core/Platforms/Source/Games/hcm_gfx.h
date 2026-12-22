#include "retro_gfx_game.h"
#include "hcm_art.h"

static void hcm_line(unsigned char row, unsigned char tone, const char *text)
{
    static const unsigned char colors[] = { RETRO_WHITE, RETRO_YELLOW, RETRO_CYAN };
    if (row >= 7 && hcm_page == HCM_GALLERY) row += 3;
    if (row >= 14) row += 1;
    if (row >= 10) row += 1;
    retro_gfx_text(1, row, colors[tone], text);
}

static void hcm_clear(void)
{
    retro_gfx_clear(RETRO_BLACK);
    retro_gfx_fill(0, 0, 256, 2, RETRO_CYAN);
    retro_gfx_fill(0, 180, 256, 2, RETRO_YELLOW);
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

static void hcm_illustrate(unsigned char id)
{
    unsigned char width = hcm_pictures[id].width;
    unsigned char row = id >= HCM_PICTURE_MEDIA ? 5 : 3;
    unsigned char col = (32 - width) / 2;
    unsigned char color = RETRO_LIGHT_BLUE;

    if (id < HCM_PICTURE_TITLE) {
        static const unsigned char walls[] = { RETRO_ORANGE, RETRO_CYAN, RETRO_PURPLE };
        short floor = 24 + 8 * hcm_pictures[id].height;
        color = walls[id];
        retro_gfx_frame(8, 23, 240, floor - 22, color);
        retro_gfx_frame(12, 29, 48, floor - 35, color);
        retro_gfx_frame(196, 29, 48, floor - 35, color);
        retro_gfx_line(8, floor, 1, floor + 7, color);
        retro_gfx_line(247, floor, 254, floor + 7, color);
    }
    hcm_picture(id, col, row);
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
