#ifndef CMS_DEPOT_ENGINE_H
#define CMS_DEPOT_ENGINE_H

#include <string.h>
#include "depot_data.h"

#define DEPOT_WIDTH 9
#define DEPOT_HEIGHT 7
#define DEPOT_CELLS (DEPOT_WIDTH * DEPOT_HEIGHT)
#define DEPOT_UNDO 64
#define DEPOT_NONE 255
#define DEPOT_WALL 1
#define DEPOT_GOAL 2
#define DEPOT_CRATE 4

#if LEVELS_COUNT < 1 || LEVELS_COUNT > 255
#error Depot Shift needs between one and 255 levels
#endif

typedef struct {
    unsigned char player_before, crate_after;
} DepotMove;

static unsigned char board[DEPOT_CELLS], player, level_index;
static DepotMove history[DEPOT_UNDO];
static unsigned char history_head, history_count;
static unsigned long moves, pushes;

static int load_level(unsigned char index)
{
    const levels_row *level = &levels[index];
    const char *rows[DEPOT_HEIGHT];
    unsigned char row, column, cell, crates = 0, goals = 0;
    char symbol;
    rows[0] = level->r0; rows[1] = level->r1; rows[2] = level->r2;
    rows[3] = level->r3; rows[4] = level->r4; rows[5] = level->r5; rows[6] = level->r6;
    memset(board, 0, sizeof board);
    player = DEPOT_NONE;
    for (row = 0; row < DEPOT_HEIGHT; ++row) {
        if (strlen(rows[row]) != DEPOT_WIDTH) return 0;
        for (column = 0; column < DEPOT_WIDTH; ++column) {
            cell = row * DEPOT_WIDTH + column;
            symbol = rows[row][column];
            if (symbol == '#') board[cell] = DEPOT_WALL;
            else if (symbol != ' ' && symbol != '.' && symbol != '$' &&
                     symbol != '*' && symbol != '@' && symbol != '+') return 0;
            if (symbol == '.' || symbol == '*' || symbol == '+') {
                board[cell] |= DEPOT_GOAL;
                ++goals;
            }
            if (symbol == '$' || symbol == '*') {
                board[cell] |= DEPOT_CRATE;
                ++crates;
            }
            if (symbol == '@' || symbol == '+') {
                if (player != DEPOT_NONE) return 0;
                player = cell;
            }
        }
    }
    level_index = index;
    moves = pushes = 0;
    history_head = history_count = 0;
    return player != DEPOT_NONE && crates != 0 && crates == goals;
}

static int solved(void)
{
    unsigned char cell;
    for (cell = 0; cell < DEPOT_CELLS; ++cell)
        if ((board[cell] & (DEPOT_CRATE | DEPOT_GOAL)) == DEPOT_CRATE) return 0;
    return 1;
}

static unsigned char neighbour(unsigned char from, int dx, int dy)
{
    int x = from % DEPOT_WIDTH + dx, y = from / DEPOT_WIDTH + dy;
    if (x < 0 || x >= DEPOT_WIDTH || y < 0 || y >= DEPOT_HEIGHT) return DEPOT_NONE;
    return (unsigned char)(y * DEPOT_WIDTH + x);
}

static int move_worker(int dx, int dy)
{
    unsigned char next, destination = DEPOT_NONE;
    if (solved()) return 0;
    next = neighbour(player, dx, dy);
    if (next == DEPOT_NONE || (board[next] & DEPOT_WALL)) return 0;
    if (board[next] & DEPOT_CRATE) {
        destination = neighbour(next, dx, dy);
        if (destination == DEPOT_NONE || (board[destination] & (DEPOT_WALL | DEPOT_CRATE))) return 0;
        board[next] &= (unsigned char)~DEPOT_CRATE;
        board[destination] |= DEPOT_CRATE;
        ++pushes;
    }
    history[history_head].player_before = player;
    history[history_head].crate_after = destination;
    history_head = (history_head + 1) % DEPOT_UNDO;
    if (history_count < DEPOT_UNDO) ++history_count;
    player = next;
    ++moves;
    return 1;
}

static int undo_move(void)
{
    unsigned char destination;
    if (!history_count) return 0;
    --history_count;
    history_head = (history_head + DEPOT_UNDO - 1) % DEPOT_UNDO;
    destination = history[history_head].crate_after;
    if (destination != DEPOT_NONE) {
        board[destination] &= (unsigned char)~DEPOT_CRATE;
        board[player] |= DEPOT_CRATE;
        --pushes;
    }
    player = history[history_head].player_before;
    --moves;
    return 1;
}

#ifdef RETRO_TEST_HOOKS
/* Test hooks of the Tests pane (never compiled into a real build). Each engine exposes the same three things:
 * test_endings, the table of its endings (id strings); test_ending(), the index of the ending reached or -1 while
 * the game goes on; and test_dump(), its observable state as key=value lines that script assertions read. */
#include <stdio.h>
static const char *const test_endings[] = {"win"};
static int test_ending(void)
{
    return solved() && level_index + 1 == LEVELS_COUNT ? 0 : -1;
}
static void test_dump(void)
{
    printf("level=%u\nmoves=%lu\npushes=%lu\nsolved=%d\n", (unsigned)level_index, moves, pushes, solved());
}
#endif
#endif

