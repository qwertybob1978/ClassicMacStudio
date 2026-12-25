/* Thistle Raid: fly a lone crop-duster turned bomber up a river valley, knock out the occupiers' stores and get back
 * down on the strip. The four valleys are the levels mission1.cmlevel to mission4.cmlevel (the bottom row is where
 * the flight starts), every number and message is a table of thistle.cmdata (thistle_data.h). */
#ifndef CMS_THISTLE_ENGINE_H
#define CMS_THISTLE_ENGINE_H

#include <stdlib.h>
#include <string.h>
#include "thistle_data.h"
#include "mission1_level.h"
#include "mission2_level.h"
#include "mission3_level.h"
#include "mission4_level.h"
#include "cfg_controls.h"

#define ACT(name) (1u << cfg_controls_action_##name)
#define MAP_W MISSION1_LEVEL_WIDTH
#define MAP_H MISSION1_LEVEL_HEIGHT
#define LENGTH ((long)MAP_H * 16)
#define BOMBS 4
#define SHOTS 6
#define SHELLS 4
#define BLASTS 4
#define MISSIONS 4

enum { MODE_TITLE, MODE_PLAY, MODE_BRIEF };
enum { PLANE_GROUND, PLANE_AIR };

typedef struct Drop { long a; short c, alt; unsigned char live, speed, life; } Drop;

static char map[MAP_H][MAP_W];
static Drop bombs[BOMBS], shots[SHOTS], shells[SHELLS], blasts[BLASTS];
static long plane_a, score;
static short plane_c, plane_alt, bomb_count, ammo, fuel;
static unsigned char mode, mission, plane_state, speed, armor, lives, done, message, message_time, bank, hit_flash;
static unsigned int ticks;
static int ending;

static int rule(int id) { return (int)rules[id].value; }

static void say(unsigned char id)
{
    message = id;
    message_time = 50;
}

static int quota(void)
{
    return rule(mission == 0 ? RULES_quota_one : mission == 1 ? RULES_quota_two : mission == 2 ? RULES_quota_three : RULES_quota_four);
}

/* The map wraps along the valley, so a missed target comes round again. */
static long wrap_a(long a)
{
    a %= LENGTH;
    return a < 0 ? a + LENGTH : a;
}

static char cell(int i, int j)
{
    if (j < 0 || j >= MAP_W) return '.';
    i %= MAP_H;
    if (i < 0) i += MAP_H;
    return map[MAP_H - 1 - i][j];
}

static void set_cell(int i, int j, char value)
{
    i %= MAP_H;
    if (i < 0) i += MAP_H;
    if (j >= 0 && j < MAP_W) map[MAP_H - 1 - i][j] = value;
}

static int kind_of(char c)
{
    int i;
    for (i = 0; i < KINDS_COUNT; ++i)
        if (kinds[i].symbol[0] == c) return i;
    return -1;
}

/* The first runway cell from the start of the valley. */
static void find_strip(int *i, int *j)
{
    int a, c;
    for (a = 0; a < MAP_H; ++a)
        for (c = 0; c < MAP_W; ++c)
            if (cell(a, c) == 'R') { *i = a; *j = c; return; }
    *i = 0; *j = MAP_W / 2;
}

static void park(void)
{
    int i, j, k;
    find_strip(&i, &j);
    plane_a = (long)i * 16 + 8;
    plane_c = (short)(j * 16 + 16);
    plane_alt = 0;
    plane_state = PLANE_GROUND;
    speed = 0; bank = 0;
    armor = (unsigned char)rule(RULES_armor);
    fuel = (short)rule(RULES_fuel);
    bomb_count = (short)rule(RULES_bombs);
    ammo = (short)rule(RULES_ammo);
    for (k = 0; k < BOMBS; ++k) bombs[k].live = 0;
    for (k = 0; k < SHOTS; ++k) shots[k].live = 0;
    for (k = 0; k < SHELLS; ++k) shells[k].live = 0;
}

static void load_mission(void)
{
    int row;
    for (row = 0; row < MAP_H; ++row)
        memcpy(map[row], mission == 0 ? mission1_rows[row] : mission == 1 ? mission2_rows[row] :
            mission == 2 ? mission3_rows[row] : mission4_rows[row], MAP_W);
    done = 0;
    park();
    mode = MODE_BRIEF;
}

static void thistle_new(void)
{
    int k;
    mission = 0; score = 0; ending = -1; ticks = 0; message_time = 0; hit_flash = 0;
    lives = (unsigned char)rule(RULES_lives);
    for (k = 0; k < BLASTS; ++k) blasts[k].live = 0;
    load_mission();
    mode = MODE_TITLE;
}

static void boom(long a, short c)
{
    int k;
    for (k = 0; k < BLASTS; ++k)
        if (!blasts[k].live) {
            blasts[k].live = 1; blasts[k].a = a; blasts[k].c = c; blasts[k].life = 8;
            return;
        }
}

static void crash(void)
{
    boom(plane_a, plane_c);
    hit_flash = 8;
    if (lives) --lives;
    if (!lives) { ending = 1; return; }
    park();
    say(TEXT_crash);
}

/* Destroys the target in a cell. `strafe` only harms soft targets. */
static int hit_cell(int i, int j, int strafe)
{
    char c = cell(i, j);
    int kind = kind_of(c);
    if (kind < 0 || !kinds[kind].score) return 0;
    if (strafe && !kinds[kind].soft) return 0;
    set_cell(i, j, c == 'B' ? '~' : 'x');
    score += kinds[kind].score;
    boom(wrap_a((long)i * 16 + 8), (short)(j * 16 + 8));
    ++done;
    say(done == quota() ? TEXT_quota : TEXT_target);
    return 1;
}

static void drop_bomb(void)
{
    int k;
    if (!bomb_count || plane_state != PLANE_AIR) return;
    for (k = 0; k < BOMBS; ++k)
        if (!bombs[k].live) {
            bombs[k].live = 1; bombs[k].a = plane_a; bombs[k].c = plane_c; bombs[k].alt = plane_alt;
            bombs[k].speed = speed;
            --bomb_count;
            return;
        }
}

static void fire_guns(void)
{
    int k;
    if (!ammo || plane_state != PLANE_AIR) return;
    for (k = 0; k < SHOTS; ++k)
        if (!shots[k].live) {
            shots[k].live = 1; shots[k].a = plane_a + 12; shots[k].c = plane_c; shots[k].alt = plane_alt;
            shots[k].life = 9;
            --ammo;
            return;
        }
}

static void move_weapons(void)
{
    int k;
    for (k = 0; k < BOMBS; ++k) {
        Drop *b = &bombs[k];
        if (!b->live) continue;
        b->a = wrap_a(b->a + b->speed);
        b->alt = (short)(b->alt - rule(RULES_bomb_fall));
        if (b->alt <= 0) {
            int i = (int)(b->a / 16), j = b->c / 16;
            b->live = 0;
            if (!hit_cell(i, j, 0) && !hit_cell(i + 1, j, 0) && !hit_cell(i - 1, j, 0) &&
                !hit_cell(i, j + 1, 0) && !hit_cell(i, j - 1, 0))
                boom(b->a, b->c);
        }
    }
    for (k = 0; k < SHOTS; ++k) {
        Drop *s = &shots[k];
        if (!s->live) continue;
        s->a = wrap_a(s->a + 14);
        /* Low down the guns point at the ground; higher up the rounds only sink slowly. */
        s->alt = (short)(s->alt - (plane_alt <= rule(RULES_strafe_height) ? 4 : 1));
        if (!--s->life) s->live = 0;
        if (s->alt <= 0 || s->life == 0) {
            int i = (int)(s->a / 16), j = s->c / 16;
            s->live = 0;
            if (s->alt <= 4) hit_cell(i, j, 1);
        }
    }
    for (k = 0; k < BLASTS; ++k)
        if (blasts[k].live && !--blasts[k].life) blasts[k].live = 0;
}

/* Gun pits ahead of the plane fire where it will be; the burst shows before it can hurt. */
static void flak(void)
{
    int i, j, k, ci = (int)(plane_a / 16);
    for (i = ci + 3; i < ci + 14; ++i)
        for (j = 0; j < MAP_W; ++j) {
            if (cell(i, j) != 'G') continue;
            if ((ticks + (unsigned)(i * 7 + j * 3)) % (unsigned)rule(RULES_flak_delay)) continue;
            if (abs(j - plane_c / 16) > 6) continue;
            for (k = 0; k < SHELLS; ++k)
                if (!shells[k].live) {
                    shells[k].live = 1;
                    shells[k].life = 9;
                    shells[k].a = wrap_a(plane_a + (long)speed * 8 + (long)flight_random(25) - 12);
                    shells[k].c = (short)(plane_c + (short)flight_random(33) - 16);
                    shells[k].alt = (short)(plane_alt + (short)flight_random(13) - 6);
                    break;
                }
        }
    for (k = 0; k < SHELLS; ++k) {
        Drop *s = &shells[k];
        long da;
        if (!s->live) continue;
        if (--s->life == 3) {
            da = wrap_a(s->a - plane_a + LENGTH / 2) - LENGTH / 2;
            if (plane_state == PLANE_AIR && labs(da) < 14 && abs(s->c - plane_c) < 14 && abs(s->alt - plane_alt) < 10) {
                hit_flash = 4;
                say(TEXT_flak);
                if (!armor || !--armor) { crash(); return; }
            }
        }
        if (!s->life) s->live = 0;
    }
}

static void fly(unsigned int acts)
{
    int i, j, kind;
    ++ticks;
    if (hit_flash) --hit_flash;
    bank = 0;
    if ((acts & ACT(faster)) && speed < rule(RULES_top_speed)) ++speed;
    if ((acts & ACT(slower)) && speed > (plane_state == PLANE_AIR ? 2 : 0)) --speed;
    if (acts & ACT(left)) { plane_c = (short)(plane_c - 4); bank = 1; }
    if (acts & ACT(right)) { plane_c = (short)(plane_c + 4); bank = 2; }
    if (plane_c < 8) plane_c = 8;
    if (plane_c > MAP_W * 16 - 8) plane_c = (short)(MAP_W * 16 - 8);
    plane_a = wrap_a(plane_a + speed);
    i = (int)(plane_a / 16);
    j = plane_c / 16;

    if (plane_state == PLANE_GROUND) {
        if (cell(i, j) != 'R') {
            if (speed) { say(TEXT_ran_off); crash(); return; }
        }
        if ((acts & ACT(up)) && speed >= rule(RULES_lift_speed) && fuel > 0) {
            plane_state = PLANE_AIR;
            plane_alt = 4;
            say(TEXT_airborne);
        } else if (!speed) {
            if (done >= quota()) {
                if (mission == MISSIONS - 1) { ending = 0; return; }
                ++mission;
                ++lives;            /* a fresh crate for every valley cleared */
                score += fuel;
                load_mission();
                return;
            }
            if (fuel < rule(RULES_fuel) || bomb_count < rule(RULES_bombs) || ammo < rule(RULES_ammo) ||
                armor < rule(RULES_armor)) {
                fuel = (short)rule(RULES_fuel);
                bomb_count = (short)rule(RULES_bombs);
                ammo = (short)rule(RULES_ammo);
                armor = (unsigned char)rule(RULES_armor);
                say(TEXT_rearmed);
            }
        }
    } else {
        if ((acts & ACT(up)) && fuel > 0) plane_alt = (short)(plane_alt + 4);
        if (acts & ACT(down)) plane_alt = (short)(plane_alt - 4);
        if (plane_alt > rule(RULES_ceiling)) plane_alt = (short)rule(RULES_ceiling);
        if (!(ticks & 7)) {
            if (fuel > 0) { if (!--fuel) say(TEXT_dry); }
            else plane_alt = (short)(plane_alt - 4);
        }
        if (plane_alt <= 0) {
            plane_alt = 0;
            if (cell(i, j) == 'R' && speed <= rule(RULES_landing_speed)) {
                plane_state = PLANE_GROUND;
                say(TEXT_landed);
            } else { crash(); return; }
        }
        kind = kind_of(cell(i, j));
        if (kind >= 0 && plane_alt < kinds[kind].height) { crash(); return; }
    }
    if (acts & ACT(fire)) fire_guns();
    if (acts & ACT(bomb)) drop_bomb();
    move_weapons();
    if (plane_state == PLANE_AIR) flak();
}

static void thistle_step(unsigned int acts)
{
    if (ending >= 0) return;
    if (acts & ACT(quit)) { ending = 2; return; }
    if (message_time) --message_time;
    if (mode == MODE_TITLE) {
        if (acts & (ACT(fire) | ACT(bomb))) mode = MODE_BRIEF;
    } else if (mode == MODE_BRIEF) {
        if (acts & (ACT(fire) | ACT(bomb))) { mode = MODE_PLAY; say(TEXT_takeoff); }
    } else fly(acts);
}

#ifdef RETRO_TEST_HOOKS
#include <stdio.h>
static const char *test_endings[] = { "win", "lose", "quit" };
static int test_ending(void) { return ending; }
static void test_dump(void)
{
    printf("score=%ld\nlives=%u\nmission=%u\ndone=%u\nalt=%d\nground=%d\n", score, (unsigned)lives, (unsigned)mission, (unsigned)done,
           (int)plane_alt, plane_state == PLANE_GROUND);
}

static int pilot_i = -1, pilot_j;

/* The test pilot (script key 'z'): takes off, lines up on the nearest target, bombs it, and lands when the quota is met. */
static unsigned int thistle_pilot(void)
{
    unsigned int acts = 0;
    int i, j, k, ci = (int)(plane_a / 16), want_alt = 24, want_c, strip_i, strip_j;
    long ahead;
    if (mode != MODE_PLAY) return ACT(fire);
    find_strip(&strip_i, &strip_j);
    if (plane_state == PLANE_GROUND) {
        if (done >= quota()) return ACT(slower);
        if (speed < rule(RULES_top_speed)) return ACT(faster);
        return ACT(up);
    }
    if (done >= quota()) {
        ahead = wrap_a((long)strip_i * 16 + 8 - plane_a);
        want_c = strip_j * 16 + 16;
        want_alt = ahead > 800 ? 24 : (int)(ahead / 24);
        if (speed > rule(RULES_landing_speed) && ahead < 900) acts |= ACT(slower);
        if (ahead > LENGTH - 150) want_alt = 0;     /* just past the first runway cell: touch down */
        if (want_alt < 6 && ahead > 60 && ahead < 900) want_alt = 4;
        if (ahead < 60 || ahead > LENGTH - 150) want_alt = 0;
    } else {
        if (pilot_i >= 0) {
            ahead = wrap_a((long)pilot_i * 16 + 8 - plane_a);
            k = kind_of(cell(pilot_i, pilot_j));
            if (k < 0 || !kinds[k].score || ahead > LENGTH / 2) pilot_i = -1;
        }
        if (pilot_i < 0)
            for (i = ci + 12; i < ci + MAP_H && pilot_i < 0; ++i)
                for (j = 0; j < MAP_W; ++j) {
                    k = kind_of(cell(i, j));
                    if (k >= 0 && kinds[k].score) { pilot_i = i % MAP_H; pilot_j = j; break; }
                }
        want_c = pilot_i < 0 ? plane_c : pilot_j * 16 + 8;
        if (speed < 4) acts |= ACT(faster);
        if (pilot_i >= 0) {
            long fall = (long)((plane_alt + rule(RULES_bomb_fall) - 1) / rule(RULES_bomb_fall)) * speed;
            ahead = wrap_a((long)pilot_i * 16 + 8 - plane_a);
            if (abs(want_c - plane_c) < 8 && ahead <= fall + 2 && ahead + 16 > fall) {
                for (k = 0; k < BOMBS; ++k) if (bombs[k].live) break;
                if (k == BOMBS) acts |= ACT(bomb);
            }
        }
    }
    if (plane_c + 2 < want_c) acts |= ACT(right);
    else if (plane_c > want_c + 2) acts |= ACT(left);
    if (plane_alt + 2 < want_alt) acts |= ACT(up);
    else if (plane_alt > want_alt + 2) acts |= ACT(down);
    return acts;
}
#endif
#endif
