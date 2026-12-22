#ifndef CMS_FOOTBALL_ENGINE_H
#define CMS_FOOTBALL_ENGINE_H

#include "touchline_data.h"

#define FIELD_W 15
#define FIELD_H 9
#define TEAM_SIZE 3
#define PLAYER 0
#define RIVAL 1

#if CLUBS_COUNT != 2 || ROSTER_COUNT != 6 || MATCHES_COUNT != 1
#error Touchline Cup needs two clubs, six players and one match configuration
#endif

typedef struct {
    unsigned char x, y;
} Position;

static Position position[2 * TEAM_SIZE];
static unsigned char holder, selected, score[2], aim;
static unsigned short elapsed;
static const char *report;

static unsigned char side_of(unsigned char player)
{
    return player / TEAM_SIZE;
}

static unsigned char keeper(unsigned char side)
{
    return side * TEAM_SIZE + 2;
}

static int distance(int x, int y, int other_x, int other_y)
{
    int dx = x - other_x, dy = y - other_y;
    return (dx < 0 ? -dx : dx) + (dy < 0 ? -dy : dy);
}

static int occupant(int x, int y)
{
    unsigned char i;
    for (i = 0; i < 2 * TEAM_SIZE; ++i)
        if (position[i].x == x && position[i].y == y) return i;
    return -1;
}

static int move_athlete(unsigned char player, int x, int y)
{
    if (x < 1 || x >= FIELD_W - 1 || y < 1 || y >= FIELD_H - 1 ||
        distance(x, y, position[player].x, position[player].y) != 1 || occupant(x, y) >= 0)
        return 0;
    position[player].x = (unsigned char)x;
    position[player].y = (unsigned char)y;
    return 1;
}

static void kickoff(unsigned char side)
{
    position[0].x = side == PLAYER ? 7 : 5; position[0].y = 4;
    position[1].x = 5; position[1].y = 6;
    position[2].x = 1; position[2].y = 4;
    position[3].x = side == RIVAL ? 7 : 10; position[3].y = 4;
    position[4].x = 10; position[4].y = 2;
    position[5].x = FIELD_W - 2; position[5].y = 4;
    holder = side * TEAM_SIZE;
    selected = 0;
    aim = 4;
}

static void reset_match(void)
{
    elapsed = 0;
    score[0] = score[1] = 0;
    kickoff(PLAYER);
    report = "KICKOFF. ATTACK THE RIGHT GOAL";
}

static int tackle(unsigned char challenger)
{
    unsigned char previous = holder;
    if (side_of(challenger) == side_of(holder) ||
        distance(position[challenger].x, position[challenger].y, position[holder].x, position[holder].y) != 1)
        return 0;
    if (roster[challenger].tackle + elapsed % 3 >= roster[previous].control + 1) {
        holder = challenger;
        report = side_of(challenger) == PLAYER ? "YOU WON THE BALL" : "RIVAL WON THE BALL";
    } else {
        report = "CARRIER SHIELDED THE BALL";
    }
    return 1;
}

static int pass_ball(void)
{
    unsigned char target, i;
    if (holder != selected) return 0;
    target = 1 - selected;
    /* A defender within reach of both ends can cut out a short pass. */
    for (i = TEAM_SIZE; i < 2 * TEAM_SIZE; ++i) {
        int near_start = distance(position[i].x, position[i].y, position[holder].x, position[holder].y);
        int near_end = distance(position[i].x, position[i].y, position[target].x, position[target].y);
        if (near_start <= 2 && near_end <= 2) {
            holder = i;
            report = "PASS INTERCEPTED";
            return 1;
        }
    }
    holder = selected = target;
    report = "PASS COMPLETED";
    return 1;
}

static int goal_distance(unsigned char shooter)
{
    return side_of(shooter) == PLAYER ? FIELD_W - 1 - position[shooter].x : position[shooter].x;
}

static int shoot(unsigned char shooter, unsigned char lane)
{
    unsigned char team = side_of(shooter);
    unsigned char defender = keeper(1 - team);
    int range = goal_distance(shooter);
    int power, save;
    if (holder != shooter || range > 6) return 0;
    power = roster[shooter].shot + 6 - range;
    save = roster[defender].keeping + (position[defender].y == lane ? 3 : 0);
    if (power > save) {
        ++score[team];
        kickoff(1 - team);
        report = team == PLAYER ? "GOAL FOR YOUR CLUB!" : "RIVAL SCORED";
        return 2;
    }
    holder = defender;
    report = team == PLAYER ? "RIVAL KEEPER SAVED" : "YOUR KEEPER SAVED";
    return 1;
}

static void approach(unsigned char player, int x, int y)
{
    int dx = x == position[player].x ? 0 : x > position[player].x ? 1 : -1;
    int dy = y == position[player].y ? 0 : y > position[player].y ? 1 : -1;
    if (!dx || !move_athlete(player, position[player].x + dx, position[player].y))
        if (dy) move_athlete(player, position[player].x, position[player].y + dy);
}

static void keeper_track(unsigned char side)
{
    unsigned char player = keeper(side);
    int y = position[holder].y;
    if (holder == player) return;
    if (y < 3) y = 3;
    if (y > 5) y = 5;
    approach(player, position[player].x, y);
}

static void cpu_turn(void)
{
    unsigned char defender = keeper(RIVAL);
    unsigned char press = TEAM_SIZE;
    unsigned char lane;
    if (holder == defender) {
        holder = TEAM_SIZE;
        report = "RIVAL KEEPER DISTRIBUTED";
        return;
    }
    if (side_of(holder) == RIVAL) {
        lane = position[keeper(PLAYER)].y == 3 ? 5 : 3;
        if (goal_distance(holder) <= roster[holder].shoot_range) {
            shoot(holder, lane);
        } else {
            approach(holder, 2, 4);
        }
        return;
    }
    if (distance(position[press + 1].x, position[press + 1].y, position[holder].x, position[holder].y) <
        distance(position[press].x, position[press].y, position[holder].x, position[holder].y))
        ++press;
    if (!tackle(press)) approach(press, position[holder].x, position[holder].y);
}

static void advance_match(int goal)
{
    ++elapsed;
    if (!goal && elapsed < matches[0].turns) {
        keeper_track(PLAYER);
        keeper_track(RIVAL);
        cpu_turn();
    }
}

#ifdef RETRO_TEST_HOOKS
/* Test hooks of the Tests pane (never compiled into a real build). Each engine exposes the same three things:
 * test_endings, the table of its endings (id strings); test_ending(), the index of the ending reached or -1 while
 * the game goes on; and test_dump(), its observable state as key=value lines that script assertions read. */
#include <stdio.h>
static const char *const test_endings[] = {"win", "draw", "lose"};
static int test_ending(void)
{
    if (elapsed < matches[0].turns) return -1;
    return score[0] > score[1] ? 0 : score[0] == score[1] ? 1 : 2;
}
static void test_dump(void)
{
    printf("home=%u\naway=%u\nelapsed=%u\n", (unsigned)score[0], (unsigned)score[1], (unsigned)elapsed);
}
#endif
#endif

