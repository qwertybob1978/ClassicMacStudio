
#include "retro_game.h"
#include "crypt_delve_engine.h"
#if RETRO_GRAPHICS
#include "retro_gfx.h"
#include "game_sound.h"
#ifdef RETRO_GFX_MONO_ART
/* Hercules and compact Macintosh: the whole native screen, drawn at its own pixels */
#define OPEN(title) (retro_gfx_open(title) == 0 && (retro_gfx_mono_begin(), 1))
#else
#define OPEN(title) (retro_gfx_open(title) == 0)
#endif
#define KEY() retro_gfx_poll_key()
#define TEXT(x,y,c,s) retro_gfx_text(x,y,c,s)
#define CLEAR() retro_gfx_clear(0)
#define FRAME() retro_gfx_present()
#define CLOSE() retro_gfx_close()
#define visible_rows 21
#else
#define retro_sfx(id) ((void)0)
#define retro_music(on) ((void)0)
#define OPEN(title) retro_open(title)
#define KEY() retro_poll_key()
#define TEXT(x,y,c,s) retro_text(x,y,s)
#define CLEAR() retro_clear()
#define FRAME() retro_wait_frame()
#define CLOSE() retro_close()
#define visible_rows 13
#endif

static void draw_map(void)
{
    unsigned char y, x, i, screen_row;
    unsigned char top = 0;
    char line[gen_crypt_WIDTH + 1];
    char hud[] = "Crypt Delve  Floor 0  HP 0";
#if gen_crypt_HEIGHT > visible_rows
    if (hero / gen_crypt_WIDTH >= visible_rows) top = (unsigned char)(gen_crypt_HEIGHT - visible_rows);
#endif
    CLEAR();
    hud[19] = (char)('0' + floor_number); hud[25] = (char)('0' + hp);
    TEXT(0, 0, 1, hud);
    for (y = top, screen_row = 1; y < gen_crypt_HEIGHT && screen_row <= visible_rows; ++y, ++screen_row) {
        for (x = 0; x < gen_crypt_WIDTH; ++x) {
            i = cells[y * gen_crypt_WIDTH + x];
            /* Not one chained ?: expression: cc65 compiles that into the wrong characters. */
            if (i == gen_crypt.floor) line[x] = '.';
            else if (i == gen_crypt.door) line[x] = '+';
            else if (i == gen_crypt.stairs) line[x] = '>';
            else line[x] = '#';
        }
        for (i = 0; i < object_count; ++i)
            if (objects[i].y == y && objects[i].type != 255)
                line[objects[i].x] = objects[i].type == gen_crypt_object_enemy ? 'E' : '*';
        if (hero >= 0 && hero / gen_crypt_WIDTH == y) line[hero % gen_crypt_WIDTH] = '@';
        line[gen_crypt_WIDTH] = '\0';
        TEXT(0, screen_row, 1, line);
    }
    if (ending == 0) TEXT(0, visible_rows + 1, 7, "You escaped the crypt.");
    else if (ending == 1) TEXT(0, visible_rows + 1, 2, "The crypt claims you.");
    else if (ending == 2) TEXT(0, visible_rows + 1, 1, "Expedition ended.");
    else TEXT(0, visible_rows + 1, 1, "WASD move  Space strike  Q quit");
    FRAME();
}

static void generate_floor(void)
{
    CLEAR();
    TEXT(0, 0, 1, "Generating floor...");
    FRAME();
    next_floor = 0;
    if (!load_floor()) ending = 2;
}

static int items_left(void)
{
    int i, n = 0;
    for (i = 0; i < object_count; ++i) if (objects[i].type == gen_crypt_object_item) ++n;
    return n;
}

/* The blade finds a foe, a foe wounds the hero, an item is picked up, stairs lead down, the game ends. */
static void delve_sound(int foe_struck, int hp_before, int items_before, int floor_before)
{
    if (ending == 0) retro_sfx(SFX_JINGLE_ESCAPED);
    else if (ending == 1) retro_sfx(SFX_JINGLE_FALLEN);
    else if (hp < hp_before) retro_sfx(SFX_HURT);
    else if (foe_struck) retro_sfx(SFX_STRIKE);
    else if (floor_number != floor_before) retro_sfx(SFX_STAIRS);
    else if (items_left() < items_before) retro_sfx(SFX_PICKUP);
}

int main(void)
{
    int key, foe_struck, hp_before, items_before, floor_before;
    if (!OPEN("Crypt Delve")) return 1;
    floor_number = 1; hp = 3; turns = 0; ending = -1;
    generate_floor();
    draw_map();
    retro_music(1);
    while (ending < 0) {
        key = KEY();
#ifdef RETRO_TEST_HOOKS
        if (key == RETRO_QUIT) break;
#endif
        if (key) {
            foe_struck = (key == ' ' && enemy_near() >= 0);
            hp_before = hp; items_before = items_left(); floor_before = floor_number;
            delve_step(key);
            delve_sound(foe_struck, hp_before, items_before, floor_before);
            if (next_floor) generate_floor();
            draw_map();
        }
        else FRAME();
    }
#ifndef RETRO_TEST_HOOKS
    if (ending < 2) while ((key = KEY()) == 0 || key == RETRO_REDRAW) FRAME();
#endif
    CLOSE();
    return 0;
}
