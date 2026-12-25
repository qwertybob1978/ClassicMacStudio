/* Torchlight Crypt on the graphics layer: the room is a 32 x 20 grid of opaque 8 x 8 tiles drawn when a room is
 * entered and patched when an item is taken; the adventurer, the sword and six monsters are 8 x 8 sprites. */
#define RETRO_ART_CRYPT
#define RETRO_GFX_LINE_CACHE
#include "retro_art.h"
#include "retro_gfx_game.h"
#ifdef RETRO_GFX_MONO_ART
#include "mono_art.h"
#endif

#define TD_TOP 2

static int retro_open(const char *title)
{
    unsigned char i;
    if (retro_gfx_open(title)) return 0;
    for (i = 0; i < CRYPT_ART_COUNT; ++i) art_define(i, art_crypt[i]);
#ifdef RETRO_GFX_MONO_ART
    mono_art_register(); /* Hercules and compact Macintosh: the whole native screen with its own pictures */
#endif
    return 1;
}

#ifdef RETRO_A2_LCX /* Apple IIe 128 KB: to the free memory below Hi-Res page 1 (filled before it is read) */
#pragma bss-name(push, "LOWBSS")
#endif
static unsigned char td_shown[TD_W * TD_H];
#ifdef RETRO_A2_LCX
#pragma bss-name(pop)
#endif

static unsigned char td_tile(unsigned char kind)
{
    switch (kind) {
    case TD_WALL_CELL: return CRYPT_WALL;
    case TD_TORCH_CELL: return CRYPT_TORCH;
    case TD_GATE_CELL: return CRYPT_GATE;
    case TD_KEY_CELL: return CRYPT_KEY;
    case TD_HEART_CELL: return CRYPT_HEART;
    case TD_TREASURE_CELL: return CRYPT_TREASURE;
    default: return CRYPT_FLOOR;
    }
}

static void td_draw_room(void)
{
    unsigned char x, y, id;
    for (y = 0; y < TD_H; ++y) {
        for (x = 0; x < TD_W; ++x) {
            id = td_tile(td_cells[y * TD_W + x]);
            if (td_shown[y * TD_W + x] == id + 1) continue;
            td_shown[y * TD_W + x] = (unsigned char)(id + 1);
            retro_gfx_tile(x, (unsigned char)(TD_TOP + y), id);
        }
    }
}

static void draw_all(void)
{
    retro_gfx_clear(RETRO_BLACK);
    memset(td_shown, 0, sizeof td_shown);
    td_dirty = 1;
    gfx_line(0, 0, 32, RETRO_YELLOW, "TORCHLIGHT CRYPT");
    gfx_line(0, 23, 32, RETRO_LIGHT_GREY, "WASD WALK X STOP SPACE SWORD PRQ");
}

static void draw_frame(int paused)
{
    char text[40];
    unsigned char i, base, sword;
    if (td_dirty) { td_draw_room(); td_dirty = 0; }
    sprintf(text, "HP %u KEY %c ROOM %u SCORE %05lu", (unsigned)td_hp, td_key ? 'Y' : '-', (unsigned)(td_room + 1), td_score);
    gfx_line(0, 1, 32, RETRO_WHITE, text);
    gfx_line(16, 0, 16, RETRO_YELLOW, td_outcome > 0 ? "TREASURE FOUND! R" : td_outcome < 0 ? "YOU FELL. R TO RETRY" : paused ? "PAUSED" : "");
    base = td_face_x > 0 ? CRYPT_RIGHT0 : td_face_x < 0 ? CRYPT_LEFT0 : td_face_y < 0 ? CRYPT_UP0 : CRYPT_DOWN0;
    base = (unsigned char)(base + ((td_vx || td_vy) ? ((td_frame >> 2) & 1) : 0));
    retro_gfx_sprite(0, td_x, (short)(TD_TOP * 8 + td_y), td_outcome < 0 || (td_hurt && (td_frame & 4)) ? 255 : base);
    sword = td_face_x > 0 ? CRYPT_SWORD_R : td_face_x < 0 ? CRYPT_SWORD_L : td_face_y < 0 ? CRYPT_SWORD_U : CRYPT_SWORD_D;
    retro_gfx_sprite(1, (short)(td_x + td_face_x * 8), (short)(TD_TOP * 8 + td_y + td_face_y * 8), td_attack ? sword : 255);
    for (i = 0; i < TD_MONSTERS; ++i)
        retro_gfx_sprite((unsigned char)(2 + i), td_monster[i].x, (short)(TD_TOP * 8 + td_monster[i].y),
                         td_monster[i].on ? (unsigned char)((td_monster[i].kind ? CRYPT_BAT0 : CRYPT_SLIME0) + ((td_frame >> 3) & 1)) : 255);
    retro_gfx_present();
}
