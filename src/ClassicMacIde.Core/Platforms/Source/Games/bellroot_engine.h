#ifndef CMS_BELLROOT_ENGINE_H
#define CMS_BELLROOT_ENGINE_H
#define EXP_BIG_COL 4
#include "expedition_grid.h"
#include "expedition_rng.h"
#include "expedition_data.h"
#include "expedition_story.h"

#define GAME_TITLE "Bellroot Caravan"
#define PARTY_SIZE 3
/* The roads are the maps in walking order; the last is the cistern. Small machines leave out the fen between. */
#define MAP_COUNT ((int)(sizeof(expedition_maps) / sizeof(expedition_maps[0])))
static int hp[PARTY_SIZE], xp, level, tonics, coins;
static int map_id, x, y, last_x, last_y, quest, kills;
static int foe, foe_hp, active, skill;
static unsigned char cleared[4][96];
static unsigned short seed = 41;
static const char *notice;

static void heal_party(void)
{
    int i;
    for (i = 0; i < PARTY_SIZE; ++i)
        hp[i] = party[i].hp + levels[level].health;
}

static void game_init(void)
{
    heal_party();
    x = y = 1;
    foe = -1;
    coins = shop[0].purse;
    notice = "Find the bell keeper (E).";
}

static void enemy_attack(void)
{
    int victim, damage, i;
    victim = (int)(random16(&seed) % PARTY_SIZE);
    for (i = 0; i < PARTY_SIZE && hp[victim] == 0; ++i) victim = (victim + 1) % PARTY_SIZE;
    damage = greater(1, enemies[foe].attack - party[victim].defence - levels[level].power);
    hp[victim] = greater(0, hp[victim] - damage);
    if (hp[0] + hp[1] + hp[2] == 0) ending = GAME_LOSE;
    retro_sfx(SFX_HIT);
}

static void finish_battle(void)
{
    if (foe == ENEMIES_warden) {
        ending = GAME_WIN;
        return;
    }
    cleared[map_id][y * expedition_maps[map_id].width + x] = 1;
    xp += enemies[foe].xp;
    coins += enemies[foe].coins;
    if (coins > 999) coins = 999;
    ++kills;
    foe = -1;
    notice = "The road clears. Spoils gained.";
    if (level + 1 < LEVELS_COUNT && xp >= levels[level + 1].xp) {
        ++level;
        heal_party();
        notice = "Level up! The party recovers.";
        retro_sfx(SFX_PICKUP);
    }
    if (quest == 1 && kills >= 2) {
        quest = 2;
        notice = bell_story_hot_use[2];
    }
}

static void fight(unsigned int input)
{
    int damage;
    if (HAS(flee) && foe != ENEMIES_warden) {
        x = last_x;
        y = last_y;
        foe = -1;
        notice = "The caravan retreats.";
        retro_sfx(SFX_UI);
        return;
    }
    if (HAS(flee)) {
        enemy_attack();
        if (ending < 0) while (!hp[active]) active = (active + 1) % PARTY_SIZE;
        return;
    }
    if (HAS(item) && tonics) {
        --tonics;
        heal_party();
        enemy_attack();
        if (ending < 0) while (!hp[active]) active = (active + 1) % PARTY_SIZE;
        return;
    }
    if (HAS(select)) {
        active = (active + 1) % PARTY_SIZE;
        retro_sfx(SFX_UI);
        return;
    }
    if ((!HAS(act) && !HAS(skill)) || !hp[active]) return;
    if (enemies[foe].speed > party[active].speed) enemy_attack();
    if (ending >= 0) return;
    if (hp[active]) {
        damage = party[active].attack + levels[level].power;
        if (HAS(skill) && skill > 0) {
            --skill;
            damage += party[active].skill;
        }
        foe_hp -= greater(1, damage - enemies[foe].defence);
        retro_sfx(SFX_HIT);
    }
    if (foe_hp <= 0) finish_battle();
    else if (enemies[foe].speed <= party[active].speed) enemy_attack();
    if (foe >= 0 && ending < 0)
        while (!hp[active]) active = (active + 1) % PARTY_SIZE;
}

static void interact(int id)
{
    if (id == 3) {
        if (quest == 0) quest = 1;
        notice = bell_story_hot_use[quest - 1];
        retro_sfx(SFX_UI);
    } else if (id == 4) {
        if (coins >= shop[0].price && tonics < 9) {
            coins -= shop[0].price;
            ++tonics;
            notice = "Tonic packed. I uses one.";
            retro_sfx(SFX_PICKUP);
        } else notice = "Shop: purse low or pack full.";
    } else if (id == 5 && map_id < MAP_COUNT - 1) {
        if (quest < (map_id ? 2 : 1)) {
            notice = "Finish the keeper's errand.";
            return;
        }
        ++map_id;
        x = y = 1;
        notice = map_id == MAP_COUNT - 1 ? "Cistern: find the Root Warden." :
            map_id == 1 ? "Moor: clear two briar knots." : "Fen: the old road winds on.";
        retro_sfx(SFX_UI);
    }
}

static int game_step(unsigned int input)
{
    int d, nx, ny, id;
    if (!input) return 0;
    if (foe >= 0) {
        fight(input);
        return 1;
    }
    if (HAS(item) && tonics) {
        --tonics;
        heal_party();
        notice = "Party restored.";
        retro_sfx(SFX_PICKUP);
    }
    if (HAS(flee) && map_id && x == 1 && y == 1) {
        --map_id;
        x = y = 1;
        notice = "Back along the bell road.";
    }
    if (HAS(act)) interact(terrain(map_id, x, y));
    d = direction(input);
    if (d < 0) return 1;
    nx = x + grid_dx[d];
    ny = y + grid_dy[d];
    id = terrain(map_id, nx, ny);
    if (id == 1) return 0;
    last_x = x;
    last_y = y;
    x = nx;
    y = ny;
    if ((id == 6 || id == 7) && !cleared[map_id][y * expedition_maps[map_id].width + x]) {
        foe = id == 7 ? ENEMIES_warden : (x + y + map_id) % 3;
        foe_hp = enemies[foe].hp;
        skill = 2;
        active = 0;
        while (!hp[active]) ++active;
        retro_sfx(SFX_ALARM);
    }
    return 1;
}

#if RETRO_GRAPHICS
static void draw_enemy(void)
{
    const unsigned char *pixels = art_pixels[9 + foe];
    int px, py, color;
    retro_gfx_frame(163, 16, 74, 56, 11);
    for (py = 0; py < 8; ++py)
        for (px = 0; px < 8; ++px) {
            color = pixels[py * 8 + px];
            if (color) retro_gfx_fill((short)(180 + px * 5), (short)(24 + py * 5), 5, 5, (unsigned char)color);
        }
}
#endif

static void game_draw(void)
{
    int i, row;
    BEGIN_VIEW(foe < 0);
    TEXT(1, 0, 7, GAME_TITLE);
    if (foe < 0) {
        draw_grid(map_id, ".#^?+$!B");
        for (row = 0; row < expedition_maps[map_id].height; ++row)
            for (i = 0; i < expedition_maps[map_id].width; ++i)
                if (cleared[map_id][row * expedition_maps[map_id].width + i]) grid_cell(i, row, 0, '.');
        grid_cell(x, y, 8, '@');
        TEXT(1, EXP_ROW(10, 19), 3, notice);
        TEXT(1, EXP_ROW(11, 20), 1, "WASD move  E use  F back");
    } else {
        TEXT(1, 2, 2, enemies[foe].name);
        TEXT(1, 3, 1, "Foe HP");
        number(9, 3, greater(0, foe_hp));
#if RETRO_GRAPHICS
        draw_enemy();
#else
        cell(12, 3, 9 + foe, '!');
#endif
        for (i = 0; i < PARTY_SIZE; ++i) {
            row = 5 + i;
            TEXT(2, row, 1, party[i].name);
            number(12, row, hp[i]);
            if (i == active) TEXT(1, row, 7, ">");
        }
        TEXT(1, 9, 1, "E hit K skill I tonic F flee");
        TEXT(1, 10, 1, "N next hero    Charges");
        number(29, 10, skill);
    }
    TEXT(1, EXP_ROW(13, 22), 1, "Lv    XP      Gold    Tonic");
    number(4, EXP_ROW(13, 22), level + 1);
    number(10, EXP_ROW(13, 22), xp);
    number(20, EXP_ROW(13, 22), coins);
    number(29, EXP_ROW(13, 22), tonics);
    if (ending == GAME_WIN) TEXT(1, EXP_ROW(15, 23), 7, "The bell rings over the moor.");
    if (ending == GAME_LOSE) TEXT(1, EXP_ROW(15, 23), 2, "The caravan has fallen.");
    if (ending == GAME_QUIT) TEXT(1, EXP_ROW(15, 23), 1, "The caravan turns back.");
    END_VIEW();
}

#ifdef RETRO_TEST_HOOKS
static void test_dump(void)
{
    printf("quest=%d\nlevel=%d\nxp=%d\nhp=%d\nkills=%d\n",
        quest, level + 1, xp, hp[0] + hp[1] + hp[2], kills);
}
#endif
#endif
