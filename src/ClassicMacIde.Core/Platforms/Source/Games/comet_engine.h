#ifndef CMS_COMET_ENGINE_H
#define CMS_COMET_ENGINE_H

/* Comet Courier: a side-scrolling platformer (the "SCROLL PLATFORM" archetype). The world is a 96 x 24 tile map (three
 * screens wide, a little taller than the 32 x 20 tile view) that comes from the `level` table of comet.cmdata: one row
 * of text per map row (the last row repeats down to the bottom of the world). The courier runs, jumps (tap W for a hop,
 * W again while rising for a high jump, S while rising to cut the jump short), bounces on springs and shoots a blaster
 * with limited ammunition. Crawlers patrol, drones chase, turrets shoot; spikes and pits hurt. Collect the keycard, open
 * the door and reach the exit.
 *
 * A pure frame stepper like the other real-time engines: comet_tick() advances one frame and every piece of mutable
 * state lives in the one struct `cm`, so a tester can snapshot a game by copying it. The courier is a pixel position plus
 * a vertical speed in 1/16 pixel per frame; moving and falling are resolved one pixel at a time against the tiles, so a
 * fast fall never tunnels through a floor. All tuning (gravity, speeds, ammunition) comes from comet.cmdata through
 * comet_data.h; the enemy types are mirrored in comet.cments for the Entity editor.
 *
 * The code is written to stay small (the Apple II and the C64 have little room): byte sized fields, shared loops, and no
 * printf in the status line.
 *
 * Map legend: # stone (grass on top), = metal platform, ^ spikes, $ gem, K keycard, A ammunition, + health, S spring,
 * F checkpoint flag, L locked door, X exit, P start, c crawler, d drone, t turret. */
#include <string.h>
#include "comet_data.h"

#ifdef __CC65__
#pragma register-vars (on) /* hot loop variables are declared register: smaller and faster code on the 6502 */
#endif

#define CMT_W 96
#define CMT_H 24
#define CMT_VIEW_W 32
#define CMT_VIEW_H 20
#define CMT_TOP 2
#define CMT_FOES 10
#define CMT_PLAYER_SHOTS 3
#define CMT_SHOTS 5 /* three blaster shots, then two turret bolts */
#define CMT_CRAWLER 0
#define CMT_DRONE 1
#define CMT_TURRET 2
#define CMT_MAX_FALL 96

typedef struct {
    short x;
    unsigned char y, kind, hp, cool;
    signed char dir;
} CmtFoe;

typedef struct {
    short x;
    unsigned char y, life;
    signed char dx;
} CmtShot;

typedef struct {
    CmtFoe foe[CMT_FOES];
    CmtShot shot[CMT_SHOTS];
    unsigned char taken[(CMT_W * LEVEL_COUNT + 7) / 8];
    short x, vy, vsub, start_x;
    unsigned short score, frame, ready, invuln;
    unsigned char y, start_y;
    unsigned char cam_x, cam_y, dirty;
    signed char move, face, outcome;
    unsigned char on_ground, boosted, fire_cool;
    unsigned char hp, lives, ammo, gems, gems_total, key, foes;
    unsigned char want_up, want_down, want_fire;
} CometState;

static CometState cm;

/* ---- the map ---- */

static unsigned char cmt_is_taken(unsigned char tx, unsigned char ty)
{
    unsigned i = (unsigned)ty * CMT_W + tx;
    return (unsigned char)((cm.taken[i >> 3] >> (i & 7)) & 1);
}

static void cmt_take(unsigned char tx, unsigned char ty)
{
    unsigned i = (unsigned)ty * CMT_W + tx;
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
    if (ty >= LEVEL_COUNT) ty = LEVEL_COUNT - 1;
    c = level[ty].row[tx];
    if (c == 'c' || c == 'd' || c == 't' || c == 'P' || c == 0) return ' ';
    if ((c == 'L' || c == 'K' || c == '$' || c == 'A' || c == '+') && cmt_is_taken((unsigned char)tx, (unsigned char)ty)) return ' ';
    return c;
}

static unsigned char cmt_solid(int tx, int ty)
{
    char c = cmt_cell(tx, ty);
    return c == '#' || c == '=' || c == 'L' || c == 'S';
}

/* True when the courier's box (x+1..x+6 by y..y+15) at this position touches a solid tile. */
static unsigned char cmt_blocked(int x, int y)
{
    unsigned char tx, ty, last_x = (unsigned char)((x + 6) >> 3), last_y = (unsigned char)((y + 15) >> 3);
    for (tx = (unsigned char)((x + 1) >> 3); tx <= last_x; ++tx)
        for (ty = (unsigned char)(y >> 3); ty <= last_y; ++ty)
            if (cmt_solid(tx, ty)) return 1;
    return 0;
}

/* ---- start, death, damage ---- */

static void cmt_camera(void)
{
    int sx = cm.x - cm.cam_x * 8, sy = cm.y - cm.cam_y * 8;
    if (sx > 152 && cm.cam_x < CMT_W - CMT_VIEW_W) { ++cm.cam_x; cm.dirty = 1; }
    else if (sx < 88 && cm.cam_x > 0) { --cm.cam_x; cm.dirty = 1; }
    if (sy > 104 && cm.cam_y < CMT_H - CMT_VIEW_H) { ++cm.cam_y; cm.dirty = 1; }
    else if (sy < 40 && cm.cam_y > 0) { --cm.cam_y; cm.dirty = 1; }
}

static void cmt_respawn(void)
{
    unsigned char i;
    cm.x = cm.start_x;
    cm.y = cm.start_y;
    cm.vy = 0;
    cm.vsub = 0;
    cm.move = 0;
    cm.boosted = 0;
    cm.on_ground = 0;
    cm.hp = tuning[0].hp;
    cm.invuln = 90;
    cm.ready = 40;
    memset(cm.shot, 0, sizeof cm.shot);
    for (i = 0; i < 80; ++i) cmt_camera();
}

static void comet_reset(void)
{
    register unsigned char x, y;
    unsigned char c;
    register CmtFoe *f;
    memset(&cm, 0, sizeof cm);
    cm.face = 1;
    for (y = 0; y < LEVEL_COUNT; ++y) {
        for (x = 0; x < CMT_W; ++x) {
            c = (unsigned char)level[y].row[x];
            if (c == '$') ++cm.gems_total;
            else if (c == 'P') { cm.start_x = (short)(x * 8); cm.start_y = (unsigned char)(y * 8 - 8); }
            else if ((c == 'c' || c == 'd' || c == 't') && cm.foes < CMT_FOES) {
                f = &cm.foe[cm.foes++];
                f->kind = (unsigned char)(c == 'c' ? CMT_CRAWLER : c == 'd' ? CMT_DRONE : CMT_TURRET);
                f->x = (short)(x * 8);
                f->y = (unsigned char)(y * 8);
                f->hp = foes[f->kind].hp;
                f->dir = (signed char)(f->kind == CMT_CRAWLER ? -1 : 1);
                f->cool = 60;
            }
        }
    }
    cm.lives = tuning[0].lives;
    cm.ammo = tuning[0].start_ammo;
    cmt_respawn();
}

static void cmt_lose_life(void)
{
    if (cm.lives) --cm.lives;
    if (cm.lives == 0) cm.outcome = -1;
    else cmt_respawn();
}

static void cmt_hurt(void)
{
    if (cm.invuln || cm.outcome) return;
    if (cm.hp) --cm.hp;
    if (cm.hp == 0) { cmt_lose_life(); return; }
    cm.invuln = tuning[0].invuln;
    cm.vy = -40;
    cm.vsub = 0;
    cm.on_ground = 0;
}

/* ---- input (the key bindings of every backend are the same) ---- */

#ifdef RETRO_A2_LCX
#pragma code-name (push, "LCX")
#endif
static void cmt_key(int key)
{
    switch (key) {
    case 'a': case 'A': cm.move = -1; cm.face = -1; break;
    case 'd': case 'D': cm.move = 1; cm.face = 1; break;
    case 'w': case 'W': cm.want_up = 1; break;
    case 's': case 'S': cm.want_down = 1; break;
    case 'x': case 'X': cm.move = 0; break;
    case ' ': case 'e': case 'E': cm.want_fire = 1; break;
    default: break;
    }
}
#ifdef RETRO_A2_LCX
#pragma code-name (pop)
#endif

/* ---- pickups ---- */

/* On the Apple II (128 KB) a few functions live in the Language Card (segment LCX, the 465 bytes the graphics backend leaves
 * free there), which gives the program 465 more bytes; see retro_gfx_apple2.c. */
#ifdef RETRO_A2_LCX
#pragma code-name (push, "LCX")
#endif
static void cmt_pickup(unsigned char tx, unsigned char ty)
{
    char c = cmt_cell(tx, ty);
    if (c == '$') { ++cm.gems; cm.score += 50; }
    else if (c == 'K') { cm.key = 1; cm.score += 100; }
    else if (c == 'A') {
        cm.ammo = (unsigned char)(cm.ammo + tuning[0].ammo_pickup);
        if (cm.ammo > tuning[0].max_ammo) cm.ammo = tuning[0].max_ammo;
        cm.score += 10;
    } else if (c == '+') {
        if (cm.hp < tuning[0].hp) ++cm.hp; else cm.score += 25;
    } else if (c == 'F') {
        if (cmt_is_taken(tx, ty)) return;
        cm.start_x = (short)(tx * 8);
        cm.start_y = (unsigned char)(ty * 8 - 8);
    } else if (c == 'X') {
        cm.outcome = (signed char)(cm.gems == cm.gems_total ? 2 : 1);
        cm.score += 500 + (unsigned short)cm.lives * 100 + (cm.outcome == 2 ? 1000 : 0);
        return;
    } else return;
    cmt_take(tx, ty);
}

#ifdef RETRO_A2_LCX
#pragma code-name (pop)
#endif

/* ---- the courier ---- */

/* Moves one pixel sideways when the way is free; a locked door opens for the keycard. */
static void cmt_step_x(signed char dir)
{
    int nx = cm.x + dir, edge, ty;
    if (!cmt_blocked(nx, cm.y)) { cm.x = (short)nx; return; }
    if (!cm.key) return;
    edge = (dir > 0 ? nx + 6 : nx + 1) >> 3;
    for (ty = 0; ty < LEVEL_COUNT; ++ty) {
        if (cmt_cell(edge, ty) != 'L') continue;
        /* the door is a column of L tiles: open all of it (the key is used up by the first) */
        for (ty = 0; ty < LEVEL_COUNT; ++ty) if (level[ty].row[edge] == 'L') cmt_take((unsigned char)edge, (unsigned char)ty);
        cm.key = 0;
        cm.score += 100;
        return;
    }
}

static void cmt_hero(void)
{
    register unsigned char i;
    unsigned char ground = 0, ty, tx;
    if (cm.want_up) {
        cm.want_up = 0;
        if (cm.on_ground) {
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
        if (!cm.on_ground && cm.vy < 0) cm.vy = (short)(cm.vy / 2);
        else cm.move = 0;
    }
    for (i = 0; i < tuning[0].walk_speed && cm.move; ++i) cmt_step_x(cm.move);
    /* gravity, then the vertical move one pixel at a time */
    cm.vy = (short)(cm.vy + tuning[0].gravity);
    if (cm.vy > CMT_MAX_FALL) cm.vy = CMT_MAX_FALL;
    cm.vsub = (short)(cm.vsub + cm.vy);
    while (cm.vsub >= 16) {
        cm.vsub = (short)(cm.vsub - 16);
        if (cmt_blocked(cm.x, cm.y + 1)) { ground = 1; break; }
        ++cm.y;
    }
    while (cm.vsub <= -16) {
        cm.vsub = (short)(cm.vsub + 16);
        if (cmt_blocked(cm.x, cm.y - 1)) { cm.vy = 0; cm.vsub = 0; break; }
        --cm.y;
    }
    if (!ground) ground = (unsigned char)(cm.vy >= 0 && cmt_blocked(cm.x, cm.y + 1));
    cm.on_ground = ground;
    if (ground) {
        cm.vsub = 0;
        cm.boosted = 0;
        if (cmt_cell((cm.x + 1) >> 3, (cm.y + 16) >> 3) == 'S' || cmt_cell((cm.x + 6) >> 3, (cm.y + 16) >> 3) == 'S') {
            cm.vy = (short)-tuning[0].spring_speed;
            cm.on_ground = 0;
        } else cm.vy = 0;
    }
    if (cm.y > CMT_H * 8) { cmt_lose_life(); return; }
    ty = (unsigned char)((cm.y + 13) >> 3);
    for (i = (unsigned char)((cm.y + 2) >> 3); i <= ty; ++i)
        for (tx = (unsigned char)((cm.x + 2) >> 3); tx <= (unsigned char)((cm.x + 5) >> 3); ++tx) cmt_pickup(tx, i);
    if (cm.outcome) return;
    /* spikes hurt through the feet */
    if (((cm.y + 15) & 7) >= 3 && (cmt_cell((cm.x + 1) >> 3, (cm.y + 15) >> 3) == '^' || cmt_cell((cm.x + 6) >> 3, (cm.y + 15) >> 3) == '^')) cmt_hurt();
}

/* ---- shots, enemies ---- */

/* Shots 0..2 are the courier's, 3..4 come from turrets. A shot moves, ends on stone and hits what it meets. */
static void cmt_shots(void)
{
    register unsigned char i, e;
    int dx, dy;
    register CmtShot *s;
    CmtFoe *f;
    if (cm.fire_cool) --cm.fire_cool;
    if (cm.want_fire) {
        cm.want_fire = 0;
        if (cm.ammo && !cm.fire_cool) {
            for (i = 0; i < CMT_PLAYER_SHOTS; ++i) {
                s = &cm.shot[i];
                if (s->life) continue;
                s->life = 40;
                s->dx = (signed char)(cm.face * tuning[0].shot_speed);
                s->x = (short)(cm.face > 0 ? cm.x + 8 : cm.x - 4);
                s->y = (unsigned char)(cm.y + 6);
                --cm.ammo;
                cm.fire_cool = tuning[0].fire_delay;
                break;
            }
        }
    }
    for (i = 0; i < CMT_SHOTS; ++i) {
        s = &cm.shot[i];
        if (!s->life) continue;
        s->x = (short)(s->x + s->dx);
        --s->life;
        if (cmt_solid((s->x + 4) >> 3, (s->y + 4) >> 3)) s->life = 0;
        if (!s->life) continue;
        if (i >= CMT_PLAYER_SHOTS) {
            dx = s->x + 2 - cm.x - 4;
            dy = s->y + 4 - cm.y - 8;
            if (dx > -6 && dx < 6 && dy > -9 && dy < 9) { s->life = 0; cmt_hurt(); }
            continue;
        }
        for (e = 0; e < cm.foes; ++e) {
            f = &cm.foe[e];
            dx = s->x - f->x;
            dy = (int)s->y - f->y;
            if (!f->hp || dx <= -6 || dx >= 6 || dy <= -6 || dy >= 6) continue;
            s->life = 0;
            if (--f->hp == 0) cm.score += foes[f->kind].points;
            break;
        }
    }
}

static signed char cmt_sign(int v)
{
    return (signed char)(v > 0 ? 1 : v < 0 ? -1 : 0);
}

static void cmt_foes(void)
{
    register unsigned char i;
    unsigned char k;
    int dx, dy, ahead;
    register CmtFoe *f;
    CmtShot *s;
    for (i = 0; i < cm.foes; ++i) {
        f = &cm.foe[i];
        dx = cm.x + 4 - f->x - 4;
        if (!f->hp || dx < -130 || dx > 130) continue;
        dy = cm.y + 8 - f->y - 4;
        k = f->kind;
        if (k == CMT_CRAWLER) {
            if (!(cm.frame & 1)) {
                ahead = f->dir > 0 ? f->x + 8 : f->x - 1;
                if (cmt_solid(ahead >> 3, (f->y + 4) >> 3) || !cmt_solid(ahead >> 3, (f->y + 8) >> 3)) f->dir = (signed char)-f->dir;
                else f->x = (short)(f->x + f->dir);
            }
        } else if (k == CMT_DRONE) {
            if (!(cm.frame & 1) && dx > -96 && dx < 96 && dy > -64 && dy < 64) {
                f->x = (short)(f->x + cmt_sign(dx));
                f->y = (unsigned char)(f->y + cmt_sign(dy));
            }
        } else {
            f->dir = (signed char)(dx < 0 ? -1 : 1);
            if (f->cool) --f->cool;
            else if (dx > -120 && dx < 120 && dy > -28 && dy < 28) {
                for (k = CMT_PLAYER_SHOTS; k < CMT_SHOTS; ++k) {
                    s = &cm.shot[k];
                    if (s->life) continue;
                    s->life = 120;
                    s->dx = (signed char)(f->dir * 2);
                    s->x = (short)(f->x + (f->dir > 0 ? 8 : -4));
                    s->y = (unsigned char)(f->y + 2);
                    f->cool = 70;
                    break;
                }
            }
            k = CMT_TURRET;
        }
        /* contact: stomp a crawler or a drone from above, otherwise it hurts */
        if (dx > -7 && dx < 7 && dy < 12 && dy > (k != CMT_TURRET && cm.vy > 0 ? -17 : -12)) {
            if (k != CMT_TURRET && cm.vy > 0 && dy < -4) {
                f->hp = 0;
                cm.score += foes[k].points;
                cm.vy = -40;
                cm.vsub = 0;
                cm.boosted = 0;
            } else cmt_hurt();
        }
    }
}

/* Advance one frame; the input handler has set the move, jump and fire requests. */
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
    printf("score=%u\nlives=%u\nhp=%u\nammo=%u\ngems=%u\ngems_total=%u\nkey=%u\nx=%d\ny=%d\ncam=%u\noutcome=%d\n",
           (unsigned)cm.score, (unsigned)cm.lives, (unsigned)cm.hp, (unsigned)cm.ammo, (unsigned)cm.gems, (unsigned)cm.gems_total,
           (unsigned)cm.key, (int)cm.x, (int)cm.y, (unsigned)cm.cam_x, (int)cm.outcome);
}
#endif
#endif
