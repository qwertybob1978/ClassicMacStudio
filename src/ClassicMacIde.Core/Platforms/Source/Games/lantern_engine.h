/* Lantern Reach: trade between the lantern ports of a small reach and fight off raiders on the way.
 * The rules, ports, goods, raiders and every message are tables of lantern.cmdata (lantern_data.h); the chart is the
 * level chart.cmlevel (chart_level.h); the ships are the meshes under assets/meshes. */
#ifndef CMS_LANTERN_ENGINE_H
#define CMS_LANTERN_ENGINE_H

#include <stdlib.h>
#include "retro_mesh.h"
#include "lantern_data.h"
#include "chart_level.h"
#include "cfg_controls.h"

#define ACT(name) (1u << cfg_controls_action_##name)
#define BODIES 7
#define GOODS 4

enum { MODE_TITLE, MODE_DOCK, MODE_CHART, MODE_FLIGHT };
enum { BODY_NONE, BODY_RAIDER, BODY_LANCER, BODY_POD, BODY_ROCK };

typedef struct Body {
    long x, y, z;
    unsigned char kind, cool, spin;
    short hp;
} Body;

static Body bodies[BODIES];
static long ship_x, ship_y, ship_z, beacon_x, beacon_y, beacon_z, credits;
static int hull, ending, kills, heat;
static unsigned char mode, port, dest, cursor, yaw, pitch, speed, flash, hurt, turn_time, tilt_time, message, message_time;
static signed char turn_dir, tilt_dir;
static unsigned char cargo[GOODS];

static int rule(int id) { return (int)rules[id].value; }

static void say(unsigned char id)
{
    message = id;
    message_time = 60;
}

static long price(unsigned char at_port, unsigned char good)
{
    int percent = good == 0 ? ports[at_port].salt : good == 1 ? ports[at_port].glass :
                  good == 2 ? ports[at_port].seed : ports[at_port].ore;
    long value = (long)goods[good].price * percent / 100;
    return value < 1 ? 1 : value;
}

static int cargo_used(void)
{
    int i, used = 0;
    for (i = 0; i < GOODS; ++i) used += cargo[i];
    return used;
}

/* Chart cell of a port: the level holds the digit '1' + port index. */
static void chart_place(unsigned char which, unsigned char *x, unsigned char *y)
{
    unsigned char row, col;
    *x = *y = 0;
    for (row = 0; row < CHART_LEVEL_HEIGHT; ++row)
        for (col = 0; col < CHART_LEVEL_WIDTH; ++col)
            if (chart_rows[row][col] == '1' + which) { *x = col; *y = row; return; }
}

static int chart_distance(unsigned char a, unsigned char b)
{
    unsigned char ax, ay, bx, by;
    chart_place(a, &ax, &ay);
    chart_place(b, &bx, &by);
    return abs((int)ax - bx) + abs((int)ay - by);
}

static long sine_of(unsigned char angle) { return retro_mesh_sine[angle]; }
static long cosine_of(unsigned char angle) { return retro_mesh_sine[(unsigned char)(angle + 64)]; }

/* A world position seen from the ship: x right, y up, z ahead. */
static void seen(long wx, long wy, long wz, long *x, long *y, long *z)
{
    long dx = wx - ship_x, dy = wy - ship_y, dz = wz - ship_z;
    long ahead = (dx * sine_of(yaw) + dz * cosine_of(yaw)) / 256;
    *x = (dx * cosine_of(yaw) - dz * sine_of(yaw)) / 256;
    *y = (dy * cosine_of(pitch) - ahead * sine_of(pitch)) / 256;
    *z = (ahead * cosine_of(pitch) + dy * sine_of(pitch)) / 256;
}

static long reach(long x, long y, long z)
{
    x = x < 0 ? -x : x;
    y = y < 0 ? -y : y;
    z = z < 0 ? -z : z;
    return x > y ? (x > z ? x : z) : (y > z ? y : z);
}

static void lantern_new(void)
{
    int i;
    credits = rule(RULES_start_credits);
    hull = rule(RULES_hull);
    for (i = 0; i < GOODS; ++i) cargo[i] = 0;
    for (i = 0; i < BODIES; ++i) bodies[i].kind = BODY_NONE;
    port = 0; dest = 1; cursor = 0; kills = 0; heat = 0; ending = -1;
    yaw = pitch = 0; speed = 4; flash = hurt = turn_time = tilt_time = 0; message_time = 0;
    ship_x = ship_y = ship_z = 0;
    beacon_x = beacon_y = 0; beacon_z = 3000;
    mode = MODE_TITLE;
}

static void spawn(unsigned char kind, long x, long y, long z)
{
    int i;
    for (i = 0; i < BODIES; ++i)
        if (bodies[i].kind == BODY_NONE) {
            bodies[i].kind = kind;
            bodies[i].x = x; bodies[i].y = y; bodies[i].z = z;
            bodies[i].hp = kind == BODY_RAIDER ? foes[0].hull : kind == BODY_LANCER ? foes[1].hull : 1;
            bodies[i].cool = (unsigned char)(20 + flight_random(30));
            bodies[i].spin = (unsigned char)flight_random(256);
            return;
        }
}

static void launch(void)
{
    int i, danger = ports[dest].danger;
    long far_away = rule(RULES_leg_start) + (long)rule(RULES_leg_step) * chart_distance(port, dest);
    for (i = 0; i < BODIES; ++i) bodies[i].kind = BODY_NONE;
    ship_x = ship_y = ship_z = 0;
    yaw = pitch = 0; speed = 4; heat = 0; flash = hurt = turn_time = tilt_time = 0;
    beacon_x = (long)flight_random(1200) - 600;
    beacon_y = (long)flight_random(600) - 300;
    beacon_z = far_away;
    for (i = 0; i < danger; ++i)
        spawn((unsigned char)(i == 1 ? BODY_LANCER : BODY_RAIDER), (long)flight_random(1600) - 800,
              (long)flight_random(800) - 400, 1800 + 900L * i);
    spawn(BODY_ROCK, 500, -200, far_away / 2);
    spawn(BODY_ROCK, -600, 250, far_away / 4 * 3);
    mode = MODE_FLIGHT;
    say(TEXT_launched);
}

static void damage(int amount)
{
    hull -= amount;
    hurt = 3;
    say(TEXT_hit);
    if (hull <= 0) { hull = 0; ending = 1; }
}

static void shoot(void)
{
    int i, best = -1;
    long x, y, z, best_z = rule(RULES_laser_range);
    for (i = 0; i < BODIES; ++i) {
        if (bodies[i].kind == BODY_NONE || bodies[i].kind == BODY_POD) continue;
        seen(bodies[i].x, bodies[i].y, bodies[i].z, &x, &y, &z);
        if (z <= 0 || z >= best_z || labs(x) * 8 > z + 700 || labs(y) * 8 > z + 700) continue;
        best = i;
        best_z = z;
    }
    if (best < 0) return;
    bodies[best].hp -= rule(RULES_laser);
    if (bodies[best].hp > 0) { say(TEXT_strike); return; }
    if (bodies[best].kind == BODY_ROCK) { bodies[best].kind = BODY_NONE; say(TEXT_rock); return; }
    credits += foes[bodies[best].kind - BODY_RAIDER].bounty;
    ++kills;
    bodies[best].kind = BODY_POD;
    say(TEXT_kill);
}

static void move_bodies(void)
{
    int i;
    long dx, dy, dz, away;
    for (i = 0; i < BODIES; ++i) {
        Body *b = &bodies[i];
        if (b->kind == BODY_NONE) continue;
        b->spin = (unsigned char)(b->spin + 2);
        dx = ship_x - b->x; dy = ship_y - b->y; dz = ship_z - b->z;
        away = reach(dx, dy, dz);
        if (b->kind == BODY_POD) {
            if (away < 260) {
                b->kind = BODY_NONE;
                if (cargo_used() < rule(RULES_cargo)) { ++cargo[3]; say(TEXT_pod); }
            }
        } else if (b->kind == BODY_ROCK) {
            if (away < 220) { b->kind = BODY_NONE; damage(rule(RULES_rock)); }
        } else {
            int pace = foes[b->kind - BODY_RAIDER].speed;
            if (away > 700) {
                b->x += dx * pace / away;
                b->y += dy * pace / away;
                b->z += dz * pace / away;
            } else {
                b->x += pace;       /* too close: slide past */
                b->z += pace;
            }
            if (b->cool) --b->cool;
            else {
                b->cool = (unsigned char)foes[b->kind - BODY_RAIDER].delay;
                if (away < 2600 && flight_random(100) < (unsigned short)(foes[b->kind - BODY_RAIDER].aim + (kills < 20 ? kills : 20)))
                    damage(foes[b->kind - BODY_RAIDER].damage);
            }
        }
    }
}

static void fly(unsigned int acts)
{
    long step, x, y, z;
    if (acts & ACT(left)) { turn_dir = -1; turn_time = 4; }
    if (acts & ACT(right)) { turn_dir = 1; turn_time = 4; }
    if (acts & ACT(up)) { tilt_dir = 1; tilt_time = 4; }
    if (acts & ACT(down)) { tilt_dir = -1; tilt_time = 4; }
    if ((acts & ACT(faster)) && speed < 8) ++speed;
    if ((acts & ACT(slower)) && speed > 1) --speed;
    if (turn_time) { --turn_time; yaw = (unsigned char)(yaw + turn_dir); }
    if (tilt_time) {
        signed char next = (signed char)((signed char)pitch + tilt_dir);
        --tilt_time;
        if (next >= -40 && next <= 40) pitch = (unsigned char)next;
    }
    step = (long)speed * rule(RULES_thrust);
    x = sine_of(yaw) * cosine_of(pitch) / 256;
    y = sine_of(pitch);
    z = cosine_of(yaw) * cosine_of(pitch) / 256;
    ship_x += x * step / 256;
    ship_y += y * step / 256;
    ship_z += z * step / 256;
    if (heat) heat -= heat > 1 ? 2 : 1;
    if (flash) --flash;
    if (hurt) --hurt;
    if ((acts & ACT(fire)) && heat < 80) {
        heat += 18;
        flash = 2;
        shoot();
    }
    move_bodies();
    if (ending >= 0) return;
    if (reach(beacon_x - ship_x, beacon_y - ship_y, beacon_z - ship_z) < rule(RULES_dock_range)) {
        port = dest;
        dest = (unsigned char)((port + 1) % PORTS_COUNT);
        cursor = 0;
        mode = MODE_DOCK;
        say(TEXT_docked);
    }
}

static void trade(unsigned int acts)
{
    long cost = price(port, cursor);
    if (acts & ACT(up)) cursor = (unsigned char)((cursor + GOODS - 1) % GOODS);
    if (acts & ACT(down)) cursor = (unsigned char)((cursor + 1) % GOODS);
    if (acts & ACT(right)) {
        if (credits >= cost && cargo_used() < rule(RULES_cargo)) { ++cargo[cursor]; credits -= cost; }
        else say(TEXT_nofunds);
    }
    if ((acts & ACT(left)) && cargo[cursor]) { --cargo[cursor]; credits += cost; }
    if (acts & ACT(faster)) {
        if (credits >= rule(RULES_repair_price) && hull < rule(RULES_hull)) {
            credits -= rule(RULES_repair_price);
            hull += 10;
            if (hull > rule(RULES_hull)) hull = rule(RULES_hull);
            say(TEXT_repaired);
        }
    }
    if (acts & ACT(fire)) mode = MODE_CHART;
}

static void lantern_step(unsigned int acts)
{
    if (ending >= 0) return;
    if (acts & ACT(quit)) { ending = 2; return; }
    if (message_time) --message_time;
    if (mode == MODE_TITLE) {
        if (acts & ACT(fire)) { mode = MODE_DOCK; say(TEXT_docked); }
    } else if (mode == MODE_DOCK) {
        trade(acts);
    } else if (mode == MODE_CHART) {
        if (acts & ACT(left)) do dest = (unsigned char)((dest + PORTS_COUNT - 1) % PORTS_COUNT); while (dest == port);
        if (acts & ACT(right)) do dest = (unsigned char)((dest + 1) % PORTS_COUNT); while (dest == port);
        if (acts & ACT(down)) mode = MODE_DOCK;
        else if (acts & ACT(fire)) launch();
    } else {
        fly(acts);
    }
    if (mode == MODE_DOCK && ending < 0 && credits >= rule(RULES_goal_credits)) ending = 0;
}

#ifdef RETRO_TEST_HOOKS
#include <stdio.h>
static const char *test_endings[] = { "win", "lose", "quit" };
static int test_ending(void) { return ending; }
static void test_dump(void)
{
    printf("credits=%ld\nhull=%d\nkills=%d\nport=%u\ncargo=%d\n", credits, hull, kills, (unsigned)port, cargo_used());
}

/* The test pilot (script key 'z'): trades the best cargo and flies to the chosen port through the same controls. */
static unsigned int lantern_pilot(void)
{
    unsigned char g, p, best_port = port, best_good = 0;
    long gain, best = -30000, x, y, z;
    int i;
    for (p = 0; p < PORTS_COUNT; ++p)
        for (g = 0; g < GOODS; ++g) {
            gain = price(p, g) - price(port, g);
            if (p != port && gain * 100 / price(port, g) > best) { best = gain * 100 / price(port, g); best_port = p; best_good = g; }
        }
    if (mode == MODE_TITLE) return ACT(fire);
    if (mode == MODE_DOCK) {
        for (g = 0; g < GOODS; ++g)
            if (cargo[g] && g != best_good) { if (cursor != g) return ACT(down); return ACT(left); }
        if (hull < rule(RULES_hull) - 30 && credits >= rule(RULES_repair_price)) return ACT(faster);
        if (cargo_used() < rule(RULES_cargo) && credits >= price(port, best_good)) {
            if (cursor != best_good) return ACT(down);
            return ACT(right);
        }
        return ACT(fire);
    }
    if (mode == MODE_CHART) return dest == best_port ? ACT(fire) : ACT(right);
    /* A raider close ahead comes first. */
    for (i = 0; i < BODIES; ++i) {
        if (bodies[i].kind != BODY_RAIDER && bodies[i].kind != BODY_LANCER) continue;
        seen(bodies[i].x, bodies[i].y, bodies[i].z, &x, &y, &z);
        if (z > 0 && z < 2200) goto steer;
    }
    seen(beacon_x, beacon_y, beacon_z, &x, &y, &z);
steer:
    {
        unsigned int acts = 0;
        if (z <= 0 || labs(x) * 12 > z) acts |= x < 0 ? ACT(left) : ACT(right);
        if (labs(y) * 12 > (z > 0 ? z : -z)) acts |= y < 0 ? ACT(down) : ACT(up);
        if (speed < 8) acts |= ACT(faster);
        if (z > 0 && labs(x) * 8 < z + 600 && labs(y) * 8 < z + 600) {
            for (i = 0; i < BODIES; ++i)
                if (bodies[i].kind == BODY_RAIDER || bodies[i].kind == BODY_LANCER || bodies[i].kind == BODY_ROCK) {
                    long bx, by, bz;
                    seen(bodies[i].x, bodies[i].y, bodies[i].z, &bx, &by, &bz);
                    if (bz > 0 && bz < rule(RULES_laser_range) && labs(bx) * 8 < bz + 700 && labs(by) * 8 < bz + 700) acts |= ACT(fire);
                }
        }
        return acts;
    }
}
#endif
#endif
