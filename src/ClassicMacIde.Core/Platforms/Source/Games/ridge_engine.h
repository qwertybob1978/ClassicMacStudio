/*
 * ridge_engine.h - Ridgefall: a first person shooter in an open landscape (see retro_terrain.h for the renderer).
 * The whole game, its frame and its palette are here and portable; a platform file only reads keys, shows the
 * frame and loads the maps. Include once, after "ridge_data.h" (generated from assets/ by ClassicStudio).
 */
#ifndef RIDGE_ENGINE_H
#define RIDGE_ENGINE_H

#include "retro_terrain.h"

/* keys held during a tick */
#define RG_FORWARD 1
#define RG_BACK 2
#define RG_LEFT 4
#define RG_RIGHT 8
#define RG_STRAFE_LEFT 16
#define RG_STRAFE_RIGHT 32
#define RG_LOOK_UP 64
#define RG_LOOK_DOWN 128
#define RG_FIRE 256
#define RG_WEAPON1 512
#define RG_WEAPON2 1024
#define RG_WEAPON3 2048
#define RG_MAP 4096

enum { RG_PLAYING, RG_WIN, RG_DEAD, RG_TIMEUP, RG_QUIT };
enum { OBJ_START = 1, OBJ_EXTRACTION, OBJ_TARGET, OBJ_DRONE, OBJ_AMMO, OBJ_HEALTH, OBJ_BOOST };
enum { PIC_TURRET, PIC_DRONE, PIC_AMMO, PIC_HEALTH, PIC_BEACON, PIC_BOOST, PIC_GRENADE, PIC_MINE, PIC_WRECK, PIC_WEAPON };

#define RG_THINGS 48
#define RG_KEY 15                       /* the transparent colour of the sprites */
#define RG_WHITE 1
#define RG_BLACK 0

typedef struct rg_thing {
    unsigned char type, alive, picture, wait;
    int hp;
    unsigned short x, y;
    int angle;
} rg_thing;

typedef struct rg_game {
    rg_thing thing[RG_THINGS];
    int things;
    unsigned short x, y;                /* 8.8 cells */
    int angle, look, health, weapon, ammo[3], cooldown, boost;
    int targets, mission, ending, show_map, flash, hurt, message_time;
    long ticks, limit;
    unsigned short seed;
    /* one grenade in the air and one mine on the ground at a time */
    unsigned short gx, gy, mx, my;
    int gz, gvz, gvx, gvy, grenade, mine;
    const char* message;
} rg_game;

static unsigned int rg_random(rg_game* g)
{
    g->seed = (unsigned short)(g->seed * 25173u + 13849u);
    return g->seed >> 4;
}

static void rg_say(rg_game* g, const char* text) { g->message = text; g->message_time = 40; }

static void rg_start(rg_game* g, const rt_map* map, int mission)
{
    int i;
    const unsigned short* o = ridge_objects + ridge_object_first[mission] * 3;
    int count = ridge_object_first[mission + 1] - ridge_object_first[mission];
    for (i = 0; i < (int)sizeof(*g); ++i) ((unsigned char*)g)[i] = 0;
    g->mission = mission;
    g->seed = 1234;
    g->health = ridge_tuning[0].health;
    g->ammo[0] = ridge_weapons[0].ammo;
    g->ammo[1] = ridge_weapons[1].ammo;
    g->ammo[2] = ridge_weapons[2].ammo;
    g->limit = (long)ridge_missions[mission].seconds * RIDGE_TICK_RATE;
    for (i = 0; i < count && g->things < RG_THINGS; ++i, o += 3) {
        unsigned short x = (unsigned short)((o[1] << 8) + 128), y = (unsigned short)((o[2] << 8) + 128);
        rg_thing* t;
        if (o[0] == OBJ_START) { g->x = x; g->y = y; continue; }
        t = &g->thing[g->things++];
        t->type = (unsigned char)o[0];
        t->alive = 1;
        t->x = x;
        t->y = y;
        if (o[0] == OBJ_TARGET) { t->picture = PIC_TURRET; t->hp = ridge_enemies[0].hp; ++g->targets; }
        else if (o[0] == OBJ_DRONE) { t->picture = PIC_DRONE; t->hp = ridge_enemies[1].hp; }
        else if (o[0] == OBJ_EXTRACTION) t->picture = PIC_BEACON;
        else t->picture = (unsigned char)(o[0] == OBJ_AMMO ? PIC_AMMO : o[0] == OBJ_HEALTH ? PIC_HEALTH : PIC_BOOST);
    }
    /* look towards the extraction point */
    for (i = 0; i < g->things; ++i) if (g->thing[i].type == OBJ_EXTRACTION) {
        long dx = (short)(g->thing[i].x - g->x), dy = (short)(g->thing[i].y - g->y), best = -0x7FFFFFFFL;
        int a;
        for (a = 0; a < RT_ANGLES; a += 8) {
            long d = dx * rt_cos(a) + dy * rt_sin(a);
            if (d > best) { best = d; g->angle = a; }
        }
    }
    (void)map;
    rg_say(g, "DESTROY THE TURRETS, THEN FIND THE BEACON");
}

/* distance in cells, the longer side plus half the shorter */
static int rg_distance(unsigned short ax, unsigned short ay, unsigned short bx, unsigned short by)
{
    int dx = (short)(ax - bx), dy = (short)(ay - by);
    if (dx < 0) dx = -(dx + 1);
    if (dy < 0) dy = -(dy + 1);
    return (dx > dy ? (dx >> 1) + (dy >> 2) : (dy >> 1) + (dx >> 2)) >> 7;
}

/* whether no hill stands between two points */
static int rg_sight(const rt_map* map, unsigned short ax, unsigned short ay, unsigned short bx, unsigned short by)
{
    int dx = (short)(bx - ax) / 16, dy = (short)(by - ay) / 16, i;
    int from = rt_ground(map, ax, ay) + 10, to = rt_ground(map, bx, by) + 8;
    for (i = 2; i < 15; ++i)
        if (rt_ground(map, (unsigned short)(ax + dx * i), (unsigned short)(ay + dy * i)) > from + (to - from) * i / 16)
            return 0;
    return 1;
}

static void rg_hit(rg_game* g, rg_thing* t, int damage)
{
    t->hp -= damage;
    if (t->hp > 0) { rg_say(g, "HIT"); return; }
    if (t->type == OBJ_TARGET) {
        t->picture = PIC_WRECK;
        t->type = 0;                    /* the wreck stays */
        --g->targets;
        rg_say(g, g->targets ? "TURRET DESTROYED" : "ALL TURRETS DOWN - REACH THE BEACON");
    } else {
        t->alive = 0;
        rg_say(g, "DRONE DOWN");
    }
}

static void rg_blast(rg_game* g, unsigned short x, unsigned short y, int weapon)
{
    int i;
    for (i = 0; i < g->things; ++i) {
        rg_thing* t = &g->thing[i];
        if (t->alive && (t->type == OBJ_TARGET || t->type == OBJ_DRONE) && rg_distance(x, y, t->x, t->y) <= ridge_weapons[weapon].blast)
            rg_hit(g, t, ridge_weapons[weapon].damage);
    }
    if (rg_distance(x, y, g->x, g->y) < ridge_weapons[weapon].blast) { g->health -= 15; g->hurt = 4; }
    g->flash = 3;
}

static void rg_fire(rg_game* g, const rt_map* map)
{
    int w = g->weapon, i;
    if (g->cooldown || !g->ammo[w] || (w == 1 && g->grenade) || (w == 2 && g->mine)) return;
    --g->ammo[w];
    g->cooldown = ridge_weapons[w].cooldown;
    g->flash = 2;
    if (w == 0) {
        rg_thing* best = 0;
        long near_depth = (long)ridge_weapons[0].range << 8;
        for (i = 0; i < g->things; ++i) {
            rg_thing* t = &g->thing[i];
            long rx = (short)(t->x - g->x), ry = (short)(t->y - g->y), depth, side;
            if (!t->alive || (t->type != OBJ_TARGET && t->type != OBJ_DRONE)) continue;
            depth = (rx * rt_cos(g->angle) + ry * rt_sin(g->angle)) >> 8;
            side = (ry * rt_cos(g->angle) - rx * rt_sin(g->angle)) >> 8;
            if (side < 0) side = -side;
            /* a little more forgiving far away */
            if (depth > 0 && depth < near_depth && side < 160 + (depth >> 5) && rg_sight(map, g->x, g->y, t->x, t->y)) {
                best = t;
                near_depth = depth;
            }
        }
        if (best) rg_hit(g, best, ridge_weapons[0].damage);
    } else if (w == 1) {
        g->grenade = 1;
        g->gx = g->x;
        g->gy = g->y;
        g->gz = (rt_ground(map, g->x, g->y) + ridge_tuning[0].eye) * 16;
        g->gvx = rt_cos(g->angle) / 2;
        g->gvy = rt_sin(g->angle) / 2;
        g->gvz = 40 + g->look;
    } else {
        g->mine = 1;
        g->mx = g->x;
        g->my = g->y;
        rg_say(g, "MINE LAID");
    }
}

static void rg_move(rg_game* g, const rt_map* map, int dx, int dy)
{
    unsigned short x = (unsigned short)(g->x + dx), y = (unsigned short)(g->y + dy);
    if (rt_walkable(map, g->x, g->y, x, g->y)) g->x = x;
    if (rt_walkable(map, g->x, g->y, g->x, y)) g->y = y;
}

static void rg_enemy(rg_game* g, const rt_map* map, rg_thing* t)
{
    int kind = t->type == OBJ_DRONE ? 1 : 0, distance = rg_distance(t->x, t->y, g->x, g->y);
    if (kind == 1) {
        int speed = ridge_enemies[1].speed;
        if (distance < ridge_enemies[1].range * 2) {                /* turn to the player */
            long rx = (short)(g->x - t->x), ry = (short)(g->y - t->y);
            long side = ry * rt_cos(t->angle) - rx * rt_sin(t->angle);
            t->angle += side > 0 ? 24 : -24;
        } else if (!(rg_random(g) & 31)) t->angle += (int)(rg_random(g) & 511) - 256;
        if (distance > 3) {
            t->x = (unsigned short)(t->x + (int)((long)rt_cos(t->angle) * speed >> 8));
            t->y = (unsigned short)(t->y + (int)((long)rt_sin(t->angle) * speed >> 8));
        }
    }
    if (t->wait) { --t->wait; return; }
    if (distance <= ridge_enemies[kind].range && rg_sight(map, t->x, t->y, g->x, g->y)) {
        t->wait = (unsigned char)ridge_enemies[kind].cooldown;
        if ((int)(rg_random(g) % 100) < ridge_enemies[kind].accuracy) {
            g->health -= ridge_enemies[kind].damage;
            g->hurt = 4;
        }
    }
}

static void rg_tick(rg_game* g, const rt_map* map, int keys)
{
    int i, speed, turn = ridge_tuning[0].turn, wading;
    if (g->ending != RG_PLAYING) return;
    ++g->ticks;
    if (g->cooldown) --g->cooldown;
    if (g->flash) --g->flash;
    if (g->hurt) --g->hurt;
    if (g->message_time) --g->message_time;
    if (g->boost) --g->boost;
    if (keys & RG_WEAPON1) g->weapon = 0;
    if (keys & RG_WEAPON2) g->weapon = 1;
    if (keys & RG_WEAPON3) g->weapon = 2;
    g->show_map = (keys & RG_MAP) != 0;
    if (keys & RG_LEFT) g->angle -= turn;
    if (keys & RG_RIGHT) g->angle += turn;
    g->angle &= RT_ANGLES - 1;
    if ((keys & RG_LOOK_UP) && g->look < 60) g->look += 6;
    if ((keys & RG_LOOK_DOWN) && g->look > -60) g->look -= 6;
    speed = ridge_tuning[0].speed;                      /* 8.8 cells a tick */
    wading = map->height[(((unsigned)(g->y >> 8) & (map->size - 1)) * map->size) + ((g->x >> 8) & (map->size - 1))] < map->water;
    if (wading) speed /= 2;
    if (g->boost) speed += speed / 2;
    {
        int fx = (int)((long)rt_cos(g->angle) * speed >> 8), fy = (int)((long)rt_sin(g->angle) * speed >> 8);
        if (keys & RG_FORWARD) rg_move(g, map, fx, fy);
        if (keys & RG_BACK) rg_move(g, map, -fx, -fy);
        if (keys & RG_STRAFE_LEFT) rg_move(g, map, fy, -fx);
        if (keys & RG_STRAFE_RIGHT) rg_move(g, map, -fy, fx);
    }
    if (keys & RG_FIRE) rg_fire(g, map);

    if (g->grenade) {
        g->gx = (unsigned short)(g->gx + g->gvx);
        g->gy = (unsigned short)(g->gy + g->gvy);
        g->gz += g->gvz;
        g->gvz -= 8;
        if (g->gz <= rt_ground(map, g->gx, g->gy) * 16) { g->grenade = 0; rg_blast(g, g->gx, g->gy, 1); }
    }
    for (i = 0; i < g->things; ++i) {
        rg_thing* t = &g->thing[i];
        int distance;
        if (!t->alive) continue;
        if (t->type == OBJ_TARGET || t->type == OBJ_DRONE) {
            if (g->mine && rg_distance(t->x, t->y, g->mx, g->my) <= 2) { g->mine = 0; rg_blast(g, g->mx, g->my, 2); continue; }
            rg_enemy(g, map, t);
            continue;
        }
        distance = rg_distance(t->x, t->y, g->x, g->y);
        if (distance > 1) continue;
        if (t->type == OBJ_AMMO) { g->ammo[0] += 20; g->ammo[1] += 3; g->ammo[2] += 1; t->alive = 0; rg_say(g, "AMMUNITION"); }
        else if (t->type == OBJ_HEALTH) {
            if (g->health >= ridge_tuning[0].health) continue;
            g->health += 40;
            if (g->health > ridge_tuning[0].health) g->health = ridge_tuning[0].health;
            t->alive = 0;
            rg_say(g, "HEALTH");
        } else if (t->type == OBJ_BOOST) { g->boost = 20 * RIDGE_TICK_RATE; t->alive = 0; rg_say(g, "BOOST"); }
        else if (t->type == OBJ_EXTRACTION) {
            if (!g->targets) g->ending = RG_WIN;
            else if (!g->message_time) rg_say(g, "THE BEACON WAITS FOR THE TURRETS");
        }
    }
    if (g->health <= 0) { g->health = 0; g->ending = RG_DEAD; }
    else if (g->ticks >= g->limit) g->ending = RG_TIMEUP;
}

/* ---------------------------------------------------------------- the frame */
static void rg_text(const rt_view* view, int x, int y, const char* s, int colour)
{
    for (; *s && x + 8 <= view->width; ++s, x += 8) {
        const unsigned char* glyph = ridge_font + (*s & 127) * 8;
        int row, bit;
        for (row = 0; row < 8 && y + row < view->height; ++row)
            for (bit = 0; bit < 8; ++bit)
                if (glyph[row] & (0x80 >> bit)) view->pixels[(unsigned)(y + row) * (unsigned)view->width + x + bit] = (unsigned char)colour;
    }
}

static void rg_number(const rt_view* view, int x, int y, const char* label, long value, int colour)
{
    char text[24], digits[10];
    int n = 0, d = 0;
    while (*label && n < 12) text[n++] = *label++;
    if (value < 0) value = 0;
    do { digits[d++] = (char)('0' + (int)(value % 10)); value /= 10; } while (value && d < 9);
    while (d) text[n++] = digits[--d];
    text[n] = 0;
    rg_text(view, x, y, text, colour);
}

static void rg_box(const rt_view* view, int x, int y, int width, int height, int colour)
{
    int row, i;
    for (row = y; row < y + height; ++row) {
        unsigned char RT_FAR* out = view->pixels + (unsigned)row * (unsigned)view->width + x;
        for (i = 0; i < width; ++i) out[i] = (unsigned char)colour;
    }
}

/* The overhead map: the ground colours, the turrets, the beacon and you. */
static void rg_map(const rg_game* g, const rt_map* map, const rt_view* view)
{
    int side = view->height - 40, i, x, y;
    int left, top = 20;
    if (side > view->width) side = view->width;
    left = (view->width - side) / 2;
    for (y = 0; y < side; ++y) {
        unsigned char RT_FAR* out = view->pixels + (unsigned)(top + y) * (unsigned)view->width + left;
        unsigned int row = (unsigned)((long)y * map->size / side) * map->size;
        for (x = 0; x < side; ++x) {
            unsigned char s = map->surface[row + (unsigned)((long)x * map->size / side)];
            out[x] = (unsigned char)(16 + ((s >> 5) - 1) * 32 + (s & 31));
        }
    }
    for (i = -1; i < g->things; ++i) {
        unsigned short tx = i < 0 ? g->x : g->thing[i].x, ty = i < 0 ? g->y : g->thing[i].y;
        if (i >= 0 && (!g->thing[i].alive || (g->thing[i].type != OBJ_TARGET && g->thing[i].type != OBJ_EXTRACTION))) continue;
        x = (int)((long)((tx >> 8) & (map->size - 1)) * side / map->size) + left;
        y = (int)((long)((ty >> 8) & (map->size - 1)) * side / map->size) + top;
        rg_box(view, x > left ? x - 1 : x, y > top ? y - 1 : y, 3, 3, i < 0 ? RG_WHITE : g->thing[i].type == OBJ_TARGET ? 2 : 7);
    }
}

static void rg_weapon(const rg_game* g, const rt_view* view)
{
    const ridge_picture* p = &ridge_pictures[PIC_WEAPON + g->weapon];
    int scale = view->height >= 150 ? 2 : 1, wide = p->width * scale * view->width / (view->height * 8 / 5);
    int tall = p->height * scale, left = view->width / 2, top = view->height - tall - 10 + (g->flash ? 3 : 0), x, y;
    for (y = 0; y < tall; ++y)
        for (x = 0; x < wide && left + x < view->width; ++x) {
            unsigned char c = ridge_pixels[p->offset + (y / scale) * p->width + x * p->width / wide];
            if (c != RG_KEY && top + y >= 0 && top + y < view->height)
                view->pixels[(unsigned)(top + y) * (unsigned)view->width + left + x] = c;
        }
}

static void rg_draw(const rg_game* g, const rt_map* map, const rt_view* view)
{
    static int order[RG_THINGS];
    static long depth[RG_THINGS];
    rt_camera camera;
    int i, j, count = 0, c = rt_cos(g->angle), s = rt_sin(g->angle);
    camera.x = g->x;
    camera.y = g->y;
    camera.angle = g->angle;
    camera.eye = rt_ground(map, g->x, g->y) + ridge_tuning[0].eye;
    camera.horizon = view->height * 2 / 5 + (int)((long)g->look * view->height / 200);
    rt_render(map, view, &camera);
    /* billboards, far ones first */
    for (i = 0; i < g->things; ++i) {
        const rg_thing* t = &g->thing[i];
        long d;
        if (!t->alive) continue;
        d = (long)(short)(t->x - g->x) * c + (long)(short)(t->y - g->y) * s;
        for (j = count++; j > 0 && depth[j - 1] < d; --j) { depth[j] = depth[j - 1]; order[j] = order[j - 1]; }
        depth[j] = d;
        order[j] = i;
    }
    for (i = 0; i < count; ++i) {
        const rg_thing* t = &g->thing[order[i]];
        const ridge_picture* p = &ridge_pictures[t->picture];
        int base = rt_ground(map, t->x, t->y) + (t->type == OBJ_DRONE ? 6 : 0);
        rt_billboard(view, &camera, t->x, t->y, base, ridge_pixels + p->offset, p->width, p->height, p->tall, RG_KEY);
    }
    if (g->grenade) {
        const ridge_picture* p = &ridge_pictures[PIC_GRENADE];
        rt_billboard(view, &camera, g->gx, g->gy, g->gz / 16, ridge_pixels + p->offset, p->width, p->height, p->tall, RG_KEY);
    }
    if (g->mine) {
        const ridge_picture* p = &ridge_pictures[PIC_MINE];
        rt_billboard(view, &camera, g->mx, g->my, rt_ground(map, g->mx, g->my), ridge_pixels + p->offset, p->width, p->height, p->tall, RG_KEY);
    }
    if (g->show_map) rg_map(g, map, view);
    else {
        rg_weapon(g, view);
        rg_box(view, view->width / 2 - 2, camera.horizon, 5, 1, RG_WHITE);        /* sights */
        rg_box(view, view->width / 2, camera.horizon - 3, 1, 7, RG_WHITE);
    }
    /* head-up display */
    rg_box(view, 0, view->height - 10, view->width, 10, RG_BLACK);
    {
        int w = view->width, y = view->height - 9;
        rg_number(view, 0, y, "H", g->health, g->hurt ? 2 : RG_WHITE);
        rg_number(view, w * 1 / 4, y, g->weapon == 0 ? "R" : g->weapon == 1 ? "G" : "M", g->ammo[g->weapon], RG_WHITE);
        rg_number(view, w / 2, y, "T", g->targets, 7);
        rg_number(view, w * 3 / 4, y, "", (g->limit - g->ticks) / RIDGE_TICK_RATE, RG_WHITE);
    }
    if (g->message_time && g->message) {
        int length = 0;
        while (g->message[length]) ++length;
        if (length * 8 <= view->width) rg_text(view, (view->width - length * 8) / 2, 2, g->message, 7);
        else {                                                      /* two lines on a narrow view */
            char half[41];
            int cut = view->width / 8, n;
            if (cut > 40) cut = 40;
            while (cut > 0 && g->message[cut] != ' ') --cut;
            for (n = 0; n < cut; ++n) half[n] = g->message[n];
            half[n] = 0;
            rg_text(view, (view->width - n * 8) / 2, 2, half, 7);
            rg_text(view, (view->width - (length - cut - 1) * 8) / 2, 11, g->message + cut + 1, 7);
        }
    }
}

/* ---------------------------------------------------------------- the palette (0-255 RGB, 8 bits each) */
static void rg_colour(unsigned char* out, const unsigned char* base, int level, int light)
{
    int i;
    for (i = 0; i < 3; ++i) {
        long v = (long)base[i] * level * light / (256L * 100);
        out[i] = (unsigned char)(v > 255 ? 255 : v);
    }
}

/* rgb = 256 * 3 bytes. phase turns the water ramp (palette cycling). */
static void rg_palette(unsigned char* rgb, int mission, int phase)
{
    int m, s, light = ridge_missions[mission].light;
    for (s = 0; s < 16 * 3; ++s) rgb[s] = ridge_sprite_palette[s];
    for (m = 0; m < 6; ++m)
        for (s = 0; s < 32; ++s) {
            int shade = s;
            if (m == 0 && s >= 8) shade = 12 + (((s + phase) & 15) < 8 ? (s + phase) & 7 : 7 - ((s + phase) & 7));
            rg_colour(rgb + (16 + m * 32 + s) * 3, ridge_materials + m * 3, 72 + shade * 9, light);
        }
    for (s = 0; s < 32; ++s) {
        int i;
        for (i = 0; i < 3; ++i)
            rgb[(RT_SKY + s) * 3 + i] = (unsigned char)((ridge_materials[18 + i] * (31 - s) + ridge_materials[21 + i] * s) / 31 * light / 100);
    }
}

#endif
