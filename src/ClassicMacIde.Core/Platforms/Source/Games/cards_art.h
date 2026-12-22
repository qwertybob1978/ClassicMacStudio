#ifndef CMS_CARDS_ART_H
#define CMS_CARDS_ART_H

#include "retro_art.h"

#ifdef RETRO_ART_CARDS
/* Twenty-One Table: the four suits (red hearts and diamonds, white clubs and spades on the black table), the back of a face-down card */
enum { CARDS_ART_HEART, CARDS_ART_DIAMOND, CARDS_ART_CLUB, CARDS_ART_SPADE, CARDS_ART_BACK, CARDS_ART_COUNT };
static const char *const art_cards[CARDS_ART_COUNT][8] = {
    /* HEART */ {"00000000", "02200220", "22222222", "22222222", "22222222", "02222220", "00222200", "00022000"},
    /* DIAMOND */ {"00022000", "00222200", "02222220", "22222222", "02222220", "00222200", "00022000", "00000000"},
    /* CLUB */ {"00011000", "00111100", "00111100", "11011011", "11111111", "11011011", "00011000", "00111100"},
    /* SPADE */ {"00011000", "00111100", "01111110", "11111111", "11111111", "11011011", "00011000", "00111100"},
    /* BACK */ {"66666666", "6c6c6c66", "66c6c6c6", "6c6c6c66", "66c6c6c6", "6c6c6c66", "66c6c6c6", "66666666"}
};
#endif

#endif
