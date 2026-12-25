/* Flip Fields on the graphics layer: the board is 8 x 8 squares of 16 x 16 pixels built from the 8 x 8 art of flip_art.h. */
#define RETRO_ART_FLIP
#include "flip_art.h"
#ifdef RETRO_GFX_MONO_ART
#include "mono_art.h"
#endif

static int retro_open(const char *title)
{
    unsigned char i;
    if (retro_gfx_open(title)) return 0;
    for (i = 0; i < FLIP_ART_COUNT; ++i) art_define2x((unsigned char)(4 * i), art_flip[i]);
#ifdef RETRO_GFX_MONO_ART
    mono_art_register(); /* Hercules and compact Macintosh: the whole native screen with its own pictures */
#endif
    return 1;
}
