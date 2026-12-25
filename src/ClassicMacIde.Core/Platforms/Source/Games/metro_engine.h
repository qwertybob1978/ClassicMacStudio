#ifndef CMS_METRO_ENGINE_H
#define CMS_METRO_ENGINE_H

/* Metro Planner: the city simulation. Integer maths only, one seeded LCG, no platform calls. The tables (tool costs,
 * rates, scenarios, starting terrain) come from metro.cmdata through metro_data.h, so editing the Data tables changes
 * the rules. One month is one call of tick_month(); the order of its steps is documented in the developer manual. */

#include <stdio.h>
#include <stdlib.h>
#include "metro_data.h"

#ifndef RETRO_QUIT
#define RETRO_QUIT 257
#endif

#define MW 32
#define MH 18
#define MN 576

enum { K_GRASS, K_WATER, K_FOREST, K_ROAD, K_RES, K_COM, K_IND, K_WIRE, K_PLANT, K_PARK, K_POLICE, K_FIRE, K_RUBBLE, K_BURN };
enum { F_POWER = 1, F_ROAD = 2, F_POLICE = 4, F_FIRE = 8 };
enum { TOOL_RES, TOOL_COM, TOOL_IND, TOOL_ROAD, TOOL_WIRE, TOOL_PLANT, TOOL_PARK, TOOL_POLICE, TOOL_FIRE, TOOL_BULL, TOOL_COUNT };
enum { END_WIN, END_BANKRUPT, END_DISMISSED, END_QUIT };
enum { EV_NONE, EV_CLICK, EV_BUILD, EV_ALARM, EV_ERROR };
enum { VIEW_NORMAL, VIEW_POWER, VIEW_POLLUTION, VIEW_CRIME, VIEW_VALUE, VIEW_COUNT };

#if TOOLS_COUNT != 10 || SCENARIOS_COUNT < 1 || TERRAIN_COUNT != MH * SCENARIOS_COUNT || TUNING_COUNT != 1
#error Metro Planner needs 10 tools, 18 terrain rows for each scenario, 1 tuning row and at least 1 scenario
#endif

#define TUNE (tuning[0])
#define IDX(x, y) ((unsigned short)((y) * MW + (x)))

static const unsigned char tool_kind[TOOL_COUNT] =
    { K_RES, K_COM, K_IND, K_ROAD, K_WIRE, K_PLANT, K_PARK, K_POLICE, K_FIRE, K_GRASS };

static unsigned char kind[MN], lvl[MN], flg[MN], lv[MN], pol[MN];
static unsigned short queue_cells[MN];
static unsigned short rng_state, months, pop, jobs_c, jobs_i, road_count, hist[12];
static long funds, income, upkeep;
static signed char dem_r, dem_c, dem_i;
static unsigned char cx, cy, tool, scenario_index, view, low_months, pol_avg, crime_avg, approval, jam, unemp;
static unsigned char tax, running, dirty, plants, events, quit_flag;
static int ending;
static char note[33];

static unsigned char rnd(void)
{
    rng_state = (unsigned short)(rng_state * 25173u + 13849u);
    return (unsigned char)(rng_state >> 8);
}

/* Two calls in separate statements: C leaves the order of evaluation inside one expression open, and the game must
 * play the same on every compiler. */
static unsigned short rnd16(void)
{
    unsigned short high = rnd();
    unsigned short low = rnd();
    return (unsigned short)((high << 8) | low);
}

static unsigned char rnd100(void)
{
    return (unsigned char)(((unsigned)rnd() * 100u) >> 8);
}

static void say(const char *text, unsigned char event)
{
    unsigned char i;
    for (i = 0; i < 32 && text[i]; ++i) note[i] = text[i];
    note[i] = '\0';
    if (event > events) events = event;
    dirty = 1;
}

static signed char clamp100(int value)
{
    return (signed char)(value > 100 ? 100 : value < -100 ? -100 : value);
}

static unsigned char crime_at(unsigned short i)
{
    int value = (int)lvl[i] * 10 + (255 - lv[i]) / 8 - ((flg[i] & F_POLICE) ? 40 : 0);
    return (unsigned char)(value < 0 ? 0 : value > 255 ? 255 : value);
}

static unsigned char is_zone(unsigned char k)
{
    return k == K_RES || k == K_COM || k == K_IND;
}

/* Which cells carry power: plants, power lines and every building; roads, rubble and open land do not. */
static unsigned char conducts(unsigned char k)
{
    return k == K_WIRE || k == K_PLANT || k == K_PARK || k == K_POLICE || k == K_FIRE || is_zone(k);
}

/* Power: a flood fill from every plant. Zones use one unit of the plants' capacity each; lines are free. */
static void refresh_net(void)
{
    unsigned short i, head = 0, tail = 0, n;
    unsigned char x, y, d, dx, dy;
    int budget;
    plants = 0;
    for (i = 0; i < MN; ++i) {
        flg[i] &= (unsigned char)~(F_POWER | F_ROAD);
        if (kind[i] == K_PLANT) { flg[i] |= F_POWER; queue_cells[tail++] = i; ++plants; }
    }
    budget = (int)plants * TUNE.power_cap;
    while (head < tail) {
        i = queue_cells[head++];
        x = (unsigned char)(i % MW); y = (unsigned char)(i / MW);
        for (d = 0; d < 4; ++d) {
            if (d == 0) { if (x == 0) continue; n = (unsigned short)(i - 1); }
            else if (d == 1) { if (x == MW - 1) continue; n = (unsigned short)(i + 1); }
            else if (d == 2) { if (y == 0) continue; n = (unsigned short)(i - MW); }
            else { if (y == MH - 1) continue; n = (unsigned short)(i + MW); }
            if ((flg[n] & F_POWER) || !conducts(kind[n])) continue;
            if (is_zone(kind[n])) {
                if (budget <= 0) continue;
                --budget;
            }
            flg[n] |= F_POWER;
            queue_cells[tail++] = n;
        }
    }
    /* Road access: a road in the eight neighbouring cells. */
    for (i = 0; i < MN; ++i) {
        if (!is_zone(kind[i])) continue;
        x = (unsigned char)(i % MW); y = (unsigned char)(i / MW);
        for (dy = (unsigned char)(y ? y - 1 : 0); dy <= (unsigned char)(y < MH - 1 ? y + 1 : y); ++dy)
            for (dx = (unsigned char)(x ? x - 1 : 0); dx <= (unsigned char)(x < MW - 1 ? x + 1 : x); ++dx)
                if (kind[IDX(dx, dy)] == K_ROAD) flg[i] |= F_ROAD;
    }
}

static void splat(unsigned char *map, unsigned char x, unsigned char y, unsigned char radius, int strength, int sign)
{
    unsigned char x0 = (unsigned char)(x > radius ? x - radius : 0), y0 = (unsigned char)(y > radius ? y - radius : 0);
    unsigned char x1 = (unsigned char)(x + radius < MW ? x + radius : MW - 1), y1 = (unsigned char)(y + radius < MH ? y + radius : MH - 1);
    unsigned char dx, dy, ax, ay, dist;
    int value;
    for (dy = y0; dy <= y1; ++dy)
        for (dx = x0; dx <= x1; ++dx) {
            ax = (unsigned char)(dx > x ? dx - x : x - dx);
            ay = (unsigned char)(dy > y ? dy - y : y - dy);
            dist = ax > ay ? ax : ay;
            value = (int)map[IDX(dx, dy)] + sign * (strength / (dist + 1));
            map[IDX(dx, dy)] = (unsigned char)(value < 0 ? 0 : value > 255 ? 255 : value);
        }
}

static void cover(unsigned char x, unsigned char y, unsigned char radius, unsigned char flag)
{
    unsigned char dx, dy;
    unsigned char x1 = (unsigned char)(x + radius < MW ? x + radius : MW - 1), y1 = (unsigned char)(y + radius < MH ? y + radius : MH - 1);
    for (dy = (unsigned char)(y > radius ? y - radius : 0); dy <= y1; ++dy)
        for (dx = (unsigned char)(x > radius ? x - radius : 0); dx <= x1; ++dx) flg[IDX(dx, dy)] |= flag;
}

/* Pollution, land value and the police and fire coverage flags. */
static void update_maps(void)
{
    unsigned short i;
    unsigned char x, y, k;
    int value;
    long sum_pol = 0, sum_crime = 0, zones = 0;
    for (i = 0; i < MN; ++i) { pol[i] = 0; flg[i] &= (unsigned char)~(F_POLICE | F_FIRE); lv[i] = (unsigned char)TUNE.land_base; }
    for (i = 0; i < MN; ++i) {
        x = (unsigned char)(i % MW); y = (unsigned char)(i / MW); k = kind[i];
        if (k == K_IND && lvl[i]) splat(pol, x, y, 3, 20 + lvl[i] * 20, 1);
        else if (k == K_PLANT) splat(pol, x, y, 3, 80, 1);
        else if (k == K_POLICE) cover(x, y, tools[TOOL_POLICE].radius, F_POLICE);
        else if (k == K_FIRE) cover(x, y, tools[TOOL_FIRE].radius, F_FIRE);
    }
    for (i = 0; i < MN; ++i) {
        x = (unsigned char)(i % MW); y = (unsigned char)(i / MW); k = kind[i];
        if (k == K_PARK) { splat(pol, x, y, 2, 40, -1); splat(lv, x, y, tools[TOOL_PARK].radius, TUNE.park_bonus, 1); }
        else if (k == K_WATER) splat(lv, x, y, 2, TUNE.water_bonus, 1);
    }
    for (i = 0; i < MN; ++i) {
        value = (int)lv[i] - pol[i] / 4 + ((flg[i] & F_POLICE) ? 8 : 0);
        lv[i] = (unsigned char)(value < 0 ? 0 : value > 255 ? 255 : value);
        if (is_zone(kind[i])) { sum_pol += pol[i]; sum_crime += crime_at(i); ++zones; }
    }
    pol_avg = zones ? (unsigned char)(sum_pol / zones) : 0;
    crime_avg = zones ? (unsigned char)(sum_crime / zones) : 0;
}

static unsigned short pop_of(unsigned char k, unsigned char l)
{
    if (l == 0) return 0;
    if (k == K_RES) return l == 1 ? TUNE.res1 : l == 2 ? TUNE.res2 : TUNE.res3;
    if (k == K_COM) return l == 1 ? TUNE.com1 : l == 2 ? TUNE.com2 : TUNE.com3;
    return l == 1 ? TUNE.ind1 : l == 2 ? TUNE.ind2 : TUNE.ind3;
}

static void count_city(void)
{
    unsigned short i;
    pop = jobs_c = jobs_i = road_count = 0;
    for (i = 0; i < MN; ++i) {
        if (kind[i] == K_ROAD) ++road_count;
        else if (kind[i] == K_RES) pop = (unsigned short)(pop + pop_of(K_RES, lvl[i]));
        else if (kind[i] == K_COM) jobs_c = (unsigned short)(jobs_c + pop_of(K_COM, lvl[i]));
        else if (kind[i] == K_IND) jobs_i = (unsigned short)(jobs_i + pop_of(K_IND, lvl[i]));
    }
}

static void compute_demand(void)
{
    int penalty = ((int)tax - (int)TUNE.tax_default) * 4;
    int jobs = (int)jobs_c + (int)jobs_i, trips, cap, p = (int)pop;
    dem_r = clamp100((jobs * 4 / 3 + 30 - p) * 2 - penalty);
    dem_c = clamp100((p / 4 - (int)jobs_c + 6) * 3 - penalty);
    dem_i = clamp100((p / 2 - (int)jobs_i + 6) * 3 - penalty);
    trips = p / 6 + jobs / 6;
    cap = (int)road_count * TUNE.road_cap;
    jam = (unsigned char)(cap > 0 ? (trips * 100 / cap > 250 ? 250 : trips * 100 / cap) : (trips > 0 ? 250 : 0));
    unemp = (unsigned char)(p > 60 && p > jobs * 4 / 3 ? (p - jobs * 4 / 3) * 100 / p : 0);
}

static void grow(unsigned char cap)
{
    unsigned short i, n, start = (unsigned short)(rnd16() % MN);
    unsigned char k, promos = 0, f;
    signed char d;
    f = (unsigned char)(jam <= 100 ? 100 : 10000 / jam);
    for (n = 0; n < MN; ++n) {
        i = (unsigned short)(start + n);
        if (i >= MN) i = (unsigned short)(i - MN);
        k = kind[i];
        if (!is_zone(k)) continue;
        d = k == K_RES ? dem_r : k == K_COM ? dem_c : dem_i;
        if (!(flg[i] & F_POWER) || !(flg[i] & F_ROAD)) {
            if (lvl[i] && rnd100() < 20) --lvl[i];
            continue;
        }
        if (d > 0) {
            if (lvl[i] >= 3 || promos >= cap || rnd100() >= (unsigned char)((int)d * f / 100)) continue;
            if (k != K_IND && lvl[i] == 1 && lv[i] < TUNE.need2) continue;
            if (k != K_IND && lvl[i] == 2 && lv[i] < TUNE.need3) continue;
            if (k == K_RES && lvl[i] >= 1 && pol[i] > TUNE.res_pollution) continue;
            ++lvl[i];
            ++promos;
        } else if (d < 0 && lvl[i] && rnd100() < (unsigned char)(-d / 2)) --lvl[i];
    }
}

static unsigned char burnable(unsigned char k)
{
    return is_zone(k) || k == K_WIRE || k == K_PLANT || k == K_PARK || k == K_POLICE || k == K_FIRE;
}

static void burn_step(void)
{
    unsigned short i, n;
    unsigned char x, y, d, chance;
    for (i = 0; i < MN; ++i) {
        if (kind[i] != K_BURN) continue;
        if (lvl[i] > 3) { --lvl[i]; continue; }
        chance = (flg[i] & F_FIRE) ? 3 : 10;
        x = (unsigned char)(i % MW); y = (unsigned char)(i / MW);
        for (d = 0; d < 4; ++d) {
            if (lvl[i] < 2) break;
            if (d == 0) { if (x == 0) continue; n = (unsigned short)(i - 1); }
            else if (d == 1) { if (x == MW - 1) continue; n = (unsigned short)(i + 1); }
            else if (d == 2) { if (y == 0) continue; n = (unsigned short)(i - MW); }
            else { if (y == MH - 1) continue; n = (unsigned short)(i + MW); }
            if (burnable(kind[n]) && rnd100() < chance) { kind[n] = K_BURN; lvl[n] = 4; }
        }
        if (lvl[i] <= ((flg[i] & F_FIRE) ? 2 : 1)) { kind[i] = K_RUBBLE; lvl[i] = 0; }
        else lvl[i] = (unsigned char)(lvl[i] - ((flg[i] & F_FIRE) ? 2 : 1));
    }
}

static void disaster(void)
{
    unsigned short i, n, start = (unsigned short)(rnd16() % MN);
    unsigned char x, y, dx, dy;
    char text[33];
    if (rnd100() >= scenarios[scenario_index].disaster) return;
    if (rnd100() < 70) {
        for (n = 0; n < MN; ++n) {
            i = (unsigned short)(start + n);
            if (i >= MN) i = (unsigned short)(i - MN);
            if (burnable(kind[i])) {
                kind[i] = K_BURN; lvl[i] = 4;
                sprintf(text, "FIRE AT %u,%u!", (unsigned)(i % MW), (unsigned)(i / MW));
                say(text, EV_ALARM);
                return;
            }
        }
        return;
    }
    for (n = 0; n < MN; ++n) {
        i = (unsigned short)(start + n);
        if (i >= MN) i = (unsigned short)(i - MN);
        if (kind[i] != K_WATER) continue;
        x = (unsigned char)(i % MW); y = (unsigned char)(i / MW);
        for (dy = (unsigned char)(y > 2 ? y - 2 : 0); dy <= (unsigned char)(y + 2 < MH ? y + 2 : MH - 1); ++dy)
            for (dx = (unsigned char)(x > 2 ? x - 2 : 0); dx <= (unsigned char)(x + 2 < MW ? x + 2 : MW - 1); ++dx)
                if (kind[IDX(dx, dy)] != K_WATER && kind[IDX(dx, dy)] != K_GRASS && kind[IDX(dx, dy)] != K_FOREST) {
                    kind[IDX(dx, dy)] = K_RUBBLE; lvl[IDX(dx, dy)] = 0;
                }
        sprintf(text, "FLOOD NEAR %u,%u!", (unsigned)x, (unsigned)y);
        say(text, EV_ALARM);
        return;
    }
}

static unsigned char upkeep_of(unsigned char k)
{
    if (k == K_ROAD) return tools[TOOL_ROAD].upkeep;
    if (k == K_WIRE) return tools[TOOL_WIRE].upkeep;
    if (k == K_PLANT) return tools[TOOL_PLANT].upkeep;
    if (k == K_PARK) return tools[TOOL_PARK].upkeep;
    if (k == K_POLICE) return tools[TOOL_POLICE].upkeep;
    if (k == K_FIRE) return tools[TOOL_FIRE].upkeep;
    return 0;
}

static void finance(void)
{
    unsigned short i;
    long base, lv_sum = 0, zones = 0, factor;
    upkeep = 0;
    for (i = 0; i < MN; ++i) {
        upkeep += upkeep_of(kind[i]);
        if (is_zone(kind[i]) && lvl[i]) { lv_sum += lv[i]; ++zones; }
    }
    base = (long)pop * TUNE.tax_res + (long)jobs_c * TUNE.tax_job + (long)jobs_i * TUNE.tax_job;
    factor = 60 + (zones ? lv_sum / zones : 0) / 3;
    income = base * tax / TUNE.tax_div * factor / 100;
    funds += income - upkeep;
}

static void judge(void)
{
    int value = 100 - (int)tax * 4 - ((int)pol_avg + (int)crime_avg) / 8 - (jam > 100 ? (jam - 100) / 5 : 0) - (int)unemp / 4;
    approval = (unsigned char)(value < 0 ? 0 : value > 100 ? 100 : value);
    low_months = approval < TUNE.approval_floor ? (unsigned char)(low_months + 1) : 0;
    if (pop >= scenarios[scenario_index].goal && funds > 0) { ending = END_WIN; say("YOUR CITY THRIVES! YOU WIN", EV_BUILD); }
    else if (funds < -(long)TUNE.debt_limit) { ending = END_BANKRUPT; say("BANKRUPT. THE BANK TAKES OVER", EV_ALARM); }
    else if (low_months >= TUNE.dismiss_months) { ending = END_DISMISSED; say("THE COUNCIL DISMISSES YOU", EV_ALARM); }
}

static void tick_month(void)
{
    unsigned char i;
    refresh_net();
    update_maps();
    count_city();
    compute_demand();
    grow(scenarios[scenario_index].growth);
    burn_step();
    disaster();
    refresh_net();
    update_maps();
    count_city();
    compute_demand();
    finance();
    ++months;
    for (i = 0; i < 11; ++i) hist[i] = hist[i + 1];
    hist[11] = pop;
    judge();
    dirty = 1;
}

static void new_city(unsigned char index)
{
    unsigned short i;
    unsigned char x, y, c;
    scenario_index = index;
    rng_state = scenarios[index].seed;
    funds = (long)scenarios[index].funds;
    tax = TUNE.tax_default;
    months = 0; pop = jobs_c = jobs_i = 0; income = upkeep = 0;
    cx = 16; cy = 9; tool = TOOL_ROAD; view = VIEW_NORMAL; low_months = 0; running = 0;
    ending = -1; approval = 100; events = EV_NONE; note[0] = '\0';
    for (i = 0; i < 12; ++i) hist[i] = 0;
    for (y = 0; y < MH; ++y)
        for (x = 0; x < MW; ++x) {
            c = (unsigned char)terrain[(unsigned short)index * MH + y].row[x];
            i = IDX(x, y);
            kind[i] = c == '~' ? K_WATER : c == 'T' ? K_FOREST : K_GRASS;
            lvl[i] = 0; flg[i] = 0; lv[i] = 0; pol[i] = 0;
        }
    refresh_net();
    update_maps();
    count_city();
    compute_demand();
    dirty = 1;
}

static const char *kind_name(unsigned char k)
{
    static const char *const names[] = { "GRASS", "WATER", "FOREST", "ROAD", "HOUSING", "SHOPS", "INDUSTRY", "POWER LINE",
                                         "POWER PLANT", "PARK", "POLICE", "FIRE DEPT", "RUBBLE", "FIRE" };
    return names[k];
}

static void apply_tool(void)
{
    unsigned short i = IDX(cx, cy);
    unsigned char k = kind[i];
    long cost = tools[tool].cost;
    if (ending >= 0) return;
    if (tool == TOOL_BULL) {
        if (k == K_WATER) { say("CAN'T CLEAR WATER", EV_ERROR); return; }
        if (k == K_GRASS) return;
        if (funds < cost) { say("NOT ENOUGH FUNDS", EV_ERROR); return; }
        funds -= cost; kind[i] = K_GRASS; lvl[i] = 0;
        refresh_net(); count_city();
        say("CLEARED", EV_CLICK);
        return;
    }
    if (k != K_GRASS && k != K_FOREST && k != K_RUBBLE) { say("SITE NOT CLEAR", EV_ERROR); return; }
    if (funds < cost) { say("NOT ENOUGH FUNDS", EV_ERROR); return; }
    funds -= cost;
    kind[i] = tool_kind[tool];
    lvl[i] = 0;
    refresh_net();
    count_city();
    say(tool == TOOL_PLANT ? "POWER PLANT BUILT" : tool == TOOL_POLICE ? "POLICE STATION BUILT" :
        tool == TOOL_FIRE ? "FIRE STATION BUILT" : "BUILT", EV_BUILD);
}

static void move_cursor(int dx, int dy)
{
    int x = (int)cx + dx, y = (int)cy + dy;
    if (x < 0 || x >= MW || y < 0 || y >= MH) return;
    cx = (unsigned char)x; cy = (unsigned char)y;
    dirty = 1;
}

/* The scripted frame of the game: one key per call. */
static void metro_key(int key)
{
    if (key == RETRO_QUIT || key == 27 || key == 'q' || key == 'Q') { quit_flag = 1; if (ending < 0) ending = END_QUIT; return; }
    if (ending >= 0) {
        if (key == 'r' || key == 'R') new_city(scenario_index);
        else if (key == 'c' || key == 'C') new_city((unsigned char)((scenario_index + 1) % SCENARIOS_COUNT));
        return;
    }
    if (key == 'w' || key == 'W') move_cursor(0, -1);
    else if (key == 's' || key == 'S') move_cursor(0, 1);
    else if (key == 'a' || key == 'A') move_cursor(-1, 0);
    else if (key == 'd' || key == 'D') move_cursor(1, 0);
    else if (key == ' ') apply_tool();
    else if (key == 'e' || key == 'E') { unsigned char keep = tool; tool = TOOL_BULL; apply_tool(); tool = keep; }
    else if ((key >= '1' && key <= '9') || key == '0') { tool = (unsigned char)(key == '0' ? TOOL_BULL : key - '1'); events = EV_CLICK; dirty = 1; }
    else if (key == 'n' || key == 'N') tick_month();
    else if (key == 'p' || key == 'P') { running = (unsigned char)!running; say(running ? "RUNNING" : "PAUSED", EV_CLICK); }
    else if (key == '+' || key == '=') { if (tax < TUNE.tax_max) { ++tax; say("TAX RAISED", EV_CLICK); } }
    else if (key == '-' || key == '_') { if (tax > 0) { --tax; say("TAX LOWERED", EV_CLICK); } }
    else if (key == 'v' || key == 'V') { view = (unsigned char)((view + 1) % VIEW_COUNT); events = EV_CLICK; dirty = 1; }
    else if (key == 'R') new_city(scenario_index);
    else if (key == 'C') new_city((unsigned char)((scenario_index + 1) % SCENARIOS_COUNT));
}

#ifdef RETRO_TEST_HOOKS
#include <stdio.h>
static const char *test_endings[] = { "win", "bankrupt", "dismissed", "quit" };
static int test_ending(void) { return ending; }
static void test_dump(void)
{
    unsigned char x, y;
    if (getenv("METRO_DEBUG")) {
        for (y = 8; y < 14; ++y) {
            for (x = 8; x < 27; ++x) printf("%c%u ", "gwfrRCIwPpLFxb"[kind[IDX(x, y)]], (unsigned)lvl[IDX(x, y)]);
            printf("\n");
            for (x = 8; x < 27; ++x) printf("%03u ", (unsigned)lv[IDX(x, y)]);
            printf("\n");
            for (x = 8; x < 27; ++x) printf("%03u ", (unsigned)pol[IDX(x, y)]);
            printf("\n");
        }
    }
    printf("pop=%u\nfunds=%ld\nmonths=%u\ntax=%u\napproval=%u\nroads=%u\nplants=%u\njam=%u\n",
           (unsigned)pop, funds, (unsigned)months, (unsigned)tax, (unsigned)approval, (unsigned)road_count, (unsigned)plants, (unsigned)jam);
    printf("jobs_c=%u\njobs_i=%u\ndem_r=%d\ndem_c=%d\ndem_i=%d\nincome=%ld\nupkeep=%ld\ncrime=%u\npollution=%u\n",
           (unsigned)jobs_c, (unsigned)jobs_i, (int)dem_r, (int)dem_c, (int)dem_i, income, upkeep, (unsigned)crime_avg, (unsigned)pol_avg);
}
#endif
#endif
