#ifndef CMS_PINBALL_ENGINE_H
#define CMS_PINBALL_ENGINE_H

/* Orbit Pinball: a vertically scrolling pinball table (the "PINBALL" archetype). The table is 24 x 72 cells (192 x 576
 * pixels, three screens high) and the view follows the ball. Everything that moves is integer physics in 8.8 fixed point
 * (positions and speeds are long values in 1/256 pixel, speeds per frame), so a game is deterministic: the same keys on
 * the same frame numbers always give the same game.
 *
 * The table is data (pinball.cmdata, header pinball_data.h):
 *   rows     the tile map, one 24 character string per row (' ' felt, '.' felt with a star, '#' solid, 'W' wall, '|' rail)
 *   segs     line segments: walls, rails, slingshot faces, drop targets and the one-way gate (the shapes the ball bounces off)
 *   bumpers  circles; lanes: rectangles that sense the ball; flippers: pivots
 *   tuning, scores and the bonus table.
 * The map is what is drawn and the segments are what bounces the ball; the tile map was made from the segments, so both
 * describe the same table (edit both when you move a wall). Slingshots, targets, bumpers and lane lights are drawn from
 * their own tables.
 *
 * Physics: each frame is cut into tuning[0].substeps steps. In a step the ball moves by its speed / substeps and is pushed
 * out of every segment and circle it overlaps (closest point on the segment, radius PIN_R); its speed is reflected about
 * the contact normal with the restitution of the surface and, for bumpers, slingshots and a flipper that swings up, gets a
 * kick. A step never moves the ball further than its radius, so it cannot tunnel through a thin wall. Flippers are segments
 * whose angle moves in quarter steps; the speed of the flipper surface at the contact point is added to the bounce while
 * it swings up.
 *
 * The engine is a pure frame stepper like the other real-time engines: pin_tick() advances one frame and the view reads
 * the state. pin_flip_left() and pin_flip_right() latch a flipper up for tuning[0].flip_hold frames (so key repeat keeps it
 * up), pin_plunge() charges the plunger while it is held, pin_nudge() shakes the table (too many nudges tilt it). */
#include <string.h>
#include "pinball_data.h"

#define PIN_COLS 24
#define PIN_ROWS 72
#define PIN_WORLD_H (PIN_ROWS * 8)
#define PIN_R 3
#define PIN_MAXV 2816L
#define PIN_FLIP_UP 24
#define PIN_BUMPS 6
#define PIN_TARGETS 3
#define PIN_TOP_LANES 3
#define PIN_MULT_MAX 5
#define PIN_BONUS_MAX 9
#define PIN_PLUNGE_X 178
#define PIN_PLUNGE_Y 545
#define PIN_DRAIN_Y 568
#define PIN_BONUS_FRAMES 90

/* segment kinds (segs.kind) */
#define PIN_K_WALL 0
#define PIN_K_RAIL 1
#define PIN_K_SLING_L 2
#define PIN_K_SLING_R 3
#define PIN_K_TARGET 4
#define PIN_K_GATE 5
/* lane kinds (lanes.kind) */
#define PIN_L_TOP 0
#define PIN_L_ORBIT 1
#define PIN_L_BONUS 2

/* game states */
#define PIN_WAIT 0
#define PIN_PLAY 1
#define PIN_BONUS 2
#define PIN_OVER 3

/* sound events (pin_sfx, read and cleared by the view) */
#define PIN_SFX_NONE 0
#define PIN_SFX_FLIP 1
#define PIN_SFX_BUMP 2
#define PIN_SFX_SLING 3
#define PIN_SFX_TARGET 4
#define PIN_SFX_LANE 5
#define PIN_SFX_LAUNCH 6
#define PIN_SFX_DRAIN 7
#define PIN_SFX_BONUS 8
#define PIN_SFX_TILT 9

/* status messages */
#define PIN_MSG_NONE 0
#define PIN_MSG_SKILL 1
#define PIN_MSG_SAVED 2
#define PIN_MSG_TILT 3
#define PIN_MSG_MULT 4
#define PIN_MSG_BANK 5
#define PIN_MSG_ORBIT 6

/* tile ids written to the map; the view (pinball_gfx.h) gives them their art */
enum {
    PIN_T_FELT, PIN_T_STAR, PIN_T_SOLID, PIN_T_WALL, PIN_T_RAIL, PIN_T_SLING, PIN_T_SLING_LIT, PIN_T_TARGET_UP,
    PIN_T_TARGET_DOWN, PIN_T_LANE_OFF, PIN_T_LANE_ON, PIN_T_ORBIT_OFF, PIN_T_ORBIT_ON, PIN_T_BONUS_OFF, PIN_T_BONUS_ON,
    PIN_T_BUMP /* 4 unlit tiles (top left, top right, bottom left, bottom right), then 4 lit */
};

static unsigned char pin_map[PIN_COLS * PIN_ROWS];
static long pin_x, pin_y, pin_vx, pin_vy, pin_t;
static unsigned char pin_state, pin_ball, pin_charge, pin_plunge_hold, pin_left_hold, pin_right_hold, pin_mult, pin_bonus_idx;
static unsigned char pin_fl_pos[2], pin_fl_up[2];
static unsigned char pin_bump_lit[PIN_BUMPS], pin_sling_lit[2], pin_target_up[PIN_TARGETS], pin_lane_lit[PIN_TOP_LANES];
static unsigned char pin_bump_hits, pin_nudges, pin_tilt, pin_skill, pin_skill_lock, pin_orbit_cd, pin_bonus_cd, pin_rollover;
static unsigned char pin_sfx, pin_msg, pin_stuck_dir, pin_cam_row, pin_dirty;
static unsigned short pin_frame, pin_timer, pin_save, pin_skill_left, pin_msg_timer, pin_nudge_decay, pin_stuck;
static unsigned long pin_score, pin_last_bonus;
static signed char pin_outcome;
static unsigned char pin_quit;

/* Flipper tip offset in pixels for the seven whole angle steps (rest .. up); in between the engine interpolates. */
#if defined(RETRO_PIN_FLIP_TABLE) && PIN_FLIP_UP == 24
/* Quarter-step offsets use the same signed truncation as the original interpolation. */
static const signed char pin_fx[25] = {22, 22, 22, 22, 23, 23, 23, 23, 24, 24, 24, 24, 24, 24, 24, 24, 24, 23, 23, 23, 23, 22, 22, 22, 22};
static const signed char pin_fy[25] = {10, 9, 8, 7, 7, 6, 5, 4, 3, 2, 1, 0, 0, 0, -1, -2, -3, -4, -5, -6, -7, -7, -8, -9, -10};
#else
static const signed char pin_fdx[7] = {22, 23, 24, 24, 24, 23, 22};
static const signed char pin_fdy[7] = {10, 7, 3, 0, -3, -7, -10};
#endif

static unsigned long pin_isqrt(unsigned long n)
{
    unsigned long root = 0, bit = 1UL << 30;
    while (bit > n) bit >>= 2;
    while (bit) {
        if (n >= root + bit) { n -= root + bit; root = (root >> 1) + bit; }
        else root >>= 1;
        bit >>= 2;
    }
    return root;
}

static void pin_set(int col, int row, unsigned char id)
{
    if (col < 0 || row < 0 || col >= PIN_COLS || row >= PIN_ROWS) return;
    if (pin_map[row * PIN_COLS + col] != id) {
        pin_map[row * PIN_COLS + col] = id;
        pin_dirty = 1;
    }
}

static void pin_set_sling(unsigned char i, unsigned char lit)
{
    unsigned char k;
    int n, step, ax, ay, bx, by, dx, dy, len;
    for (k = 0; k < SEGS_COUNT; ++k) {
        if (segs[k].kind != (i ? PIN_K_SLING_R : PIN_K_SLING_L)) continue;
        ax = segs[k].x1; ay = segs[k].y1; bx = segs[k].x2; by = segs[k].y2;
        dx = bx - ax; dy = by - ay;
        len = dx < 0 ? -dx : dx;
        if ((dy < 0 ? -dy : dy) > len) len = dy < 0 ? -dy : dy;
        n = len / 3 + 1;
        for (step = 0; step <= n; ++step)
            pin_set((ax + dx * step / n) >> 3, (ay + dy * step / n) >> 3, lit ? PIN_T_SLING_LIT : PIN_T_SLING);
    }
}

static void pin_show_targets(void)
{
    unsigned char k;
    for (k = 0; k < SEGS_COUNT; ++k)
        if (segs[k].kind == PIN_K_TARGET) pin_set(segs[k].x1 >> 3, segs[k].y1 >> 3, pin_target_up[segs[k].arg] ? PIN_T_TARGET_UP : PIN_T_TARGET_DOWN);
}

static void pin_show_lanes(void)
{
    unsigned char k;
    unsigned char lit;
    for (k = 0; k < LANES_COUNT; ++k) {
        lit = lanes[k].kind == PIN_L_TOP ? pin_lane_lit[lanes[k].arg] : (unsigned char)(lanes[k].kind == PIN_L_ORBIT ? pin_orbit_cd > 0 : pin_bonus_cd > 0);
        pin_set((lanes[k].x + lanes[k].w / 2) >> 3, (lanes[k].y + lanes[k].h / 2) >> 3,
                lanes[k].kind == PIN_L_TOP ? (lit ? PIN_T_LANE_ON : PIN_T_LANE_OFF) :
                lanes[k].kind == PIN_L_ORBIT ? (lit ? PIN_T_ORBIT_ON : PIN_T_ORBIT_OFF) : (lit ? PIN_T_BONUS_ON : PIN_T_BONUS_OFF));
    }
}

static void pin_show_bumper(unsigned char i)
{
    int col = (bumpers[i].x - 8) >> 3, row = (bumpers[i].y - 8) >> 3, base = PIN_T_BUMP + (pin_bump_lit[i] ? 4 : 0);
    pin_set(col, row, (unsigned char)base);
    pin_set(col + 1, row, (unsigned char)(base + 1));
    pin_set(col, row + 1, (unsigned char)(base + 2));
    pin_set(col + 1, row + 1, (unsigned char)(base + 3));
}

/* Builds the tile map from the rows table and puts the table's objects on it. */
static void pin_build_map(void)
{
    int row, col;
    unsigned char c, i;
    for (row = 0; row < PIN_ROWS; ++row) {
        for (col = 0; col < PIN_COLS; ++col) {
            c = (unsigned char)rows[row].cells[col];
            pin_map[row * PIN_COLS + col] = c == '#' ? PIN_T_SOLID : c == 'W' ? PIN_T_WALL : c == '|' ? PIN_T_RAIL :
                c == '.' ? PIN_T_STAR : PIN_T_FELT;
        }
    }
    for (i = 0; i < PIN_BUMPS; ++i) pin_show_bumper(i);
    pin_set_sling(0, 0);
    pin_set_sling(1, 0);
    pin_show_targets();
    pin_show_lanes();
    pin_dirty = 1;
}

static void pin_new_ball(void)
{
    unsigned char i;
    pin_state = PIN_WAIT;
    pin_x = (long)PIN_PLUNGE_X * 256;
    pin_y = (long)PIN_PLUNGE_Y * 256;
    pin_vx = 0;
    pin_vy = 0;
    pin_charge = 0;
    pin_plunge_hold = 0;
    pin_left_hold = 0;
    pin_right_hold = 0;
    pin_fl_pos[0] = 0;
    pin_fl_pos[1] = 0;
    pin_tilt = 0;
    pin_nudges = 0;
    pin_skill_lock = 255;
    pin_stuck = 0;
    pin_msg = PIN_MSG_NONE;
    if (pin_ball == 0) pin_ball = 1;
    for (i = 0; i < PIN_TARGETS; ++i) pin_target_up[i] = 1;
    for (i = 0; i < PIN_TOP_LANES; ++i) pin_lane_lit[i] = 0;
    pin_show_targets();
    pin_show_lanes();
}

static void pin_reset(void)
{
    unsigned char i;
    pin_frame = 0;
    pin_score = 0;
    pin_ball = 1;
    pin_mult = 1;
    pin_bonus_idx = 0;
    pin_bump_hits = 0;
    pin_outcome = 0;
    pin_quit = 0;
    pin_save = 0;
    pin_skill = 0;
    pin_skill_left = 0;
    pin_orbit_cd = 0;
    pin_bonus_cd = 0;
    pin_rollover = 0;
    pin_timer = 0;
    pin_last_bonus = 0;
    pin_sfx = PIN_SFX_NONE;
    pin_nudge_decay = 0;
    pin_stuck_dir = 0;
    for (i = 0; i < PIN_BUMPS; ++i) pin_bump_lit[i] = 0;
    pin_sling_lit[0] = 0;
    pin_sling_lit[1] = 0;
    pin_build_map();
    pin_new_ball();
    pin_cam_row = PIN_ROWS - 23;
    pin_dirty = 1;
}

/* ---- input ---- */

static void pin_flip_left(void) { pin_left_hold = tuning[0].flip_hold; }

static void pin_flip_right(void) { pin_right_hold = tuning[0].flip_hold; }

static void pin_plunge(void) { pin_plunge_hold = tuning[0].plunge_hold; }

static void pin_nudge(void)
{
    if (pin_state != PIN_PLAY || pin_tilt) return;
    ++pin_nudges;
    pin_nudge_decay = 150;
    pin_stuck_dir ^= 1;
    pin_vx += pin_stuck_dir ? 160 : -160;
    pin_vy -= 220;
    if (pin_nudges >= tuning[0].tilt_limit) {
        pin_tilt = 1;
        pin_msg = PIN_MSG_TILT;
        pin_msg_timer = 200;
        pin_sfx = PIN_SFX_TILT;
    }
}

/* ---- scoring ---- */

static void pin_add_bonus(unsigned char steps)
{
    if (pin_bonus_idx + steps > PIN_BONUS_MAX) pin_bonus_idx = PIN_BONUS_MAX;
    else pin_bonus_idx = (unsigned char)(pin_bonus_idx + steps);
}

static void pin_say(unsigned char msg)
{
    pin_msg = msg;
    pin_msg_timer = 120;
}

/* ---- collisions ---- */

/* Pushes the ball out of the segment a-b (pixels) and bounces it. Returns 1 on contact. pin_t is the contact position
 * along the segment (0..256). surf is the vertical speed of the segment surface at the far end (a flipper swinging up is negative), kick
 * the extra speed along the normal, rest the restitution (0..256). */
static int pin_hit_seg(int ax, int ay, int bx, int by, int rest, long kick, long surf, int oneway)
{
    long abx = (long)bx - ax, aby = (long)by - ay, len2, num, t, dx, dy, d2, dist, nx, ny, vn, delta, rvy;
    int px = (int)(pin_x / 256), py = (int)(pin_y / 256), lo, hi;
    lo = ax < bx ? ax : bx;
    hi = ax < bx ? bx : ax;
    if (px < lo - PIN_R - 2 || px > hi + PIN_R + 2) return 0;
    lo = ay < by ? ay : by;
    hi = ay < by ? by : ay;
    if (py < lo - PIN_R - 2 || py > hi + PIN_R + 2) return 0;
    /* A one-way segment (the gate) only stops a ball that is on its left side as seen from a towards b. */
    if (oneway && abx * (pin_y - (long)ay * 256) - aby * (pin_x - (long)ax * 256) <= 0) return 0;
    len2 = abx * abx + aby * aby;
    if (len2 == 0) { t = 0; }
    else {
        num = (pin_x - (long)ax * 256) * abx + (pin_y - (long)ay * 256) * aby;
        t = num / len2;
        if (t < 0) t = 0;
        if (t > 256) t = 256;
    }
    dx = pin_x - ((long)ax * 256 + abx * t);
    dy = pin_y - ((long)ay * 256 + aby * t);
    if (dx > 2048 || dx < -2048 || dy > 2048 || dy < -2048) return 0;
    d2 = dx * dx + dy * dy;
    if (d2 >= (long)PIN_R * 256 * PIN_R * 256) return 0;
    dist = (long)pin_isqrt((unsigned long)d2);
    if (dist < 1) { nx = 0; ny = -256; dist = 0; }
    else { nx = dx * 256 / dist; ny = dy * 256 / dist; }
    pin_x += nx * ((long)PIN_R * 256 - dist) / 256;
    pin_y += ny * ((long)PIN_R * 256 - dist) / 256;
    surf = surf * t / 256;
    rvy = pin_vy - surf;
    vn = (pin_vx * nx + rvy * ny) / 256;
    if (vn < 0) {
        if (-vn < 90) rest = 0;
        delta = vn * (256 + rest) / 256;
        pin_vx -= delta * nx / 256;
        pin_vy -= delta * ny / 256;
    }
    if (kick) {
        pin_vx += kick * nx / 256;
        pin_vy += kick * ny / 256;
    }
    pin_t = t;
    return 1;
}

static void pin_hit_bumper(unsigned char i)
{
    long dx = pin_x - (long)bumpers[i].x * 256, dy = pin_y - (long)bumpers[i].y * 256, d2, dist, nx, ny, vn, reach;
    reach = ((long)bumpers[i].r + PIN_R) * 256;
    if (dx > reach || dx < -reach || dy > reach || dy < -reach) return;
    d2 = dx * dx + dy * dy;
    if (d2 >= reach * reach) return;
    dist = (long)pin_isqrt((unsigned long)d2);
    if (dist < 1) { nx = 0; ny = -256; dist = 0; }
    else { nx = dx * 256 / dist; ny = dy * 256 / dist; }
    pin_x += nx * (reach - dist) / 256;
    pin_y += ny * (reach - dist) / 256;
    vn = (pin_vx * nx + pin_vy * ny) / 256;
    if (vn < 0) {
        pin_vx -= vn * nx / 256;
        pin_vy -= vn * ny / 256;
    }
    pin_vx += (long)tuning[0].bumper_kick * nx / 256;
    pin_vy += (long)tuning[0].bumper_kick * ny / 256;
    if (pin_bump_lit[i] == 0) {
        pin_bump_lit[i] = 8;
        pin_show_bumper(i);
        pin_score += (unsigned long)scores[0].bumper * pin_mult;
        if (++pin_bump_hits % 5 == 0) pin_add_bonus(1);
        pin_sfx = PIN_SFX_BUMP;
        pin_skill_left = 0;
    }
}

static void pin_flipper_pose(unsigned char side, int *tx, int *ty)
{
#if defined(RETRO_PIN_FLIP_TABLE) && PIN_FLIP_UP == 24
    int dx = pin_fx[pin_fl_pos[side]], dy = pin_fy[pin_fl_pos[side]];
#else
    int i = pin_fl_pos[side] >> 2, f = pin_fl_pos[side] & 3, dx, dy;
    if (f == 0) { dx = pin_fdx[i]; dy = pin_fdy[i]; }
    else {
        dx = (pin_fdx[i] * (4 - f) + pin_fdx[i + 1] * f) / 4;
        dy = (pin_fdy[i] * (4 - f) + pin_fdy[i + 1] * f) / 4;
    }
#endif
    *tx = flippers[side].x + (side ? -dx : dx);
    *ty = flippers[side].y + dy;
}

static void pin_target_hit(unsigned char k)
{
    unsigned char i, all = 1;
    if (!pin_target_up[segs[k].arg]) return;
    pin_target_up[segs[k].arg] = 0;
    pin_show_targets();
    pin_score += (unsigned long)scores[0].target * pin_mult;
    pin_add_bonus(1);
    pin_sfx = PIN_SFX_TARGET;
    for (i = 0; i < PIN_TARGETS; ++i) if (pin_target_up[i]) all = 0;
    if (all) {
        pin_score += (unsigned long)scores[0].bank * pin_mult;
        pin_add_bonus(2);
        if (pin_mult < PIN_MULT_MAX) ++pin_mult;
        pin_say(PIN_MSG_BANK);
        for (i = 0; i < PIN_TARGETS; ++i) pin_target_up[i] = 1;
        pin_show_targets();
    }
}

static void pin_collide(unsigned char sub)
{
    unsigned char k, s;
    int tx, ty;
    long surf;
    for (k = 0; k < SEGS_COUNT; ++k) {
        if (segs[k].kind == PIN_K_TARGET && !pin_target_up[segs[k].arg]) continue;
        if (pin_hit_seg(segs[k].x1, segs[k].y1, segs[k].x2, segs[k].y2, tuning[0].wall_rest,
                        segs[k].kind == PIN_K_SLING_L || segs[k].kind == PIN_K_SLING_R ? (long)tuning[0].sling_kick : 0L, 0L, segs[k].kind == PIN_K_GATE)) {
            if (segs[k].kind == PIN_K_SLING_L || segs[k].kind == PIN_K_SLING_R) {
                s = segs[k].kind == PIN_K_SLING_R;
                if (pin_sling_lit[s] == 0) {
                    pin_sling_lit[s] = 8;
                    pin_set_sling(s, 1);
                    pin_score += (unsigned long)scores[0].sling * pin_mult;
                    pin_sfx = PIN_SFX_SLING;
                }
            } else if (segs[k].kind == PIN_K_TARGET) pin_target_hit(k);
        }
    }
    for (k = 0; k < PIN_BUMPS; ++k) pin_hit_bumper(k);
    for (s = 0; s < 2; ++s) {
        pin_flipper_pose(s, &tx, &ty);
        /* A flipper that swings up carries the ball: its surface speed grows with the distance from the pivot. */
        surf = pin_fl_up[s] ? -(long)1700 * tuning[0].flip_power / 100 : 0L;
        pin_hit_seg(flippers[s].x, flippers[s].y, tx, ty, 120, 0L, surf, 0);
    }
    (void)sub;
}

static void pin_move_flippers(unsigned char sub)
{
    unsigned char s, want, up_rate = (unsigned char)((8 + sub - 1) / sub), down_rate = (unsigned char)((4 + sub - 1) / sub);
    for (s = 0; s < 2; ++s) {
        want = (unsigned char)(!pin_tilt && (s ? pin_right_hold : pin_left_hold) > 0 && pin_state != PIN_OVER);
        pin_fl_up[s] = 0;
        if (want) {
            if (pin_fl_pos[s] < PIN_FLIP_UP) {
                pin_fl_pos[s] = (unsigned char)(pin_fl_pos[s] + up_rate > PIN_FLIP_UP ? PIN_FLIP_UP : pin_fl_pos[s] + up_rate);
                pin_fl_up[s] = 1;
            }
        } else if (pin_fl_pos[s] > 0) {
            pin_fl_pos[s] = (unsigned char)(pin_fl_pos[s] > down_rate ? pin_fl_pos[s] - down_rate : 0);
        }
    }
}

/* ---- sensors ---- */

static void pin_lane_hit(unsigned char k)
{
    unsigned char i, all = 1;
    switch (lanes[k].kind) {
    case PIN_L_TOP:
        if (pin_lane_lit[lanes[k].arg]) return;
        pin_lane_lit[lanes[k].arg] = 1;
        pin_score += (unsigned long)scores[0].lane * pin_mult;
        pin_add_bonus(1);
        pin_sfx = PIN_SFX_LANE;
        if (pin_skill_left && lanes[k].arg == pin_skill_lock) {
            pin_score += (unsigned long)scores[0].skill;
            pin_say(PIN_MSG_SKILL);
        }
        pin_skill_left = 0;
        for (i = 0; i < PIN_TOP_LANES; ++i) if (!pin_lane_lit[i]) all = 0;
        if (all) {
            if (pin_mult < PIN_MULT_MAX) ++pin_mult;
            pin_say(PIN_MSG_MULT);
            for (i = 0; i < PIN_TOP_LANES; ++i) pin_lane_lit[i] = 0;
        }
        break;
    case PIN_L_ORBIT:
        if (pin_orbit_cd) return;
        pin_orbit_cd = 90;
        pin_score += (unsigned long)scores[0].orbit * pin_mult;
        pin_add_bonus(2);
        pin_say(PIN_MSG_ORBIT);
        pin_sfx = PIN_SFX_LANE;
        break;
    default:
        if (pin_bonus_cd) return;
        pin_bonus_cd = 90;
        pin_score += (unsigned long)scores[0].bonus_lane * pin_mult;
        pin_add_bonus(1);
        pin_sfx = PIN_SFX_LANE;
        break;
    }
    pin_show_lanes();
}

static void pin_sense(void)
{
    unsigned char k;
    int px = (int)(pin_x / 256), py = (int)(pin_y / 256);
    for (k = 0; k < LANES_COUNT; ++k)
        if (px >= lanes[k].x && px < lanes[k].x + lanes[k].w && py >= lanes[k].y && py < lanes[k].y + lanes[k].h) pin_lane_hit(k);
}

static void pin_launch(void)
{
    long speed = (long)tuning[0].plunge_min + (long)pin_charge * tuning[0].plunge_step;
    if (speed > PIN_MAXV) speed = PIN_MAXV;
    pin_vx = 0;
    pin_vy = -speed;
    pin_state = PIN_PLAY;
    pin_skill_lock = pin_skill;
    pin_skill_left = tuning[0].skill_frames;
    pin_charge = 0;
    if (pin_save == 0 && !pin_rollover) pin_save = tuning[0].save_frames;
    pin_sfx = PIN_SFX_LAUNCH;
}

static void pin_drain(void)
{
    unsigned long award;
    pin_sfx = PIN_SFX_DRAIN;
    if (pin_save > 0 && !pin_tilt) {
        pin_save = 0;
        pin_rollover = 1;
        pin_new_ball();
        pin_say(PIN_MSG_SAVED);
        return;
    }
    pin_rollover = 0;
    award = pin_tilt ? 0UL : (unsigned long)bonus[pin_bonus_idx].value * pin_mult;
    pin_last_bonus = award;
    pin_score += award;
    pin_save = 0;
    pin_state = PIN_BONUS;
    pin_timer = PIN_BONUS_FRAMES;
}

static void pin_next(void)
{
    if (pin_ball >= tuning[0].balls) {
        pin_state = PIN_OVER;
        pin_outcome = (signed char)(pin_score >= tuning[0].target_score ? 1 : -1);
        return;
    }
    ++pin_ball;
    pin_mult = 1;
    pin_bonus_idx = 0;
    pin_new_ball();
}

/* Moves the camera (in whole rows) so that the ball stays inside the middle of the view. */
static void pin_follow(void)
{
    int top = (int)pin_cam_row * 8, by = (int)(pin_y / 256), row = pin_cam_row;
    if (by - top < 48) row = (by - 100) / 8;
    else if (by - top > 184 - 48) row = (by - 84) / 8;
    if (row < 0) row = 0;
    if (row > PIN_ROWS - 23) row = PIN_ROWS - 23;
    if (row != pin_cam_row) {
        pin_cam_row = (unsigned char)row;
        pin_dirty = 1;
    }
}

static void pin_step_ball(void)
{
    unsigned char s, sub = tuning[0].substeps, k;
    pin_vy += tuning[0].gravity;
    if (pin_vy > PIN_MAXV) pin_vy = PIN_MAXV;
    if (pin_vy < -PIN_MAXV) pin_vy = -PIN_MAXV;
    if (pin_vx > PIN_MAXV) pin_vx = PIN_MAXV;
    if (pin_vx < -PIN_MAXV) pin_vx = -PIN_MAXV;
    for (s = 0; s < sub; ++s) {
        pin_x += pin_vx / sub;
        pin_y += pin_vy / sub;
        pin_move_flippers(sub);
        pin_collide(sub);
    }
    if (pin_vy > PIN_MAXV) pin_vy = PIN_MAXV;
    if (pin_vy < -PIN_MAXV) pin_vy = -PIN_MAXV;
    if (pin_vx > PIN_MAXV) pin_vx = PIN_MAXV;
    if (pin_vx < -PIN_MAXV) pin_vx = -PIN_MAXV;
    pin_vx -= pin_vx / 512;
    pin_sense();
    for (k = 0; k < PIN_BUMPS; ++k) {
        if (pin_bump_lit[k] && --pin_bump_lit[k] == 0) pin_show_bumper(k);
    }
    for (k = 0; k < 2; ++k) {
        if (pin_sling_lit[k] && --pin_sling_lit[k] == 0) pin_set_sling(k, 0);
    }
}

/* Advance one frame. */
static void pin_tick(void)
{
    long ax, ay;
    ++pin_frame;
    if (pin_left_hold) --pin_left_hold;
    if (pin_right_hold) --pin_right_hold;
    if (pin_msg_timer && --pin_msg_timer == 0) pin_msg = PIN_MSG_NONE;
    if (pin_nudge_decay && --pin_nudge_decay == 0 && pin_nudges) { --pin_nudges; if (pin_nudges) pin_nudge_decay = 150; }
    if (pin_orbit_cd && --pin_orbit_cd == 0) pin_show_lanes();
    if (pin_bonus_cd && --pin_bonus_cd == 0) pin_show_lanes();
    if (pin_skill_left) --pin_skill_left;
    if (pin_state == PIN_OVER) { pin_move_flippers(1); return; }
    if (pin_state == PIN_BONUS) {
        pin_move_flippers(1);
        if (pin_timer && --pin_timer == 0) pin_next();
        return;
    }
    if (pin_state == PIN_WAIT) {
        pin_move_flippers(1);
        pin_skill = (unsigned char)((pin_frame >> 4) % PIN_TOP_LANES);
        if (pin_plunge_hold) {
            --pin_plunge_hold;
            if (pin_charge < tuning[0].plunge_max) ++pin_charge;
        } else if (pin_charge) {
            pin_launch();
        }
        return;
    }
    if (pin_save && pin_save > 0) --pin_save;
    pin_step_ball();
    if (pin_y > (long)PIN_DRAIN_Y * 256) {
        pin_drain();
        return;
    }
    ax = pin_vx < 0 ? -pin_vx : pin_vx;
    ay = pin_vy < 0 ? -pin_vy : pin_vy;
    if (ax + ay < 24 && pin_y < (long)PIN_PLUNGE_Y * 256 - 4 * 256) {
        if (++pin_stuck > 120) {
            /* a ball that rests where no flipper can reach gets a small kick, like a ball search */
            pin_stuck = 0;
            pin_stuck_dir ^= 1;
            pin_vx += pin_stuck_dir ? 600 : -600;
            pin_vy -= 900;
        }
    } else pin_stuck = 0;
    if (pin_x > 173L * 256 && pin_y > (long)(PIN_PLUNGE_Y - 2) * 256 && ay < 64) {
        /* the ball fell back into the plunger lane: it waits there for the next launch, no ball is lost */
        pin_x = (long)PIN_PLUNGE_X * 256;
        pin_y = (long)PIN_PLUNGE_Y * 256;
        pin_vx = 0;
        pin_vy = 0;
        pin_state = PIN_WAIT;
        pin_charge = 0;
        pin_plunge_hold = 0;
    }
    pin_follow();
}

#ifdef RETRO_TEST_HOOKS
/* Test hooks of the Tests pane (never compiled into a real build). Each engine exposes the same three things:
 * test_endings, the table of its endings (id strings); test_ending(), the index of the ending reached or -1 while
 * the game goes on; and test_dump(), its observable state as key=value lines that script assertions read. */
#include <stdio.h>
static const char *const test_endings[] = {"win", "lose", "quit"};
static int test_ending(void)
{
    return pin_outcome > 0 ? 0 : pin_outcome < 0 ? 1 : pin_quit ? 2 : -1;
}
static void test_dump(void)
{
    printf("score=%lu\nball=%u\nmult=%u\nbonus=%u\nstate=%u\nbumps=%u\ncam=%u\nbally=%d\nballx=%d\ntilt=%u\noutcome=%d\n",
           pin_score, (unsigned)pin_ball, (unsigned)pin_mult, (unsigned)pin_bonus_idx, (unsigned)pin_state, (unsigned)pin_bump_hits,
           (unsigned)pin_cam_row, (int)(pin_y / 256), (int)(pin_x / 256), (unsigned)pin_tilt, (int)pin_outcome);
}
#endif
#endif
