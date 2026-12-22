#ifndef CMS_FLIP_ENGINE_H
#define CMS_FLIP_ENGINE_H

/* Flip Fields: an original disc-flipping game on an 8 x 8 board (the public-domain rules of Reversi).
 * Integer arithmetic only. The computer plays at three levels: 1 takes the move that flips the most discs, 2 and 3
 * search two and three plies (the depths are rules of flip.cmrules) with alpha-beta cuts and a positional score
 * (corners are worth much, the squares next to a free corner are bad, edges are good). */
#include <string.h>
#include "flip_rules.h"

#define FLIP_N 8
#define FLIP_CELLS 64
#define FLIP_EMPTY 0
#define FLIP_DARK 1
#define FLIP_LIGHT 2
#define FLIP_NONE 255
#define FLIP_INF 30000

#if FLIP_WIDTH != 8 || FLIP_HEIGHT != 8
#error Flip Fields needs an 8 x 8 board in flip.cmrules
#endif
#if FLIP_LEVELS < 1
#error Flip Fields needs at least one start position in flip.cmrules
#endif

enum { FLIP_END_NONE = 0, FLIP_END_DARK, FLIP_END_LIGHT, FLIP_END_DRAW };

static unsigned char board[FLIP_CELLS];
static unsigned char turn;        /* whose move it is: FLIP_DARK or FLIP_LIGHT */
static unsigned char players;     /* 1 = you (dark) against the computer, 2 = two players */
static unsigned char ai_level;    /* 1..3 */
static unsigned char start_index; /* start position of the rules pack */
static unsigned char cursor = 27;
static unsigned char finished, quit_flag, hints = FLIP_RULE_HINTS;
static unsigned char last_move = FLIP_NONE, passed_side;
static unsigned moves_played;

static const signed char flip_dx[8] = {-1, 0, 1, -1, 1, -1, 0, 1};
static const signed char flip_dy[8] = {-1, -1, -1, 0, 0, 1, 1, 1};

static unsigned char flip_other(unsigned char side)
{
    return side == FLIP_DARK ? FLIP_LIGHT : FLIP_DARK;
}

/* Walks from a square in one direction; returns how many opponent discs it would turn (0 when the line is not closed by a disc of the mover). */
static unsigned char flip_line(const unsigned char *b, unsigned char cell, unsigned char dir, unsigned char me)
{
    int x = cell % FLIP_N + flip_dx[dir], y = cell / FLIP_N + flip_dy[dir];
    unsigned char run = 0, other = flip_other(me);
    while (x >= 0 && x < FLIP_N && y >= 0 && y < FLIP_N) {
        if (b[y * FLIP_N + x] == other) ++run;
        else return b[y * FLIP_N + x] == me ? run : 0;
        x += flip_dx[dir];
        y += flip_dy[dir];
    }
    return 0;
}

/* Discs a move on this square would flip; 0 means the move is not legal. */
static unsigned char flip_gain(const unsigned char *b, unsigned char cell, unsigned char me)
{
    unsigned char dir, total = 0;
    if (b[cell] != FLIP_EMPTY) return 0;
    for (dir = 0; dir < 8; ++dir) total = (unsigned char)(total + flip_line(b, cell, dir, me));
    return total;
}

static unsigned char flip_place(unsigned char *b, unsigned char cell, unsigned char me)
{
    unsigned char dir, run, step, total = 0;
    int x, y;
    for (dir = 0; dir < 8; ++dir) {
        run = flip_line(b, cell, dir, me);
        x = cell % FLIP_N;
        y = cell / FLIP_N;
        for (step = 0; step < run; ++step) {
            x += flip_dx[dir];
            y += flip_dy[dir];
            b[y * FLIP_N + x] = me;
        }
        total = (unsigned char)(total + run);
    }
    b[cell] = me;
    return total;
}

static unsigned char flip_has_move(const unsigned char *b, unsigned char me)
{
    unsigned char cell;
    for (cell = 0; cell < FLIP_CELLS; ++cell)
        if (flip_gain(b, cell, me)) return 1;
    return 0;
}

static unsigned char flip_discs(const unsigned char *b, unsigned char side)
{
    unsigned char cell, total = 0;
    for (cell = 0; cell < FLIP_CELLS; ++cell) total = (unsigned char)(total + (b[cell] == side));
    return total;
}

/* Positional value of a square from the rules: corner, the diagonal neighbour of a corner (x square), the edge squares next to a corner, other edges, inside. */
static int flip_weight(unsigned char cell)
{
    unsigned char x = cell % FLIP_N, y = cell / FLIP_N;
    unsigned char ex = (unsigned char)(x == 0 || x == 7), ey = (unsigned char)(y == 0 || y == 7);
    unsigned char nx = (unsigned char)(x == 1 || x == 6), ny = (unsigned char)(y == 1 || y == 6);
    if (ex && ey) return FLIP_RULE_CORNER;
    if (nx && ny) return FLIP_RULE_X_SQUARE;
    if ((ex && ny) || (ey && nx)) return FLIP_RULE_C_SQUARE;
    if (ex || ey) return FLIP_RULE_EDGE;
    return 1;
}

static int flip_eval(const unsigned char *b, unsigned char me)
{
    unsigned char cell;
    int score = 0;
    for (cell = 0; cell < FLIP_CELLS; ++cell) {
        if (b[cell] == me) score += flip_weight(cell);
        else if (b[cell] != FLIP_EMPTY) score -= flip_weight(cell);
    }
    return score;
}

static unsigned char flip_ply[4][FLIP_CELLS];

/* Negamax with alpha-beta cuts; the score is from the point of view of the side to move. */
static int flip_search(unsigned char depth, unsigned char me, int alpha, int beta, unsigned char ply)
{
    unsigned char cell, any = 0;
    int score, best = -FLIP_INF;
    for (cell = 0; cell < FLIP_CELLS; ++cell) {
        if (!flip_gain(flip_ply[ply], cell, me)) continue;
        any = 1;
        memcpy(flip_ply[ply + 1], flip_ply[ply], FLIP_CELLS);
        flip_place(flip_ply[ply + 1], cell, me);
        score = depth <= 1 ? flip_eval(flip_ply[ply + 1], me) : -flip_search((unsigned char)(depth - 1), flip_other(me), -beta, -alpha, (unsigned char)(ply + 1));
        if (score > best) best = score;
        if (best > alpha) alpha = best;
        if (alpha >= beta) break;
    }
    if (!any) {
        if (!flip_has_move(flip_ply[ply], flip_other(me)))
            return (flip_discs(flip_ply[ply], me) - flip_discs(flip_ply[ply], flip_other(me))) * 100;
        return depth <= 1 ? flip_eval(flip_ply[ply], me) : -flip_search((unsigned char)(depth - 1), flip_other(me), -beta, -alpha, (unsigned char)(ply + 1));
    }
    return best;
}

static unsigned char flip_depth(unsigned char level)
{
    unsigned char depth = level >= 3 ? FLIP_RULE_HARD_DEPTH : FLIP_RULE_NORMAL_DEPTH;
#if defined(__CC65__) || defined(__Z80) || defined(__SDCC) || defined(__Z88DK)
    if (depth > 2) depth = 2; /* an 8-bit machine takes too long for three plies */
#endif
    return depth > 3 ? 3 : depth;
}

/* The square the computer plays at the given level, or FLIP_NONE when it must pass. */
static unsigned char flip_choose(unsigned char me, unsigned char level)
{
    unsigned char cell, pick = FLIP_NONE, depth;
    int score, best = -FLIP_INF - 1;
    depth = flip_depth(level);
    for (cell = 0; cell < FLIP_CELLS; ++cell) {
        score = flip_gain(board, cell, me);
        if (!score) continue;
        if (level > 1) {
            memcpy(flip_ply[0], board, FLIP_CELLS);
            flip_place(flip_ply[0], cell, me);
            memcpy(flip_ply[1], flip_ply[0], FLIP_CELLS);
            score = depth <= 1 ? flip_eval(flip_ply[0], me) : -flip_search((unsigned char)(depth - 1), flip_other(me), -FLIP_INF, FLIP_INF, 1);
            if (!flip_has_move(flip_ply[0], flip_other(me)) && !flip_has_move(flip_ply[0], me))
                score = (flip_discs(flip_ply[0], me) - flip_discs(flip_ply[0], flip_other(me))) * 100;
        }
        if (score > best) {
            best = score;
            pick = cell;
        }
    }
    return pick;
}

/* Starts a game from a start position of the rules pack. */
static void flip_new_game(unsigned char start, unsigned char player_count, unsigned char level)
{
    unsigned char cell;
    unsigned char dark = flip_piece_glyphs[0];
    for (cell = 0; cell < FLIP_CELLS; ++cell) {
        unsigned char glyph = flip_cells[start * FLIP_CELLS + cell];
        board[cell] = glyph == dark ? FLIP_DARK : glyph == flip_piece_glyphs[1] ? FLIP_LIGHT : FLIP_EMPTY;
    }
    start_index = start;
    players = player_count;
    ai_level = level;
    turn = FLIP_DARK;
    finished = 0;
    cursor = 27;
    last_move = FLIP_NONE;
    passed_side = 0;
    moves_played = 0;
    if (!flip_has_move(board, FLIP_DARK) && !flip_has_move(board, FLIP_LIGHT)) finished = 1;
}

/* Plays the square for the side to move (it must be legal); handles the pass of an opponent without a move and the end of the game. */
static unsigned char flip_move(unsigned char cell)
{
    unsigned char me = turn, other = flip_other(turn);
    if (finished || !flip_gain(board, cell, me)) return 0;
    flip_place(board, cell, me);
    last_move = cell;
    ++moves_played;
    passed_side = 0;
    if (flip_has_move(board, other)) turn = other;
    else if (flip_has_move(board, me)) passed_side = other;
    else finished = 1;
    return 1;
}

static unsigned char flip_result(void)
{
    unsigned char dark = flip_discs(board, FLIP_DARK), light = flip_discs(board, FLIP_LIGHT);
    if (!finished) return FLIP_END_NONE;
    return dark > light ? FLIP_END_DARK : light > dark ? FLIP_END_LIGHT : FLIP_END_DRAW;
}

#ifdef RETRO_TEST_HOOKS
/* Test hooks of the Tests pane (never compiled into a real build): the table of endings, the ending reached (-1 while
 * the game goes on) and the observable state as key=value lines. */
#include <stdio.h>
static const char *const test_endings[] = {"win", "lose", "draw", "quit"};
static int test_ending(void)
{
    switch (flip_result()) {
    case FLIP_END_DARK: return 0;
    case FLIP_END_LIGHT: return 1;
    case FLIP_END_DRAW: return 2;
    default: return quit_flag ? 3 : -1;
    }
}
static void test_dump(void)
{
    printf("players=%u\nlevel=%u\nstart=%u\ndark=%u\nlight=%u\nmoves=%u\nfinished=%u\nturn=%u\n",
           (unsigned)players, (unsigned)ai_level, (unsigned)start_index, (unsigned)flip_discs(board, FLIP_DARK),
           (unsigned)flip_discs(board, FLIP_LIGHT), moves_played, (unsigned)finished, (unsigned)turn);
}
#endif
#endif
