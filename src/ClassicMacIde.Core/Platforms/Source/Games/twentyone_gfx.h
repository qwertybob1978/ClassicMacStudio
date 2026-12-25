/* Twenty-One Table on the graphics layer: each card is a framed box, three tiles wide, with the rank on the top line and the suit tile below it. */
#define RETRO_ART_CARDS
#include "cards_art.h"
#ifdef RETRO_GFX_MONO_ART
#include "mono_art.h"
#endif

static int retro_open(const char *title)
{
    unsigned char i;
    if (retro_gfx_open(title)) return 0;
    for (i = 0; i < CARDS_ART_COUNT; ++i) art_define(i, art_cards[i]);
#ifdef RETRO_GFX_MONO_ART
    mono_art_register(); /* Hercules and compact Macintosh: the whole native screen with its own pictures */
#endif
    return 1;
}

static void draw_card(unsigned char col, unsigned char row, unsigned char card, unsigned char hidden)
{
    unsigned char suit = (unsigned char)(card / BJ_RANKS), face = (unsigned char)(card % BJ_RANKS);
    const char *rank = twentyone_ranks[face];
    char letter = twentyone_suits[suit][0];
    unsigned char red = (unsigned char)(letter == 'H' || letter == 'D');
    char text[4];
    retro_gfx_fill((short)(col * 8 - 3), (short)(row * 8 - 3), 30, 22, RETRO_BLACK);
    retro_gfx_frame((short)(col * 8 - 3), (short)(row * 8 - 3), 30, 22, hidden ? RETRO_LIGHT_BLUE : RETRO_WHITE);
    if (hidden) {
        retro_gfx_tile((unsigned char)(col + 1), row, CARDS_ART_BACK);
        retro_gfx_tile((unsigned char)(col + 1), (unsigned char)(row + 1), CARDS_ART_BACK);
        return;
    }
    sprintf(text, "%-2s", rank);
    gfx_line(col, row, 3, red ? RETRO_RED : RETRO_WHITE, text);
    retro_gfx_tile((unsigned char)(col + 1), (unsigned char)(row + 1), letter == 'H' ? CARDS_ART_HEART : letter == 'D' ? CARDS_ART_DIAMOND : letter == 'C' ? CARDS_ART_CLUB : CARDS_ART_SPADE);
}
