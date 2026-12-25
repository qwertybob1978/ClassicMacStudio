#ifndef CMS_KILN_CIRCUIT_ENGINE_H
#define CMS_KILN_CIRCUIT_ENGINE_H
#include "expedition_rng.h"
#include "expedition_data.h"
#include "expedition_fight.h"

#define GAME_TITLE "Kiln Circuit"
typedef struct {
    int x, hp, rounds, state, frame, ticks, hit, stun, guard, special;
} Fighter;
static Fighter fighters[2];
static unsigned short seed = 261;
static int started, versus, difficulty, pause, clock_left;
static unsigned short tick;
static const char *result;

static void state(Fighter *f, int pose)
{
    f->state = pose;
    f->frame = 0;
    f->ticks = 0;
    f->hit = 0;
}

static const RIG_Frame *frame(const Fighter *f)
{
    return &rig_frames[rig_states[f->state].first_frame + f->frame];
}

static void round_start(void)
{
    int i;
    for (i = 0; i < 2; ++i) {
        fighters[i].x = i ? 44 : 16;
        fighters[i].hp = competitors[i].hp;
        fighters[i].stun = 0;
        fighters[i].guard = 0;
        fighters[i].special = 2;
        state(&fighters[i], RIG_STATE_IDLE);
    }
    clock_left = 900;
    pause = 0;
}

static void game_init(void)
{
    difficulty = cfg_controls_values[cfg_controls_setting_difficulty];
    versus = cfg_controls_values[cfg_controls_setting_opponent];
    round_start();
}

static unsigned int cpu(void)
{
    int dist, choice;
    unsigned short roll;
    if (tick % opponents[difficulty].cadence) return 0;
    roll = random16(&seed);
    dist = fighters[1].x - fighters[0].x;
    /* The champion and the master also answer a blow they can see coming. */
    if (difficulty >= 3 && dist <= 9 && fighters[0].state != RIG_STATE_IDLE && fighters[0].state != RIG_STATE_BLOCK &&
        !fighters[0].hit && roll % 100U < opponents[difficulty].guard) return ACTION(block);
    if (dist > 8) return ACTION(left);
    if (roll % 100U < opponents[difficulty].guard) return ACTION(block);
    choice = (int)(roll % 3U);
    if (choice == 0 && fighters[1].special) return ACTION(special);
    if (choice == 1 || dist > 7) return ACTION(kick);
    return ACTION(act);
}

static void command(int i, unsigned int input)
{
    Fighter *f = &fighters[i];
    int move = -1;
    if (f->stun) { --f->stun; return; }
    if (f->state != RIG_STATE_IDLE) return;
    if (HAS(left) && f->x > 3 && (i == 0 || f->x > fighters[0].x + 5)) --f->x;
    if (HAS(right) && f->x < 57 && (i == 1 || f->x + 5 < fighters[1].x)) ++f->x;
    if (HAS(block)) {
        f->guard = moves[MOVES_block].guard;
        state(f, RIG_STATE_BLOCK);
        return;
    }
    if (HAS(act)) move = MOVES_punch;
    if (HAS(kick)) move = MOVES_kick;
    if (HAS(special) && f->special) { --f->special; move = MOVES_special; }
    if (move >= 0) {
        f->guard = 0;
        state(f, moves[move].state);
    }
}

static int box_left(int i, const RIG_Frame *pose, const RIG_Box *box)
{
    int offset = pose->off_x + box->x;
    return fighters[i].x + (i ? 8 - offset - box->w : offset);
}

static int intersects(int i, const RIG_Frame *a, const RIG_Box *hit,
                      const RIG_Frame *b, const RIG_Box *hurt)
{
    int ax = box_left(i, a, hit);
    int bx = box_left(1 - i, b, hurt);
    int ay = a->off_y + hit->y;
    int by = b->off_y + hurt->y;
    return ax < bx + hurt->w && bx < ax + hit->w && ay < by + hurt->h && by < ay + hit->h;
}

static const RIG_Attack *contact(int i)
{
    const RIG_Frame *a = frame(&fighters[i]);
    const RIG_Frame *b = frame(&fighters[1 - i]);
    const RIG_Box *hit, *hurt;
    int j, k;
    if (fighters[i].hit || fighters[i].stun || a->attack == 255) return 0;
    for (j = 0; j < a->box_count; ++j) {
        hit = &rig_boxes[a->first_box + j];
        if (hit->kind != 1) continue;
        for (k = 0; k < b->box_count; ++k) {
            hurt = &rig_boxes[b->first_box + k];
            if (hurt->kind == 0 && intersects(i, a, hit, b, hurt)) return &rig_attacks[a->attack];
        }
    }
    return 0;
}

static void impact(int i, const RIG_Attack *attack)
{
    Fighter *target = &fighters[1 - i];
    const Fighter *source = &fighters[i];
    int bonus = 0, j;
    if (!attack) return;
    for (j = 0; j < MOVES_COUNT; ++j)
        if (moves[j].state == source->state) bonus = moves[j].power;
    fighters[i].hit = 1;
    target->hp = greater(0, target->hp - greater(1, attack->damage + bonus - target->guard));
    if (!target->guard) {
        target->stun = attack->hit_stun;
        state(target, RIG_STATE_IDLE);
    }
    retro_sfx(SFX_HIT);
}

static void advance(Fighter *f)
{
    if (++f->ticks < frame(f)->duration) return;
    f->ticks = 0;
    if (++f->frame >= rig_states[f->state].frame_count) {
        f->guard = 0;
        state(f, rig_states[f->state].loop ? f->state : RIG_STATE_IDLE);
    }
}

static int game_step(unsigned int input)
{
    const RIG_Attack *left, *right;
    int winner, x0, x1, hp0, hp1, sprite0, sprite1, second_left;
    unsigned int second = retro_input_actions(2);
    if (second & ACTION(quit)) { ending = GAME_QUIT; return 1; }
    if (!started) {
        input |= second & (ACTION(mode) | ACTION(harder));
        if (HAS(mode)) { versus = !versus; retro_sfx(SFX_UI); }
        if (HAS(harder)) { difficulty = (difficulty + 1) % OPPONENTS_COUNT; retro_sfx(SFX_UI); }
        if (HAS(act)) { started = 1; retro_sfx(SFX_UI); }
        return input != 0;
    }
    if (pause) {
        if (--pause == 0) {
            round_start();
            retro_sfx(SFX_PICKUP);
        }
        return pause == 0;
    }
    x0 = fighters[0].x;
    x1 = fighters[1].x;
    hp0 = fighters[0].hp;
    hp1 = fighters[1].hp;
    sprite0 = frame(&fighters[0])->sprite_frame;
    sprite1 = frame(&fighters[1])->sprite_frame;
    second_left = (clock_left + 59) / 60;
    ++tick;
    command(0, input);
    command(1, versus ? second : cpu());
    left = contact(0);
    right = contact(1);
    /* Both contacts are sampled before either fighter is put in stun. */
    if (left && right) {
        fighters[0].hp = greater(0, fighters[0].hp - right->damage);
        fighters[1].hp = greater(0, fighters[1].hp - left->damage);
        fighters[0].hit = fighters[1].hit = 1;
        retro_sfx(SFX_HIT);
    } else {
        impact(0, left);
        impact(1, right);
    }
    advance(&fighters[0]);
    advance(&fighters[1]);
    if (--clock_left == 120) retro_sfx(SFX_ALARM);
    if (!fighters[0].hp || !fighters[1].hp || !clock_left) {
        if (fighters[0].hp == fighters[1].hp) result = "Even heat. Replay the round.";
        else {
            winner = fighters[0].hp > fighters[1].hp ? 0 : 1;
            result = winner ? "Basalt takes the heat." : "Ochre takes the heat.";
            if (++fighters[winner].rounds == 2) ending = winner ? GAME_LOSE : GAME_WIN;
        }
        pause = 35;
        retro_sfx(SFX_UI);
    }
    return pause || x0 != fighters[0].x || x1 != fighters[1].x ||
        hp0 != fighters[0].hp || hp1 != fighters[1].hp ||
        sprite0 != frame(&fighters[0])->sprite_frame || sprite1 != frame(&fighters[1])->sprite_frame ||
        second_left != (clock_left + 59) / 60;
}

static void silhouette(int i)
{
    const RIG_Frame *pose = frame(&fighters[i]);
    const unsigned char *pixels = art_pixels[2 + pose->sprite_frame];
    int x, y, color, ax;
    ax = fighters[i].x * 4 + (i ? -pose->off_x : pose->off_x) * 4;
    for (y = 0; y < 8; ++y)
        for (x = 0; x < 8; ++x) {
            color = pixels[y * 8 + (i ? 7 - x : x)];
            if (!color) continue;
            if (i && color == 8) color = 14;
            retro_gfx_fill((short)(ax + x * 4), (short)(112 + (y + pose->off_y) * 4), 4, 4, (unsigned char)color);
        }
}

#if RETRO_GRAPHICS
#define KILN_ROW(compact, tall) (tall)
#else
#define KILN_ROW(compact, tall) (compact)
#endif

static void game_draw(void)
{
    int i;
    CLEAR();
    TEXT(1, 0, 7, GAME_TITLE);
    if (!started && ending < 0) {
        TEXT(1, 3, 3, versus ? "Two players" : "One player vs CPU");
        TEXT(1, 5, 1, opponents[difficulty].name);
        TEXT(1, 7, 1, "M mode   H difficulty");
        TEXT(1, 8, 1, "E start  Q quit");
        TEXT(1, 11, 1, "P1 AD E/F/G/R   P2 JL U/I/O/P");
        return;
    }
    TEXT(1, 2, 8, competitors[0].name);
    TEXT(24, 2, 14, competitors[1].name);
    number(12, 2, fighters[0].rounds);
    number(19, 2, fighters[1].rounds);
    number(14, 4, (clock_left + 59) / 60);
    retro_gfx_frame(8, 27, 98, 8, 8);
    retro_gfx_frame(150, 27, 98, 8, 14);
    retro_gfx_fill(9, 28, (short)(fighters[0].hp * 96 / competitors[0].hp), 6, 8);
    i = fighters[1].hp * 96 / competitors[1].hp;
    retro_gfx_fill((short)(247 - i), 28, (short)i, 6, 14);
    for (i = 0; i < 32; ++i) {
        tile(i, 18, 0);
        tile(i, 19, 1);
    }
    retro_gfx_frame(18, 50, 220, 92, 11);
    retro_gfx_frame(52, 62, 152, 80, 11);
    silhouette(0);
    silhouette(1);
    TEXT(1, 21, 1, "Punch  Kick  Block  Spark");
    /* The result sits above the arena and the ending below it, clear of the frames and the fighters. */
    if (pause) TEXT(1, KILN_ROW(9, 5), 7, result);
    if (ending == GAME_WIN) TEXT(1, KILN_ROW(10, 23), 7, "Ochre wins the circuit.");
    if (ending == GAME_LOSE) TEXT(1, KILN_ROW(10, 23), 2, "Basalt wins the circuit.");
    if (ending == GAME_QUIT) TEXT(1, KILN_ROW(10, 23), 1, "The kiln cools.");
}

#ifdef RETRO_TEST_HOOKS
static void test_dump(void) { printf("ochre=%d\nbasalt=%d\nversus=%d\n", fighters[0].rounds, fighters[1].rounds, versus); }
#endif
#endif
