#ifndef CMS_COMET_ENGINE_H
#define CMS_COMET_ENGINE_H

/* Comet Courier: a side-scrolling platformer (the "SCROLL PLATFORM" archetype). The world is a 96 x 24 tile map (three
 * screens wide, a little taller than the 32 x 20 tile view) that comes from the `level` table of comet.cmdata: one row
 * of text per map row. The courier runs, jumps (tap W for a hop, W again while rising for a high jump, S while rising to
 * cut the jump short), climbs ladders, bounces on springs and shoots a blaster with limited ammunition. Crawlers patrol,
 * drones chase, turrets shoot; spikes and pits hurt. Collect the keycard, open the door and reach the exit.
 *
 * A pure frame stepper like the other real-time engines: comet_tick() advances one frame and every piece of mutable
 * state lives in the one struct `cm`, so a tester can snapshot a game by copying it. The hero is a pixel position plus a
 * vertical speed in 1/16 pixel per frame; moving and falling are resolved one pixel at a time against the tiles, so a
 * fast fall never tunnels through a floor. All tuning (gravity, speeds, ammunition) comes from comet.cmdata through
 * comet_data.h; the enemy types are mirrored in comet.cments for the Entity editor.
 *
 * Map legend: # stone (grass on top), = metal platform, H ladder, ^ spikes, $ gem, K keycard, A ammunition, + health,
 * S spring, F checkpoint flag, L locked door, X exit, P start, c crawler, d drone, t turret. */
#include <string.h>
#include "comet_data.h"

#define CMT_W 96
#define CMT_H 24
#define CMT_VIEW_W 32
#define CMT_VIEW_H 20
#define CMT_TOP 2
#define CMT_FOES 16
#define CMT_SHOTS 3
#define CMT_BOLTS 2
#define CMT_CRAWLER 0
#define CMT_DRONE 1
#define CMT_TURRET 2
#define CMT_MAX_FALL 96

typedef struct {
    short x, y, hx, hy;
    signed char dir;
    unsigned char kind, hp, alive, cool;
} CmtFoe;

typedef struct {
    short x, y;
    signed char dx;
    unsigned char on, life;
} CmtShot;

typedef struct {
    CmtFoe foe[CMT_FOES];
    CmtShot shot[CMT_SHOTS];
    CmtShot bolt[CMT_BOLTS];
    unsigned char taken[(CMT_W * CMT_H) / 8];
    unsigned long score;
    short x, y, vy, vsub, start_x, start_y;
    unsigned short frame, ready, invuln;
    unsigned char cam_x, cam_y, dirty;
    signed char move, face, climb_dir, outcome;
    unsigned char on_ground, climbing, boosted, fire_cool;
    unsigned char hp, lives, ammo, gems, gems_total, key, foes;
    unsigned char want_up, want_down, want_fire;
} CometState;

static CometState cm;

/* ---- the map ---- */

static int cmt_is_taken(int tx, int ty)
{
    int i = ty * CMT_W + tx;
    return (cm.taken[i >> 3] >> (i & 7)) & 1;
}

static void cmt_take(int tx, int ty)
{
    int i = ty * CMT_W + tx;
    cm.taken[i >> 3] = (unsigned char)(cm.taken[i >> 3] | (1 << (i & 7)));
    cm.dirty = 1;
}

/* The tile class at a map cell: collected items and opened doors are air, start and enemy marks are air, and the world
 * edge to the left, right and above is solid stone. Below the map is open air (a fall there costs a life). */
static char cmt_cell(int tx, int ty)
{
    char c;
    if (tx < 0 || tx >= CMT_W || ty < 0) return '#';
    if (ty >= CMT_H) return ' ';
    c = level[ty].row[tx];
    switch (c) {
    case '#': case '=': case 'H': case '^': case 'S': case 'F': case 'X': return c;
    case 'L': case '$': case 'K': case 'A': case '+': return cmt_is_taken(tx, ty) ? ' ' : c;
    default: return ' ';
    }
}

static int cmt_solid(char c)
{
    return c == '#' || c == '=' || c == 'L' || c == 'S';
}

static int cmt_solid_px(int px, int py)
{
    return cmt_solid(cmt_cell(px >> 3, py >> 3));
}

/* The hero box is x+1..x+6 by y..y+15 (a 6 x 16 body inside the 8 x 16 sprite). */
static int cmt_blocked(int x, int y)
{
    return cmt_solid_px(x + 1, y) || cmt_solid_px(x + 6, y) || cmt_solid_px(x + 1, y + 8) || cmt_solid_px(x + 6, y + 8) ||
           cmt_solid_px(x + 1, y + 15) || cmt_solid_px(x + 6, y + 15);
}

static int cmt_ladder_at(int px, int py)
{
    return cmt_cell(px >> 3, py >> 3) == 'H';
}

/* The top cell of a ladder column is a one-way floor: you can stand on it and climb down through it. */
static int cmt_ladder_top(int x, int y)
{
    int row = (y + 16) >> 3;
    if (((y + 16) & 7) != 0) return 0;
    return cmt_cell((x + 4) >> 3, row) == 'H' && cmt_cell((x + 4) >> 3, row - 1) != 'H';
}

static int cmt_overlap(int x0, int y0, int x1, int y1, int bx, int by, int bw, int bh)
{
    return x1 > bx && x0 < bx + bw && y1 > by && y0 < by + bh;
}

/* ---- start, death, damage ---- */

static void cmt_camera_snap(void)
{
    int c = cm.x / 8 - CMT_VIEW_W / 2, r = cm.y / 8 - 8;
    if (c < 0) c = 0;
    if (c > CMT_W - CMT_VIEW_W) c = CMT_W - CMT_VIEW_W;
    if (r < 0) r = 0;
    if (r > CMT_H - CMT_VIEW_H) r = CMT_H - CMT_VIEW_H;
    cm.cam_x = (unsigned char)c;
    cm.cam_y = (unsigned char)r;
    cm.dirty = 1;
}

static void cmt_respawn(void)
{
    unsigned char i;
    cm.x = cm.start_x;
    cm.y = cm.start_y;
    cm.vy = 0;
    cm.vsub = 0;
    cm.move = 0;
    cm.climb_dir = 0;
    cm.climbing = 0;
    cm.boosted = 0;
    cm.on_ground = 0;
    cm.hp = tuning[0].hp;
    cm.invuln = 90;
    cm.ready = 40;
    for (i = 0; i < CMT_SHOTS; ++i) cm.shot[i].on = 0;
    for (i = 0; i < CMT_BOLTS; ++i) cm.bolt[i].on = 0;
    cmt_camera_snap();
}

static void cmt_load(void)
{
    int x, y;
    char c;
    memset(&cm, 0, sizeof cm);
    cm.face = 1;
    for (y = 0; y < CMT_H; ++y) {
        for (x = 0; x < CMT_W; ++x) {
            c = level[y].row[x];
            if (c == '$') ++cm.gems_total;
            if (c == 'P') { cm.start_x = (short)(x * 8); cm.start_y = (short)(y * 8 - 8); }
            if ((c == 'c' || c == 'd' || c == 't') && cm.foes < CMT_FOES) {
                CmtFoe *f = &cm.foe[cm.foes++];
                f->kind = (unsigned char)(c == 'c' ? CMT_CRAWLER : c == 'd' ? CMT_DRONE : CMT_TURRET);
                f->x = f->hx = (short)(x * 8);
                f->y = f->hy = (short)(y * 8);
                f->hp = foes[f->kind].hp;
                f->alive = 1;
                f->dir = (signed char)(f->kind == CMT_CRAWLER ? -1 : 1);
                f->cool = 60;
            }
        }
    }
}

static void comet_reset(void)
{
    cmt_load();
    cm.lives = tuning[0].lives;
    cm.ammo = tuning[0].start_ammo;
    cmt_respawn();
}

static void cmt_lose_life(void)
{
    if (cm.lives) --cm.lives;
    if (cm.lives == 0) { cm.outcome = -1; return; }
    cmt_respawn();
}

static void cmt_hurt(void)
{
    if (cm.invuln || cm.outcome) return;
    if (cm.hp) --cm.hp;
    if (cm.hp == 0) { cmt_lose_life(); return; }
    cm.invuln = tuning[0].invuln;
    cm.vy = -40;
    cm.vsub = 0;
    cm.climbing = 0;
    cm.on_ground = 0;
}

/* ---- input (the key bindings of every backend are the same) ---- */

static void cmt_key(int key)
{
    switch (key) {
    case 'a': case 'A': cm.move = -1; cm.face = -1; if (cm.climbing) { cm.climbing = 0; cm.climb_dir = 0; } break;
    case 'd': case 'D': cm.move = 1; cm.face = 1; if (cm.climbing) { cm.climbing = 0; cm.climb_dir = 0; } break;
    case 'w': case 'W': cm.want_up = 1; break;
    case 's': case 'S': cm.want_down = 1; break;
    case 'x': case 'X': cm.move = 0; cm.climb_dir = 0; break;
    case ' ': case 'e': case 'E': cm.want_fire = 1; break;
    default: break;
    }
}

/* ---- pickups ---- */

static void cmt_pickup(int tx, int ty)
{
    switch (cmt_cell(tx, ty)) {
    case '$': cmt_take(tx, ty); ++cm.gems; cm.score += 50; break;
    case 'K': cmt_take(tx, ty); cm.key = 1; cm.score += 100; break;
    case 'A':
        cmt_take(tx, ty);
        cm.ammo = (unsigned char)(cm.ammo + tuning[0].ammo_pickup > tuning[0].max_ammo ? tuning[0].max_ammo : cm.ammo + tuning[0].ammo_pickup);
        cm.score += 10;
        break;
    case '+':
        cmt_take(tx, ty);
        if (cm.hp < tuning[0].hp) ++cm.hp; else cm.score += 25;
        break;
    case 'F':
        if (!cmt_is_taken(tx, ty)) {
            cmt_take(tx, ty);
            cm.start_x = (short)(tx * 8);
            cm.start_y = (short)(ty * 8 - 8);
        }
        break;
    case 'X':
        cm.outcome = (signed char)(cm.gems == cm.gems_total ? 2 : 1);
        cm.score += 500 + (unsigned long)cm.lives * 100;
        if (cm.outcome == 2) cm.score += 1000;
        break;
    default: break;
    }
}

static void cmt_open_door(int tx)
{
    int ty;
    cm.key = 0;
    cm.score += 100;
    for (ty = 0; ty < CMT_H; ++ty)
        if (level[ty].row[tx] == 'L') cmt_take(tx, ty);
}

/* ---- the courier ---- */

/* Moves one pixel sideways when the way is free; a locked door opens for the keycard. */
static void cmt_step_x(int dir)
{
    int nx = cm.x + dir;
    if (!cmt_blocked(nx, cm.y)) { cm.x = (short)nx; return; }
    if (cm.key) {
        int edge = dir > 0 ? nx + 6 : nx + 1, row;
        for (row = cm.y; row <= cm.y + 15; row += 7) {
            if (cmt_cell(edge >> 3, row >> 3) == 'L') { cmt_open_door(edge >> 3); return; }
        }
    }
}

static void cmt_climb(void)
{
    int step = tuning[0].climb_speed, cx = cm.x + 4;
    cm.vy = 0;
    cm.vsub = 0;
    cm.boosted = 0;
    cm.on_ground = 0;
    if (cm.climb_dir < 0) {
        while (step-- > 0) {
            if (cmt_solid_px(cm.x + 1, cm.y - 1) || cmt_solid_px(cm.x + 6, cm.y - 1)) break;
            --cm.y;
            if (!cmt_ladder_at(cx, cm.y + 15)) {
                /* The feet left the ladder: the courier now stands on its top cell (one pixel per step, so exactly). */
                cm.climbing = 0;
                cm.climb_dir = 0;
                cm.on_ground = 1;
                return;
            }
        }
    } else if (cm.climb_dir > 0) {
        while (step-- > 0) {
            if (cmt_solid_px(cm.x + 1, cm.y + 16) || cmt_solid_px(cm.x + 6, cm.y + 16)) { cm.climbing = 0; cm.climb_dir = 0; cm.on_ground = 1; return; }
            ++cm.y;
            if (!cmt_ladder_at(cx, cm.y + 8) && !cmt_ladder_at(cx, cm.y + 15)) { cm.climbing = 0; cm.climb_dir = 0; return; }
        }
    }
}

static void cmt_hero(void)
{
    int i, cx = cm.x + 4, ground;
    if (cm.want_up) {
        cm.want_up = 0;
        if (cm.climbing) cm.climb_dir = -1;
        else if (cmt_ladder_at(cx, cm.y + 8) || cmt_ladder_at(cx, cm.y + 15)) {
            cm.climbing = 1;
            cm.climb_dir = -1;
            cm.x = (short)(((cx >> 3) << 3));
        } else if (cm.on_ground) {
            cm.vy = (short)-tuning[0].jump_speed;
            cm.vsub = 0;
            cm.on_ground = 0;
            cm.boosted = 0;
        } else if (cm.vy < 0 && !cm.boosted) {
            cm.vy = (short)(cm.vy - tuning[0].boost_speed);
            cm.boosted = 1;
        }
    }
    if (cm.want_down) {
        cm.want_down = 0;
        if (cm.climbing) cm.climb_dir = 1;
        else if (cm.on_ground && cmt_ladder_top(cm.x, cm.y)) {
            cm.climbing = 1;
            cm.climb_dir = 1;
            cm.x = (short)(((cx >> 3) << 3));
            cm.y = (short)(cm.y + 2);
        } else if (!cm.on_ground && cm.vy < 0) cm.vy = (short)(cm.vy / 2);
        else cm.move = 0;
    }
    if (cm.climbing) {
        cmt_climb();
    } else {
        for (i = 0; i < tuning[0].walk_speed && cm.move; ++i) cmt_step_x(cm.move);
        /* gravity, then the vertical move one pixel at a time */
        cm.vy = (short)(cm.vy + tuning[0].gravity);
        if (cm.vy > CMT_MAX_FALL) cm.vy = CMT_MAX_FALL;
        cm.vsub = (short)(cm.vsub + cm.vy);
        ground = 0;
        while (cm.vsub >= 16) {
            cm.vsub = (short)(cm.vsub - 16);
            if (cmt_blocked(cm.x, cm.y + 1) || cmt_ladder_top(cm.x, cm.y)) { ground = 1; break; }
            ++cm.y;
        }
        while (cm.vsub <= -16) {
            cm.vsub = (short)(cm.vsub + 16);
            if (cmt_blocked(cm.x, cm.y - 1)) { cm.vy = 0; cm.vsub = 0; break; }
            --cm.y;
        }
        if (ground) {
            cm.vsub = 0;
            if (cmt_cell((cm.x + 1) >> 3, (cm.y + 16) >> 3) == 'S' || cmt_cell((cm.x + 6) >> 3, (cm.y + 16) >> 3) == 'S') {
                cm.vy = (short)-tuning[0].spring_speed;
                cm.on_ground = 0;
            } else {
                cm.vy = 0;
                cm.on_ground = 1;
                cm.boosted = 0;
            }
        } else {
            cm.on_ground = (unsigned char)(cm.vy >= 0 && (cmt_blocked(cm.x, cm.y + 1) || cmt_ladder_top(cm.x, cm.y)));
            if (cm.on_ground) { cm.vy = 0; cm.boosted = 0; }
        }
    }
    if (cm.y > CMT_H * 8) { cmt_lose_life(); return; }
    for (i = (cm.y + 2) >> 3; i <= (cm.y + 13) >> 3; ++i) {
        cmt_pickup((cm.x + 2) >> 3, i);
        if (((cm.x + 5) >> 3) != ((cm.x + 2) >> 3)) cmt_pickup((cm.x + 5) >> 3, i);
    }
    if (cm.outcome) return;
    /* spikes hurt through the feet */
    if (cmt_cell((cm.x + 1) >> 3, (cm.y + 15) >> 3) == '^' || cmt_cell((cm.x + 6) >> 3, (cm.y + 15) >> 3) == '^') {
        if (((cm.y + 15) & 7) >= 3) cmt_hurt();
    }
}

/* ---- shots, enemies ---- */

static void cmt_shots(void)
{
    unsigned char i, e;
    if (cm.fire_cool) --cm.fire_cool;
    if (cm.want_fire) {
        cm.want_fire = 0;
        if (cm.ammo && !cm.fire_cool) {
            for (i = 0; i < CMT_SHOTS; ++i) {
                if (cm.shot[i].on) continue;
                cm.shot[i].on = 1;
                cm.shot[i].life = 40;
                cm.shot[i].dx = (signed char)(cm.face * tuning[0].shot_speed);
                cm.shot[i].x = (short)(cm.face > 0 ? cm.x + 8 : cm.x - 4);
                cm.shot[i].y = (short)(cm.y + 6);
                --cm.ammo;
                cm.fire_cool = tuning[0].fire_delay;
                break;
            }
        }
    }
    for (i = 0; i < CMT_SHOTS; ++i) {
        if (!cm.shot[i].on) continue;
        cm.shot[i].x = (short)(cm.shot[i].x + cm.shot[i].dx);
        if (--cm.shot[i].life == 0 || cmt_solid_px(cm.shot[i].x + 4, cm.shot[i].y + 4)) { cm.shot[i].on = 0; continue; }
        for (e = 0; e < cm.foes; ++e) {
            CmtFoe *f = &cm.foe[e];
            if (!f->alive || !cmt_overlap(cm.shot[i].x, cm.shot[i].y + 3, cm.shot[i].x + 4, cm.shot[i].y + 5, f->x, f->y, 8, 8)) continue;
            cm.shot[i].on = 0;
            if (--f->hp == 0) { f->alive = 0; cm.score += foes[f->kind].points; }
            break;
        }
    }
}

static void cmt_bolt(short x, short y, signed char dx)
{
    unsigned char i;
    for (i = 0; i < CMT_BOLTS; ++i) {
        if (cm.bolt[i].on) continue;
        cm.bolt[i].on = 1;
        cm.bolt[i].x = x;
        cm.bolt[i].y = y;
        cm.bolt[i].dx = dx;
        cm.bolt[i].life = 120;
        return;
    }
}

static int cmt_near(const CmtFoe *f)
{
    int sx = f->x - cm.cam_x * 8;
    return sx > -48 && sx < CMT_VIEW_W * 8 + 48;
}

static void cmt_foes(void)
{
    unsigned char i;
    int dx, dy, nx, ny, ahead;
    for (i = 0; i < cm.foes; ++i) {
        CmtFoe *f = &cm.foe[i];
        if (!f->alive || !cmt_near(f)) continue;
        dx = cm.x - f->x;
        dy = cm.y + 8 - f->y;
        if (f->kind == CMT_CRAWLER) {
            if ((cm.frame & 1) == 0 || foes[CMT_CRAWLER].speed > 1) {
                ahead = f->dir > 0 ? f->x + 8 : f->x - 1;
                if (cmt_solid_px(ahead, f->y + 4) || !cmt_solid_px(ahead, f->y + 8)) f->dir = (signed char)-f->dir;
                else f->x = (short)(f->x + f->dir);
            }
        } else if (f->kind == CMT_DRONE) {
            if (dx > -96 && dx < 96 && dy > -64 && dy < 64) { nx = dx > 0 ? 1 : dx < 0 ? -1 : 0; ny = dy > 0 ? 1 : dy < 0 ? -1 : 0; }
            else { nx = f->hx > f->x ? 1 : f->hx < f->x ? -1 : 0; ny = f->hy > f->y ? 1 : f->hy < f->y ? -1 : 0; }
            if ((cm.frame & 1) == 0 || foes[CMT_DRONE].speed > 1) {
                if (!cmt_solid_px(f->x + 4 + nx * 5, f->y + 4)) f->x = (short)(f->x + nx);
                if (!cmt_solid_px(f->x + 4, f->y + 4 + ny * 5)) f->y = (short)(f->y + ny);
            }
        } else {
            f->dir = (signed char)(dx < 0 ? -1 : 1);
            if (f->cool) --f->cool;
            if (!f->cool && dx > -120 && dx < 120 && dy > -28 && dy < 28) {
                cmt_bolt((short)(f->x + (f->dir > 0 ? 8 : -4)), (short)(f->y + 2), (signed char)(f->dir * 2));
                f->cool = 70;
            }
        }
        /* contact: stomp a crawler or a drone from above, otherwise it hurts */
        if (cmt_overlap(cm.x + 1, cm.y, cm.x + 7, cm.y + 16, f->x, f->y, 8, 8)) {
            if (f->kind != CMT_TURRET && cm.vy > 0 && cm.y + 16 - f->y <= 8) {
                f->alive = 0;
                cm.score += foes[f->kind].points;
                cm.vy = -40;
                cm.vsub = 0;
                cm.boosted = 0;
            } else cmt_hurt();
        }
    }
    for (i = 0; i < CMT_BOLTS; ++i) {
        if (!cm.bolt[i].on) continue;
        cm.bolt[i].x = (short)(cm.bolt[i].x + cm.bolt[i].dx);
        if (--cm.bolt[i].life == 0 || cmt_solid_px(cm.bolt[i].x + 4, cm.bolt[i].y + 4)) { cm.bolt[i].on = 0; continue; }
        if (cmt_overlap(cm.x + 1, cm.y, cm.x + 7, cm.y + 16, cm.bolt[i].x + 1, cm.bolt[i].y + 3, 5, 2)) { cm.bolt[i].on = 0; cmt_hurt(); }
    }
}

static void cmt_camera(void)
{
    int sx = cm.x - cm.cam_x * 8, sy = cm.y - cm.cam_y * 8;
    if (sx > 152 && cm.cam_x < CMT_W - CMT_VIEW_W) { ++cm.cam_x; cm.dirty = 1; }
    else if (sx < 88 && cm.cam_x > 0) { --cm.cam_x; cm.dirty = 1; }
    if (sy > 104 && cm.cam_y < CMT_H - CMT_VIEW_H) { ++cm.cam_y; cm.dirty = 1; }
    else if (sy < 40 && cm.cam_y > 0) { --cm.cam_y; cm.dirty = 1; }
}

/* Advance one frame; the input handler has set the move, jump, climb and fire requests. */
static void comet_tick(void)
{
    ++cm.frame;
    if (cm.outcome) return;
    if (cm.ready) { --cm.ready; return; }
    if (cm.invuln) --cm.invuln;
    cmt_hero();
    if (cm.outcome) return;
    cmt_shots();
    cmt_foes();
    cmt_camera();
}

#ifdef RETRO_TEST_HOOKS
/* Test hooks of the Tests pane (never compiled into a real build): test_endings, test_ending() and test_dump(), see the
 * other engines. */
#include <stdio.h>
static const char *const test_endings[] = {"win", "perfect", "lose"};
static int test_ending(void)
{
    return cm.outcome == 1 ? 0 : cm.outcome == 2 ? 1 : cm.outcome < 0 ? 2 : -1;
}
static void test_dump(void)
{
    printf("score=%lu\nlives=%u\nhp=%u\nammo=%u\ngems=%u\ngems_total=%u\nkey=%u\nx=%d\ny=%d\ncam=%u\noutcome=%d\n",
           cm.score, (unsigned)cm.lives, (unsigned)cm.hp, (unsigned)cm.ammo, (unsigned)cm.gems, (unsigned)cm.gems_total,
           (unsigned)cm.key, (int)cm.x, (int)cm.y, (unsigned)cm.cam_x, (int)cm.outcome);
}
#endif
#endif
