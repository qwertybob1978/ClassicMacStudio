#ifndef CMS_RACE_ENGINE_H
#define CMS_RACE_ENGINE_H

/* Sunset Circuit: a pseudo-3D racing game (the "RACING_P3D" archetype). The road is projected scanline by scanline from
 * the track tables the Track editor exports (race_track.h: segments with curve and hill, roadside objects, checkpoints,
 * rival cars, laps); tuning (time, top speed, grip, podium) is the Data editor's race.cmdata (race_data.h).
 *
 * The engine is a pure frame stepper like canyon_engine.h: race_tick() advances one frame, race_project() projects the
 * road ahead into race_cx / race_hw / race_top / race_bot (one entry per band of RACE_BAND screen lines, nearest first),
 * race_screen() places a car or an object on that road. No floating point: positions are 16-bit in sixteenths of a
 * slice, sideways positions in 1/1024 of the road half width. The clock counts frames (RACE_FPS per
 * second), so a slow machine plays the same race, only slower.
 *
 * Projection. Line k below the horizon (k = 1 at the horizon, RACE_N at the bottom) shows the road RACE_ZK / k
 * sixteenth slices ahead, its half width is hw0 * k / RACE_N. Going from the camera outwards, the curve of the segment
 * under each band accumulates twice (heading, then lateral offset) and the hill once (height); both are scaled by k.
 *
 * Reduced editions (Commodore 64, Amiga; the Apple II 128 KB profile has too little program memory): RACE_REDUCED. Bands are 8 lines (one tile row), the road is drawn from
 * 8 x 8 tiles, hills are not drawn, two rivals and five roadside objects are shown at a time. The 6502 spends about 30 cycles
 * per C operation and far more on long arithmetic, so the frame stepper keeps to 16-bit arithmetic and the projection to
 * 13 bands.
 */
#include <string.h>
#include "race_data.h"
#include "race_track.h"

#if !defined(RACE_REDUCED) && (defined(__C64__) || defined(__APPLE2__) || defined(__APPLE2ENH__) || defined(__amigaos__) || defined(AMIGA))
#define RACE_REDUCED 1
#endif

#if TRK_SLICES > 4095
#error The racing engine handles laps up to 4095 slices
#endif

#ifdef RACE_REDUCED
#define RACE_BAND 8
#define RACE_RIV_SPR 2
#define RACE_OBJ_SPR 5
#else
#define RACE_BAND 2
#define RACE_RIV_SPR 4
#define RACE_OBJ_SPR 9
#endif
#define RACE_N 104
#define RACE_HZ 88
#define RACE_NB (RACE_N / RACE_BAND)
#define RACE_FPS 30
#define RACE_MAX_RIVALS 4
#define RACE_ZK 3328
#define RACE_DRAW16 554
#define RACE_LAP16 ((unsigned short)(TRK_SLICES * 16u))
#define RACE_LEN16(s) ((unsigned short)(trk_length[s] * 16u))
#define RACE_XMAX 2048
#define RACE_PCT(x) ((short)(((long)(x) * 25) >> 8))
#define RACE_LANE(p) ((short)(((p) * 41) / 4))
#define RACE_COUNTDOWN 105

#define RACE_KIND_PALM 0
#define RACE_KIND_SIGN 1
#define RACE_KIND_BOARD 2

typedef struct {
    unsigned short pos, off, speed, frac, want;
    short x, lane;
    unsigned char seg, lap, done;
} RaceCar;

static RaceCar race_p;
static RaceCar race_r[RACE_MAX_RIVALS];
static unsigned char race_nr;

static unsigned short race_z[RACE_NB];
static unsigned short race_dz[RACE_NB];
static short race_cx[RACE_NB], race_hw[RACE_NB];
#ifndef RACE_REDUCED
static short race_top[RACE_NB], race_bot[RACE_NB];
#endif
static unsigned char race_par[RACE_NB];
static unsigned short race_obj_pos[TRK_OBJECTS + 1];
static unsigned char race_kind[TRK_TYPES + 1];
static unsigned short race_optr, race_obj_ignore;

static unsigned char race_state;
static unsigned short race_count, race_frame, race_crash, race_msg_t, race_bump;
static short race_time;
static unsigned char race_tickf, race_cp, race_crashes, race_lapseg, race_throttle, race_brake;
static signed char race_steer;
static unsigned long race_score;
static signed char race_outcome;
static const char *race_msg;
static unsigned char race_beeps;

static short race_abs(short v)
{
    return v < 0 ? (short)-v : v;
}

static unsigned short race_dist(unsigned short from, unsigned short to)
{
    return (unsigned short)(to >= from ? to - from : (unsigned short)(RACE_LAP16 - from) + to);
}

static unsigned short race_segstart(unsigned char seg)
{
    unsigned short at = 0;
    unsigned char s;
    for (s = 0; s < seg; ++s) at = (unsigned short)(at + RACE_LEN16(s));
    return at;
}

static void race_place(RaceCar *car, unsigned short pos)
{
    unsigned char s = 0;
    unsigned short len;
    while (s + 1 < TRK_SEGMENTS && pos >= (len = RACE_LEN16(s))) {
        pos = (unsigned short)(pos - len);
        ++s;
    }
    car->seg = s;
    car->off = pos;
    car->pos = (unsigned short)(race_segstart(s) + pos);
}

/* Moves a car forward; returns the index of the segment it just left, or 255. */
static unsigned char race_advance(RaceCar *car)
{
    unsigned short t = (unsigned short)(car->frac + car->speed * 5u), units = (unsigned short)(t >> 11), len;
    unsigned char left = 255;
    car->frac = (unsigned short)(t & 2047u);
    car->pos = (unsigned short)(car->pos + units);
    car->off = (unsigned short)(car->off + units);
    len = RACE_LEN16(car->seg);
    if (car->off >= len) {
        car->off = (unsigned short)(car->off - len);
        left = car->seg;
        if (++car->seg >= TRK_SEGMENTS) {
            car->seg = 0;
            car->pos = car->off;
        }
    }
    return left;
}

static void race_say(const char *text)
{
    race_msg = text;
    race_msg_t = 60;
}

/* Fills the tables that depend on the track: band depths, object positions and what each object type looks like. */
static void race_init_tables(void)
{
    unsigned char j, s, t, n, first;
    unsigned short o, len;
    for (j = 0; j < RACE_NB; ++j) {
        race_z[j] = (unsigned short)(RACE_ZK / (RACE_N - j * RACE_BAND - RACE_BAND / 2));
        race_dz[j] = (unsigned short)(race_z[j] - (j ? race_z[j - 1] : 0));
        race_hw[j] = (short)((128L * TRK_ROAD_WIDTH / 100) * (RACE_N - j * RACE_BAND - RACE_BAND / 2) / RACE_N);
    }
    o = 0;
    for (s = 0; s < TRK_SEGMENTS; ++s) {
        n = 0;
        first = (unsigned char)o;
        while (o < TRK_OBJECTS && trk_obj_segment[o] == s) { ++o; ++n; }
        len = RACE_LEN16(s);
        for (t = 0; t < n; ++t)
            race_obj_pos[first + t] = (unsigned short)(race_segstart(s) + (unsigned short)((unsigned long)len * (2u * t + 1u) / (2u * n)));
    }
    for (t = 0; t < TRK_TYPES; ++t) {
        race_kind[t] = RACE_KIND_PALM;
        if (strstr(trk_obj_types[t], "sign")) race_kind[t] = RACE_KIND_SIGN;
        if (strstr(trk_obj_types[t], "board")) race_kind[t] = RACE_KIND_BOARD;
    }
    race_lapseg = TRK_CHECKPOINTS ? trk_checkpoints[TRK_CHECKPOINTS - 1] : (unsigned char)(TRK_SEGMENTS - 1);
}

static void race_reset(void)
{
    unsigned char i;
    memset(&race_p, 0, sizeof race_p);
    race_nr = TRK_CARS < RACE_MAX_RIVALS ? TRK_CARS : RACE_MAX_RIVALS;
    for (i = 0; i < race_nr; ++i) {
        memset(&race_r[i], 0, sizeof race_r[i]);
        race_place(&race_r[i], (unsigned short)(48u * (i + 1u)));
        race_r[i].x = RACE_LANE(trk_car_lane[i]);
        race_r[i].lane = race_r[i].x;
    }
    race_state = 0;
    race_count = RACE_COUNTDOWN;
    race_frame = 0;
    race_crash = 0;
    race_crashes = 0;
    race_bump = 0;
    race_time = (short)tuning[0].start_time;
    race_tickf = 0;
    race_cp = 0;
    race_throttle = 0;
    race_brake = 0;
    race_steer = 0;
    race_score = 0;
    race_outcome = 0;
    race_optr = 0;
    race_obj_ignore = 0xFFFF;
    race_msg = "";
    race_msg_t = 0;
    race_beeps = 0;
}

/* 1 + the number of rivals that are ahead of the player. */
static unsigned char race_rank(void)
{
    unsigned char i, rank = 1;
    for (i = 0; i < race_nr; ++i)
        if (race_r[i].lap > race_p.lap || (race_r[i].lap == race_p.lap && race_r[i].pos > race_p.pos)) ++rank;
    return rank;
}

static void race_finish(void)
{
    unsigned char i, rank = 1;
    for (i = 0; i < race_nr; ++i)
        if (race_r[i].done) ++rank;
    race_score += (unsigned long)(6 - (rank > 5 ? 5 : rank)) * 1000u;
    race_outcome = rank <= tuning[0].podium ? 1 : -2;
    race_state = 2;
    race_beeps = 3;
}

/* The player has left segment `left`: checkpoint and lap logic. */
static void race_passed(unsigned char left)
{
    if (TRK_CHECKPOINTS && trk_checkpoints[race_cp] == left) {
        race_time = (short)(race_time + tuning[0].bonus_time);
        race_score += 500;
        race_beeps = 1;
        if (left == race_lapseg) {
            race_cp = 0;
            if (++race_p.lap >= TRK_LAPS) { race_p.lap = TRK_LAPS; race_finish(); return; }
            race_say("LAP DONE");
        } else {
            ++race_cp;
            race_say("CHECKPOINT");
        }
    } else if (!TRK_CHECKPOINTS && left == race_lapseg) {
        if (++race_p.lap >= TRK_LAPS) { race_p.lap = TRK_LAPS; race_finish(); return; }
        race_time = (short)(race_time + tuning[0].bonus_time);
        race_say("LAP DONE");
        race_beeps = 1;
    }
}

static void race_crashed(void)
{
    race_p.speed = 0;
    race_crash = 36;
    ++race_crashes;
    race_beeps = 2;
    race_say("CRASH!");
    if (race_crashes > tuning[0].crashes) {
        race_outcome = -3;
        race_state = 2;
    }
}

static void race_player_step(void)
{
    unsigned short top = (unsigned short)(tuning[0].top_speed * 16u), cap;
    unsigned char off_road = (unsigned char)(race_p.x > 1024 || race_p.x < -1024), left;
    short curve;
    unsigned short o, d;
    cap = off_road ? (unsigned short)(top / 4) : top;
    if (race_crash) {
        if (--race_crash == 0) {
            if (race_p.x > 614) race_p.x = 614;
            if (race_p.x < -614) race_p.x = -614;
            race_obj_ignore = 0xFFFF;
        }
        race_p.speed = 0;
        return;
    }
    if (race_brake) {
        --race_brake;
        race_p.speed = race_p.speed > 160 ? (unsigned short)(race_p.speed - 160) : 0;
    } else if (race_throttle && race_p.speed < cap) {
        race_p.speed = (unsigned short)(race_p.speed + tuning[0].accel * 2u);
        if (race_p.speed > cap) race_p.speed = cap;
    } else if (race_p.speed > cap) {
        race_p.speed = (unsigned short)(race_p.speed - (off_road ? 70 : 24));
        if (race_p.speed < cap) race_p.speed = cap;
    } else {
        race_p.speed = race_p.speed > 14 ? (unsigned short)(race_p.speed - 14) : 0;
    }
    race_p.x = (short)(race_p.x + race_steer * (short)(race_p.speed >> 8));
    curve = trk_curve[race_p.seg];
    race_p.x = (short)(race_p.x - (short)((((curve * (short)(race_p.speed >> 4)) >> 4) * tuning[0].drift) >> 8));
    if (race_p.x > RACE_XMAX) race_p.x = RACE_XMAX;
    if (race_p.x < -RACE_XMAX) race_p.x = -RACE_XMAX;
    if ((race_frame & 3) == 0 && race_steer) race_steer = (signed char)(race_steer + (race_steer > 0 ? -1 : 1));
    race_score += race_p.speed >> 9;

    /* Roadside objects within the next 1.5 slices. */
    while (race_optr < TRK_OBJECTS && race_obj_pos[race_optr] < race_p.pos) ++race_optr;
    for (o = race_optr; o < TRK_OBJECTS; ++o) {
        d = (unsigned short)(race_obj_pos[o] - race_p.pos);
        if (d > 24) break;
        if (o != race_obj_ignore) {
            short half = race_kind[trk_obj_type[o]] == RACE_KIND_BOARD ? 24 : race_kind[trk_obj_type[o]] == RACE_KIND_SIGN ? 10 : 14;
            if (race_abs((short)(RACE_PCT(race_p.x) - trk_obj_offset[o])) < half && race_p.speed > 0) {
                race_obj_ignore = o;
                race_crashed();
                return;
            }
        }
    }
    left = race_advance(&race_p);
    if (race_p.pos < 32 && left == TRK_SEGMENTS - 1) race_optr = 0;
    if (left != 255) race_passed(left);
}

static void race_rivals_step(void)
{
    unsigned char i, k, left;
    unsigned short top, d;
    short c, dx, others;
    for (i = 0; i < race_nr; ++i) {
        RaceCar *r = &race_r[i];
        if (((race_frame + i) & 3) == 0) {
            /* Every fourth frame a rival decides how fast and in which lane to go: slower in curves, and it looks at every
             * other car for one close ahead in its lane. */
            top = (unsigned short)(trk_car_speed[i] * 16u);
            c = race_abs(trk_curve[r->seg]);
            r->want = (unsigned short)(top - (unsigned short)((unsigned short)(c * (top >> 4)) / 25u));
            r->lane = RACE_LANE(trk_car_lane[i]);
            for (k = 0; k <= race_nr; ++k) {
                RaceCar *o = k == race_nr ? &race_p : &race_r[k];
                if (o == r) continue;
                d = race_dist(r->pos, o->pos);
                dx = (short)(o->x - r->x);
                if (d > 0 && d < 112 && race_abs(dx) < 330) {
                    if (o->speed < r->want) r->want = o->speed;
                    r->lane = (short)(r->x + (dx > 0 ? -410 : 410));
                    if (r->lane > 900) r->lane = (short)(r->x - 410);
                    if (r->lane < -900) r->lane = (short)(r->x + 410);
                }
            }
        }
        top = r->done ? (unsigned short)(r->want / 2) : r->want;
        if (r->speed < top) r->speed = (unsigned short)(r->speed + 26 > top ? top : r->speed + 26);
        else if (r->speed > top) r->speed = (unsigned short)(r->speed > 70 ? r->speed - 70 : 0);
        others = (short)(r->lane - r->x);
        r->x = (short)(r->x + (others > 9 ? 9 : others < -9 ? -9 : others));
        left = race_advance(r);
        if (left == race_lapseg && !r->done) {
            if (++r->lap >= TRK_LAPS) { r->lap = TRK_LAPS; r->done = 1; }
        }
    }
}

/* Rivals and the player bump into each other. */
static void race_bump_step(void)
{
    unsigned char i;
    unsigned short d;
    short dx;
    if (race_bump) --race_bump;
    for (i = 0; i < race_nr; ++i) {
        d = race_dist(race_p.pos, race_r[i].pos);
        dx = (short)(race_r[i].x - race_p.x);
        if (d < 28 && race_abs(dx) < 240) {
            if (race_p.speed > race_r[i].speed) race_p.speed = (unsigned short)(race_r[i].speed - race_r[i].speed / 8);
            race_p.x = (short)(race_p.x + (dx > 0 ? -100 : 100));
            if (!race_bump) { race_bump = 12; race_beeps = 1; }
        }
    }
}

/* Advance one frame. race_throttle, race_brake and race_steer are set by the input handler. */
static void race_tick(void)
{
    ++race_frame;
    if (race_msg_t && --race_msg_t == 0) race_msg = "";
    if (race_state == 2) {
        race_p.speed = (unsigned short)(race_p.speed > 40 ? race_p.speed - 40 : 0);
        race_rivals_step();
        return;
    }
    if (race_state == 0) {
        if (--race_count == 0) { race_state = 1; race_say("GO!"); race_beeps = 1; }
        return;
    }
    race_rivals_step();
    race_player_step();
    if (race_state == 2) return;
    race_bump_step();
    if (++race_tickf >= RACE_FPS) {
        race_tickf = 0;
        if (--race_time <= 0) {
            race_time = 0;
            race_outcome = -1;
            race_state = 2;
            race_beeps = 3;
        }
    }
}

#ifdef RACE_REDUCED
/* Projects the road ahead into the race_cx / race_hw / race_par tables (13 bands, nearest first) with 16-bit arithmetic only:
 * dx and xacc are the heading and the lateral offset of the road, one-sixteenth and one-eighth of the scale of the full version. */
static void race_project(void)
{
    unsigned char j, s = race_p.seg;
    unsigned short lim = (unsigned short)(RACE_LEN16(s) - race_p.off), z;
    short dx = 0, xacc = 0, dzs, kc;
    for (j = 0; j < RACE_NB; ++j) {
        z = race_z[j];
        while (z >= lim) {
            s = (unsigned char)(s + 1 >= TRK_SEGMENTS ? 0 : s + 1);
            lim = (unsigned short)(lim + RACE_LEN16(s));
        }
        dzs = (short)(race_dz[j] >> 4);
        dx = (short)(dx + trk_curve[s] * dzs);
        xacc = (short)(xacc + (short)((dx >> 5) * dzs));
        if (xacc > 7500) xacc = 7500;
        if (xacc < -7500) xacc = -7500;
        kc = (short)(RACE_N - j * RACE_BAND - RACE_BAND / 2);
        race_cx[j] = (short)(128 - (short)(((race_p.x >> 4) * race_hw[j]) >> 6) + (short)((xacc * kc) >> 7));
        race_par[j] = (unsigned char)(((race_p.pos + z) >> 5) & 1);
    }
}
#else
/* Projects the road ahead of the player into the race_* band tables (nearest band first). */
static void race_project(void)
{
    unsigned char j, s = race_p.seg;
    unsigned long lim = (unsigned long)RACE_LEN16(s) - race_p.off, z;
    long dx = 0, xacc = 0, dz, kc, lift;
    long hh = 0;
    short maxy = RACE_N + RACE_HZ, top;
    for (j = 0; j < RACE_NB; ++j) {
        z = race_z[j];
        while (z >= lim) {
            s = (unsigned char)(s + 1 >= TRK_SEGMENTS ? 0 : s + 1);
            lim += RACE_LEN16(s);
        }
        dz = (long)race_dz[j];
        dx += (long)trk_curve[s] * dz;
        xacc += (dx * dz) >> 10;
        hh += (long)trk_hill[s] * dz;
        kc = RACE_N - (long)j * RACE_BAND - RACE_BAND / 2;
        lift = (hh * kc) >> 13;
        if (lift > 16) lift = 16;
        if (lift < -14) lift = -14;
        top = (short)(RACE_HZ + RACE_N - (j + 1) * RACE_BAND - lift);
        race_cx[j] = (short)(128 - (short)(((long)race_p.x * race_hw[j]) >> 10) + (short)((xacc * kc) >> 10));
        race_par[j] = (unsigned char)(((race_p.pos + (unsigned short)z) >> 5) & 1);
        if (top >= maxy) {
            race_par[j] |= 2;
            race_top[j] = race_bot[j] = maxy;
        } else {
            race_bot[j] = maxy;
            race_top[j] = top;
            maxy = top;
        }
    }
}
#endif

#if defined(RETRO_RACE_DEPTH_TABLE) && RACE_ZK == 3328 && RACE_DRAW16 == 554
/* Exact floor(RACE_ZK / d), indexed from 32, the first possible visible distance. */
static const unsigned char race_depth[522] = {
    104, 100, 97, 95, 92, 89, 87, 85, 83, 81, 79, 77, 75, 73, 72, 70, 69, 67, 66, 65,
    64, 62, 61, 60, 59, 58, 57, 56, 55, 54, 53, 52, 52, 51, 50, 49, 48, 48, 47, 46,
    46, 45, 44, 44, 43, 43, 42, 42, 41, 41, 40, 40, 39, 39, 38, 38, 37, 37, 36, 36,
    36, 35, 35, 35, 34, 34, 33, 33, 33, 32, 32, 32, 32, 31, 31, 31, 30, 30, 30, 29,
    29, 29, 29, 28, 28, 28, 28, 27, 27, 27, 27, 27, 26, 26, 26, 26, 26, 25, 25, 25,
    25, 25, 24, 24, 24, 24, 24, 23, 23, 23, 23, 23, 23, 22, 22, 22, 22, 22, 22, 22,
    21, 21, 21, 21, 21, 21, 21, 20, 20, 20, 20, 20, 20, 20, 20, 19, 19, 19, 19, 19,
    19, 19, 19, 19, 18, 18, 18, 18, 18, 18, 18, 18, 18, 17, 17, 17, 17, 17, 17, 17,
    17, 17, 17, 17, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 16, 15, 15, 15,
    15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 14, 14, 14, 14, 14, 14, 14, 14, 14, 14,
    14, 14, 14, 14, 14, 14, 13, 13, 13, 13, 13, 13, 13, 13, 13, 13, 13, 13, 13, 13,
    13, 13, 13, 13, 13, 12, 12, 12, 12, 12, 12, 12, 12, 12, 12, 12, 12, 12, 12, 12,
    12, 12, 12, 12, 12, 12, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11,
    11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 10, 10, 10, 10, 10, 10, 10, 10, 10,
    10, 10, 10, 10, 10, 10, 10, 10, 10, 10, 10, 10, 10, 10, 10, 10, 10, 10, 10, 10,
    10, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9,
    9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 8, 8,
    8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8,
    8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8,
    8, 8, 8, 8, 8, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7,
    7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7,
    7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7,
    7, 7, 7, 7, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6,
    6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6,
    6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6,
    6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6, 6,
    6, 6,
};
#define RACE_DEPTH(d) ((d) >= 32 ? race_depth[(d) - 32] : RACE_ZK / (d))
#else
#define RACE_DEPTH(d) (RACE_ZK / (d))
#endif

/* Where something d units ahead at sideways position lat (percent of the road half width) stands: sets the screen x of its
 * centre and y of its base and returns its line k (6..104, larger is nearer), or 0 when it is not visible. */
static unsigned char race_screen(unsigned short d, short lat, short *sx, short *sy)
{
    short kc, j;
    if (d < race_z[0] || d >= RACE_DRAW16) return 0;
    kc = RACE_DEPTH(d);
    j = (short)((RACE_N - kc) / RACE_BAND);
    if (j >= RACE_NB) j = RACE_NB - 1;
    if (j < 0) j = 0;
#ifdef RACE_REDUCED
    *sx = (short)(race_cx[j] + lat * (short)((kc * ((128 * TRK_ROAD_WIDTH / 100))) / RACE_N) / 100);
    *sy = (short)(RACE_HZ + kc);
#else
    if (race_par[j] & 2) return 0;
    *sx = (short)(race_cx[j] + (long)lat * race_hw[j] / 100);
    *sy = race_bot[j];
#endif
    return (unsigned char)kc;
}

#ifdef RETRO_TEST_HOOKS
/* Test hooks of the Tests pane (never compiled into a real build): the endings table, the ending reached or -1, and the
 * observable state as key=value lines. */
#include <stdio.h>
static const char *const test_endings[] = {"win", "timeup", "place", "wrecked"};
static int test_ending(void)
{
    return race_outcome > 0 ? 0 : race_outcome == -1 ? 1 : race_outcome == -2 ? 2 : race_outcome == -3 ? 3 : -1;
}
static void test_dump(void)
{
    printf("outcome=%d\nlap=%u\nrank=%u\ntime=%d\nspeed=%u\ncrashes=%u\ncheckpoint=%u\nscore=%lu\npos=%u\nx=%d\nlives=%u\n",
           (int)race_outcome, (unsigned)race_p.lap, (unsigned)race_rank(), (int)race_time, (unsigned)(race_p.speed >> 4),
           (unsigned)race_crashes, (unsigned)race_cp, race_score, (unsigned)race_p.pos, (int)RACE_PCT(race_p.x),
           (unsigned)(tuning[0].crashes + 1 > race_crashes ? tuning[0].crashes + 1 - race_crashes : 0));
}
#endif
#endif
