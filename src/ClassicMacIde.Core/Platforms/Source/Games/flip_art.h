#ifndef CMS_FLIP_ART_H
#define CMS_FLIP_ART_H

#include "retro_art.h"

#ifdef RETRO_ART_FLIP
/* Flip Fields. Every tile is opaque and shown enlarged to 16 x 16: an 8 x 8 board fills 128 x 128 pixels. Every tile
 * has two colours only (the C64 and the CGA modes allow two per 8 x 8 cell): the square (green, light green on every second
 * square, yellow under the cursor) and the disc. Edit the tiles here, then regenerate flip.cmsprites (UPDATE_GAME_ART=1). */
enum { FLIP_ART_EMPTY, FLIP_ART_DARK, FLIP_ART_LIGHT, FLIP_ART_HINT, FLIP_ART_EMPTY_ALT, FLIP_ART_DARK_ALT, FLIP_ART_LIGHT_ALT, FLIP_ART_HINT_ALT, FLIP_ART_EMPTY_CURSOR, FLIP_ART_DARK_CURSOR, FLIP_ART_LIGHT_CURSOR, FLIP_ART_HINT_CURSOR, FLIP_ART_COUNT };
#define FLIP_ART_ALT 4
#define FLIP_ART_CURSOR 8
static const char *const art_flip[FLIP_ART_COUNT][8] = {
    /* EMPTY */ {"55555555", "55555555", "55555555", "55555555", "55555555", "55555555", "55555555", "55555555"},
    /* DARK */ {"55555555", "55000055", "50000005", "50000005", "50000005", "50000005", "55000055", "55555555"},
    /* LIGHT */ {"55555555", "55111155", "51111115", "51111115", "51111115", "51111115", "55111155", "55555555"},
    /* HINT */ {"55555555", "55555555", "55555555", "55577555", "55577555", "55555555", "55555555", "55555555"},
    /* EMPTY_ALT */ {"dddddddd", "dddddddd", "dddddddd", "dddddddd", "dddddddd", "dddddddd", "dddddddd", "dddddddd"},
    /* DARK_ALT */ {"dddddddd", "dd0000dd", "d000000d", "d000000d", "d000000d", "d000000d", "dd0000dd", "dddddddd"},
    /* LIGHT_ALT */ {"dddddddd", "dd1111dd", "d111111d", "d111111d", "d111111d", "d111111d", "dd1111dd", "dddddddd"},
    /* HINT_ALT */ {"dddddddd", "dddddddd", "dddddddd", "ddd77ddd", "ddd77ddd", "dddddddd", "dddddddd", "dddddddd"},
    /* EMPTY_CURSOR */ {"77777777", "77777777", "77777777", "77777777", "77777777", "77777777", "77777777", "77777777"},
    /* DARK_CURSOR */ {"77777777", "77000077", "70000007", "70000007", "70000007", "70000007", "77000077", "77777777"},
    /* LIGHT_CURSOR */ {"77777777", "77111177", "71111117", "71111117", "71111117", "71111117", "77111177", "77777777"},
    /* HINT_CURSOR */ {"77777777", "77777777", "77777777", "77700777", "77700777", "77777777", "77777777", "77777777"}
};
#endif

#endif
