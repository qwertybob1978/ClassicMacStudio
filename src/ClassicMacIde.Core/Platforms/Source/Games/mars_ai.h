
#ifndef CMS_MARS_AI_H
#define CMS_MARS_AI_H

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

static void mars_ai_tick(void)
{
    MarsActor *actor;
    MarsSide *side = &mars_sides[1];
    unsigned char type, i, limit, sent;
    unsigned int cell;
    if (mars_ticks >= mars_due) {
        ++mars_wave;
        mars_due += mars_enemy->interval;
        limit = mars_enemy->size + (mars_wave - 1) * mars_enemy->growth;
        if (limit > MARS_CAP / 2) limit = MARS_CAP / 2;
        /* The landing beacon is public. Fog still hides the player's units and later construction. */
        if (mars_wave == 1) mars_enemy_goal = mars_actor_cell(&mars_actors[mars_heads[0]]);
        if (mars_flow_goal == MARS_NO_CELL) mars_flow_start(mars_enemy_goal);
        sent = 0;
        for (i = 0; i < MARS_CAP && sent < limit; ++i) {
            actor = &mars_actors[i];
            if (actor->hp && actor->team && mars_stats[actor->type].speed && mars_stats[actor->type].damage) {
                actor->order = MARS_ATTACK; actor->dest = mars_enemy_goal; ++sent;
            }
        }
        mars_call = limit;
    }
    i = (unsigned char)(mars_ticks % MARS_CAP);
    actor = &mars_actors[i];
    if (actor->hp && !actor->team && !mars_wave) {
        cell = mars_actor_cell(actor);
        if (mars_bit(mars_fog[1], cell)) mars_enemy_goal = cell;
    } else if (actor->hp && actor->team && mars_stats[actor->type].damage && mars_stats[actor->type].speed) {
        if (100UL * actor->hp < (unsigned long)mars_enemy->retreat * mars_stats[actor->type].hp) {
            actor->order = MARS_MOVE; actor->dest = mars_actor_cell(&mars_actors[mars_heads[1]]);
        } else if (actor->order == MARS_ATTACK) actor->dest = mars_enemy_goal;
    }

    if (side->queue.type != MARS_NONE || mars_ticks % 10 != 0) return;
    if (mars_plan < 8 && (type = mars_enemy->order[mars_plan]) != MARS_NONE) {
        if (side->owned[type] || mars_ai_site(type)) ++mars_plan;
        return;
    }
#if MARS_COMPACT
    type = MARS_FOSSOR;
#else
    type = mars_available(1, MARS_DRILL_RIG) ? MARS_DRILL_RIG : MARS_FOSSOR;
#endif
    if (side->owned[type] == 0 && mars_produce(1, type, 0, 0)) return;
    if (mars_call) {
        type = mars_enemy->wave[(mars_rng >> 8) & 3];
        if (type == MARS_NONE || !mars_available(1, type)) type = mars_enemy->wave[0];
        if (mars_produce(1, type, 0, 0)) --mars_call;
    }
}
#endif
