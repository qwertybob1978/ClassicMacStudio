#ifndef CMS_CRYPT_ENGINE_H
#define CMS_CRYPT_ENGINE_H

/* Torchlight Crypt: a top-down action adventure (the "ACTION_TOPDOWN" archetype). Four connected rooms hold slimes and
 * bats, a key, hearts and a locked vault with the treasure. Walk, swing the sword, take the key to the gate and fetch
 * the treasure. The map is swapped one room at a time: stepping through a gap in the wall loads the next room, and
 * what you took or slew stays gone (a few bits per room).
 *
 * A pure frame stepper like maze_engine.h: crypt_tick() advances one frame. Positions are pixels inside the 256 x 160
 * room (screen rows 2..21). Hearts, sword length and monster toughness come from crypt.cmdata (crypt_data.h). */
#include <string.h>
#include "crypt_data.h"

#define TD_W 32
#define TD_H 20
#define TD_ROOMS 4
#define TD_MONSTERS 6
#define TD_FLOOR_CELL 0
#define TD_WALL_CELL 1
#define TD_TORCH_CELL 2
#define TD_GATE_CELL 3
#define TD_KEY_CELL 4
#define TD_HEART_CELL 5
#define TD_TREASURE_CELL 6

/* # wall, o torch (wall), G gate, k key, h heart, T treasure, e slime, b bat, P start. Gaps in the outer wall lead to
 * the neighbouring room: rooms are laid out 2 x 2 (0 1 / 2 3). */
static const char *const td_rooms[TD_ROOMS][TD_H] = {
    /* ROOM 0 */ {
        "######o##################o######",
        "#                              #",
        "#                              #",
        "#                              #",
        "#             e                #",
        "#       ##            ##       #",
        "#       ##            ##       #",
        "#                              #",
        "#                              #",
        "#   P                   e       ",
        "#                               ",
        "#                              #",
        "#                              #",
        "#       ##            ##       #",
        "#       ##            ##       #",
        "#                              #",
        "#  h                           #",
        "#                              #",
        "#                              #",
        "###############  ###############"
    },
    /* ROOM 1 */ {
        "##########o##########o##########",
        "#                              #",
        "#                              #",
        "#                              #",
        "#     ####                     #",
        "#     ####                b    #",
        "#                              #",
        "#                              #",
        "#           b                  #",
        "                               #",
        "                               #",
        "#                              #",
        "#                   b          #",
        "#                     ####     #",
        "#                     ####     #",
        "#                              #",
        "#                           h  #",
        "#                              #",
        "#                              #",
        "###############  ###############"
    },
    /* ROOM 2 */ {
        "###############  ###############",
        "#                              #",
        "#                              #",
        "#                              #",
        "#                              #",
        "#                              #",
        "#       e                      #",
        "#                              #",
        "#                              #",
        "#           ###  ###            ",
        "#           ###  ###            ",
        "#                              #",
        "#                     e        #",
        "#                              #",
        "#                              #",
        "#    e                         #",
        "#                          k   #",
        "#                              #",
        "#                              #",
        "######o#########################"
    },
    /* ROOM 3 */ {
        "###############  ###############",
        "#                              #",
        "#                              #",
        "#                              #",
        "#                              #",
        "#       e                      #",
        "#                   b          #",
        "#                              #",
        "#                              #",
        "                               #",
        "                               #",
        "#                              #",
        "#                       ########",
        "#             b         #      #",
        "#                       #      #",
        "#         e             #      #",
        "#                       G   T  #",
        "#                       #      #",
        "#                       #      #",
        "################################"
    }
};


typedef struct {
    short x, y;
    unsigned char kind, hp, on, index;
} CryptMonster;

static unsigned char td_cells[TD_W * TD_H];
static CryptMonster td_monster[TD_MONSTERS];
static unsigned char td_room, td_taken[TD_ROOMS], td_slain[TD_ROOMS];
static short td_x, td_y;
static signed char td_vx, td_vy, td_face_x, td_face_y;
static unsigned char td_hp, td_key, td_swing, td_attack, td_dirty;
static unsigned short td_frame, td_hurt;
static unsigned long td_score, td_seed = 777ul;
static signed char td_outcome;

static unsigned char td_random(void)
{
    td_seed = td_seed * 1103515245ul + 12345ul;
    return (unsigned char)(td_seed >> 16);
}

static void td_load_room(void)
{
    unsigned char x, y, c, monsters = 0, cell;
    for (y = 0; y < TD_H; ++y) {
        for (x = 0; x < TD_W; ++x) {
            c = (unsigned char)td_rooms[td_room][y][x];
            cell = c == '#' ? TD_WALL_CELL : c == 'o' ? TD_TORCH_CELL : c == 'G' ? TD_GATE_CELL : c == 'k' ? TD_KEY_CELL :
                   c == 'h' ? TD_HEART_CELL : c == 'T' ? TD_TREASURE_CELL : TD_FLOOR_CELL;
            if (cell == TD_KEY_CELL && (td_taken[td_room] & 1)) cell = TD_FLOOR_CELL;
            if (cell == TD_HEART_CELL && (td_taken[td_room] & 2)) cell = TD_FLOOR_CELL;
            if (cell == TD_GATE_CELL && (td_taken[td_room] & 4)) cell = TD_FLOOR_CELL;
            td_cells[y * TD_W + x] = cell;
            if ((c == 'e' || c == 'b') && monsters < TD_MONSTERS) {
                if (!(td_slain[td_room] & (1 << monsters))) {
                    td_monster[monsters].x = (short)(x * 8);
                    td_monster[monsters].y = (short)(y * 8);
                    td_monster[monsters].kind = c == 'b';
                    td_monster[monsters].hp = c == 'b' ? tuning[0].bat_hp : tuning[0].slime_hp;
                    td_monster[monsters].on = 1;
                } else td_monster[monsters].on = 0;
                td_monster[monsters].index = monsters;
                ++monsters;
            }
            if (c == 'P' && td_frame == 0) { td_x = (short)(x * 8); td_y = (short)(y * 8); }
        }
    }
    while (monsters < TD_MONSTERS) td_monster[monsters++].on = 0;
    td_dirty = 1;
}

static void td_reset(void)
{
    unsigned char i;
    for (i = 0; i < TD_ROOMS; ++i) { td_taken[i] = 0; td_slain[i] = 0; }
    td_room = 0;
    td_hp = tuning[0].hearts;
    td_key = 0;
    td_score = 0;
    td_frame = 0;
    td_hurt = 0;
    td_swing = 0;
    td_attack = 0;
    td_vx = 0;
    td_vy = 0;
    td_face_x = 0;
    td_face_y = 1;
    td_outcome = 0;
    td_seed = 777ul;
    td_load_room();
    td_frame = 1;
}

static unsigned char td_cell_at(short x, short y)
{
    if (x < 0 || y < 0 || x >= TD_W * 8 || y >= TD_H * 8) return TD_WALL_CELL;
    return td_cells[(y >> 3) * TD_W + (x >> 3)];
}

static int td_solid(short x, short y)
{
    unsigned char c = td_cell_at(x, y);
    return c == TD_WALL_CELL || c == TD_TORCH_CELL || c == TD_GATE_CELL;
}

/* Collision box of an actor: the 6 x 7 pixels inside its 8 x 8 tile. */
static int td_blocked(short x, short y)
{
    return td_solid(x + 1, y + 1) || td_solid(x + 6, y + 1) || td_solid(x + 1, y + 7) || td_solid(x + 6, y + 7);
}

static void td_take(short x, short y)
{
    short px = (short)(x + 4), py = (short)(y + 4);
    unsigned char c = td_cell_at(px, py);
    if (c == TD_KEY_CELL) { td_key = 1; td_taken[td_room] |= 1; td_cells[(py >> 3) * TD_W + (px >> 3)] = TD_FLOOR_CELL; td_score += 25; td_dirty = 1; }
    else if (c == TD_HEART_CELL) {
        if (td_hp < tuning[0].hearts + 2) ++td_hp;
        td_taken[td_room] |= 2;
        td_cells[(py >> 3) * TD_W + (px >> 3)] = TD_FLOOR_CELL;
        td_dirty = 1;
    } else if (c == TD_TREASURE_CELL) { td_score += 1000; td_outcome = 1; }
}

static void td_hurt_player(void)
{
    if (td_hurt) return;
    if (td_hp) --td_hp;
    if (td_hp == 0) { td_outcome = -1; return; }
    td_hurt = tuning[0].hurt_pause;
}

static void td_try_move(signed char dx, signed char dy)
{
    short nx = (short)(td_x + dx), ny = (short)(td_y + dy);
    /* Gate: the key opens it when you walk into it. */
    if (td_key && (td_cell_at(nx + 1, ny + 4) == TD_GATE_CELL || td_cell_at(nx + 6, ny + 4) == TD_GATE_CELL ||
                   td_cell_at(nx + 4, ny + 1) == TD_GATE_CELL || td_cell_at(nx + 4, ny + 7) == TD_GATE_CELL)) {
        unsigned char gx, gy;
        for (gy = 0; gy < TD_H; ++gy)
            for (gx = 0; gx < TD_W; ++gx)
                if (td_cells[gy * TD_W + gx] == TD_GATE_CELL) td_cells[gy * TD_W + gx] = TD_FLOOR_CELL;
        td_taken[td_room] |= 4;
        td_key = 0;
        td_score += 50;
        td_dirty = 1;
    }
    /* Leaving through a gap in the outer wall loads the neighbouring room. */
    if (nx < 0 && (td_room & 1)) { --td_room; td_x = 248; td_load_room(); return; }
    if (nx > 248 && !(td_room & 1)) { ++td_room; td_x = 0; td_load_room(); return; }
    if (ny < 0 && td_room >= 2) { td_room -= 2; td_y = 152; td_load_room(); return; }
    if (ny > 152 && td_room < 2) { td_room += 2; td_y = 0; td_load_room(); return; }
    if (td_blocked(nx, ny)) return;
    td_x = nx;
    td_y = ny;
}

static void td_monsters_step(void)
{
    unsigned char i, r;
    short nx, ny;
    int dx, dy;
    for (i = 0; i < TD_MONSTERS; ++i) {
        CryptMonster *m = &td_monster[i];
        if (!m->on) continue;
        r = td_random();
        nx = m->x;
        ny = m->y;
        if (m->kind) {
            /* Bat: flutters towards the adventurer with jitter, one pixel a frame. */
            if (r & 1) nx += td_x > m->x ? 1 : td_x < m->x ? -1 : 0;
            else ny += td_y > m->y ? 1 : td_y < m->y ? -1 : 0;
            if (r > 240) nx += (r & 2) ? 2 : -2;
        } else if (td_frame & 1) {
            /* Slime: wanders, picking a new direction now and then. */
            switch ((r >> 2) & 3) {
            case 0: nx += 1; break;
            case 1: nx -= 1; break;
            case 2: ny += 1; break;
            default: ny -= 1; break;
            }
        }
        if (!td_blocked(nx, m->y)) m->x = nx;
        if (!td_blocked(m->x, ny)) m->y = ny;
        dx = m->x - td_x;
        dy = m->y - td_y;
        if (dx < 0) dx = -dx;
        if (dy < 0) dy = -dy;
        if (dx < 7 && dy < 7) {
            td_hurt_player();
            if (td_outcome) return;
        }
        /* Sword: the blade covers the tile in front of the adventurer. */
        if (td_attack) {
            dx = m->x - (td_x + td_face_x * 8);
            dy = m->y - (td_y + td_face_y * 8);
            if (dx < 0) dx = -dx;
            if (dy < 0) dy = -dy;
            if (dx < 8 && dy < 8) {
                if (--m->hp == 0) {
                    m->on = 0;
                    td_slain[td_room] |= (unsigned char)(1 << m->index);
                    td_score += m->kind ? 60 : 40;
                } else {
                    m->x += td_face_x * 6;
                    m->y += td_face_y * 6;
                }
                td_attack = 0;
            }
        }
    }
}

/* Advance one frame. td_vx / td_vy (one of them non-zero) move the adventurer; td_swing starts a sword swing. */
static void td_tick(void)
{
    ++td_frame;
    if (td_outcome) return;
    if (td_hurt) --td_hurt;
    if (td_attack) --td_attack;
    if (td_vx || td_vy) {
        td_face_x = td_vx;
        td_face_y = td_vy;
        td_try_move(td_vx, td_vy);
        if (td_frame & 1) td_try_move(td_vx, td_vy);
        td_take(td_x, td_y);
    }
    if (td_swing) {
        td_swing = 0;
        if (!td_attack) td_attack = tuning[0].sword_frames;
    }
    if (td_outcome) return;
    td_monsters_step();
}

#ifdef RETRO_TEST_HOOKS
/* Test hooks of the Tests pane (never compiled into a real build). Each engine exposes the same three things:
 * test_endings, the table of its endings (id strings); test_ending(), the index of the ending reached or -1 while
 * the game goes on; and test_dump(), its observable state as key=value lines that script assertions read. */
#include <stdio.h>
static const char *const test_endings[] = {"win", "lose"};
static int test_ending(void)
{
    return td_outcome > 0 ? 0 : td_outcome < 0 ? 1 : -1;
}
static void test_dump(void)
{
    printf("score=%lu\nhp=%u\nroom=%u\nkey=%u\noutcome=%d\n", td_score, (unsigned)td_hp, (unsigned)td_room, (unsigned)td_key, (int)td_outcome);
}
#endif
#endif
