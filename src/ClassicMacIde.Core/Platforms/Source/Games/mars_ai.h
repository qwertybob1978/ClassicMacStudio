
#ifndef CMS_MARS_AI_H
#define CMS_MARS_AI_H

/* The Syndicate pays the same costs and build times as the player. It keeps its base and harvesters up, gathers an army,
 * sends it out in waves, answers attacks on its own units, pulls damaged units back and moves on to the next target. */

static unsigned char mars_ai_site(unsigned char type)
{
    unsigned char dx, dy, i;
    int x, y;
    const MarsActor *a;
    for (i = 0; i < MARS_CAP; ++i) {
        a = &mars_actors[i];
        if (!a->hp || a->team != 1 || !mars_stats[a->type].structure) continue;
        for (dy = 0; dy < 6; ++dy)
            for (dx = 0; dx < 6; ++dx) {
                x = (int)mars_x(a) + dx - 2; y = (int)mars_y(a) + dy - 2;
                if (x >= 0 && y >= 0 && x < mars_size && y < mars_size &&
                    mars_produce(1, type, (unsigned char)x, (unsigned char)y)) return 1;
            }
    }
    return 0;
}

static unsigned char mars_ai_soldier(const MarsActor *a)
{
    return a->hp && a->team == 1 && mars_stats[a->type].damage && mars_stats[a->type].speed;
}

static unsigned char mars_ai_hurt(const MarsActor *a)
{
    return (unsigned char)(100UL * a->hp < (unsigned long)mars_enemy->retreat * mars_stats[a->type].hp);
}

static void mars_ai_attack(MarsActor *a, unsigned int cell)
{
    a->order = MARS_ATTACK;
    a->goal = cell;
    mars_go(a, cell);
}

/* Soldiers waiting at home for orders. */
static unsigned char mars_ai_ready(const MarsActor *a)
{
    return mars_ai_soldier(a) && a->order == MARS_IDLE && !mars_ai_hurt(a);
}

static void mars_ai_build(void)
{
    MarsSide *side = &mars_sides[1];
    unsigned char type, i, army;
    if (side->queue.type != MARS_NONE) return;
    if (side->power < 0 && mars_ai_site(MARS_SOLAR)) return;
    for (i = 0; i < 7; ++i) {
        type = mars_enemy->order[i];
        if (type == MARS_NONE) break;
        /* Also rebuilds what was lost. It saves up for the next building instead of spending on soldiers. */
        if (!side->owned[type] && mars_available(1, type)) {
            if (side->credits < mars_stats[type].cost) break;
            if (mars_ai_site(type)) return;
        }
    }
#if MARS_COMPACT
    type = MARS_FOSSOR;
#else
    type = mars_available(1, MARS_DRILL_RIG) ? MARS_DRILL_RIG : MARS_FOSSOR;
#endif
#if MARS_COMPACT
    army = side->owned[MARS_FOSSOR];
#else
    army = (unsigned char)(side->owned[MARS_FOSSOR] + (mars_available(1, MARS_DRILL_RIG) ? side->owned[MARS_DRILL_RIG] : 0));
#endif
    if (army < mars_enemy->harvesters && mars_produce(1, type, 0, 0)) return;
    army = 0;
    for (i = 0; i < MARS_CAP; ++i) if (mars_ai_soldier(&mars_actors[i])) ++army;
    if (army >= MARS_CAP / 3) return;
    type = mars_enemy->wave[(mars_rng >> 8) & 3];
    if (type == MARS_NONE || !mars_available(1, type)) type = mars_enemy->wave[0];
    mars_produce(1, type, 0, 0);
}

static void mars_ai_tick(void)
{
    MarsActor *a;
    unsigned char i, limit, ready, target;

    if (mars_ticks >= mars_due) {
        limit = mars_enemy->size + mars_wave * mars_enemy->growth;
        if (limit > MARS_CAP / 3) limit = MARS_CAP / 3;
        ready = 0;
        for (i = 0; i < MARS_CAP; ++i) if (mars_ai_ready(&mars_actors[i])) ++ready;
        /* The first wave leaves on time; later ones gather most of their number first, but not for ever. */
        if (!mars_wave || ready * 3 >= limit * 2 || mars_ticks >= mars_due + mars_enemy->interval / 2) {
            ++mars_wave;
            mars_due = mars_ticks + mars_enemy->interval;
            mars_call = limit;
        }
    }

    /* Call the wave, one unit a tick. The landing beacon is public, so it knows where the player landed. */
    i = (unsigned char)(mars_ticks % MARS_CAP);
    a = &mars_actors[i];
    if (mars_call) {
        for (i = 0; i < MARS_CAP && mars_call; ++i)
            if (mars_ai_ready(&mars_actors[i])) { mars_ai_attack(&mars_actors[i], mars_enemy_goal); --mars_call; }
        mars_call = 0;
    } else if (mars_ai_soldier(a)) {
        if (mars_ai_hurt(a)) {
            if (a->order != MARS_MOVE && mars_gap(mars_actor_cell(a), mars_heads[1]) > 3) {
                a->order = MARS_MOVE; a->goal = MARS_NO_CELL; a->target = MARS_NONE;
                mars_go(a, mars_actor_cell(&mars_actors[mars_heads[1]]));
            }
        } else if (a->order == MARS_ATTACK && a->dest == MARS_NO_CELL && a->target == MARS_NONE) {
            /* The objective is cleared: look for the next thing to destroy. */
            target = mars_closest(a, MARS_NONE, 0);
            if (target != MARS_NONE) mars_ai_attack(a, mars_actor_cell(&mars_actors[target]));
        }
    }

    /* Someone is shooting at Syndicate property: everyone waiting at home goes there. */
    if (mars_threat != MARS_NO_CELL && mars_ticks % 16 == 0) {
        for (i = 0; i < MARS_CAP; ++i)
            if (mars_ai_ready(&mars_actors[i]) && mars_distance(mars_actor_cell(&mars_actors[i]), mars_threat) < 20)
                mars_ai_attack(&mars_actors[i], mars_threat);
        mars_threat = MARS_NO_CELL;
    }

    if (mars_ticks % 10 == 0) mars_ai_build();
}
#endif
