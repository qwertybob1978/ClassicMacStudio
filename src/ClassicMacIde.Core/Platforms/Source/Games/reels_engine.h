#ifndef CMS_REELS_ENGINE_H
#define CMS_REELS_ENGINE_H

/* Lucky Reels: an original three-reel slot machine with one pay line. The symbols, the sixteen stops of each reel,
 * the pay table and the stakes come from the Data editor (reels.cmdata); every spin draws three stops from a seeded
 * linear congruential generator (table_rng.h), so a seed always gives the same spins. You can hold reels for the next
 * spin (not twice in a row). Reach the jackpot target to win, run out of credits to lose. */
#include <string.h>
#include "table_rng.h"
#include "reels_data.h"

#define REELS_STOPS STRIPS_COUNT
#define REELS_REELS 3

#if STRIPS_COUNT < 4 || SYMBOLS_COUNT < 2 || SYMBOLS_COUNT > 8
#error Lucky Reels needs 4 or more reel stops and 2 to 8 symbols in reels.cmdata
#endif

enum { REELS_PLAY, REELS_OVER };
enum { REELS_END_NONE, REELS_END_WIN, REELS_END_LOSE };

static long credits;
static long bet;
static unsigned char stop_at[REELS_REELS];   /* the stop on the pay line of every reel */
static unsigned char held[REELS_REELS], hold_spent, hold_used;
static unsigned char phase = REELS_PLAY, session_end, quit_flag;
static long last_win;
static unsigned spins, wins_count;
static unsigned char win_symbol = 255, win_kind; /* 0 none, 1 one, 2 two, 3 three of a kind */

static unsigned char reel_symbol(unsigned char reel, unsigned char stop)
{
    stop = (unsigned char)(stop % REELS_STOPS);
    return reel == 0 ? strips[stop].reel1 : reel == 1 ? strips[stop].reel2 : strips[stop].reel3;
}

/* The symbol shown on a row of a reel: -1 above the pay line, 0 on it, 1 below. */
static unsigned char reel_show(unsigned char reel, int row)
{
    return reel_symbol(reel, (unsigned char)((stop_at[reel] + REELS_STOPS + row) % REELS_STOPS));
}

static const pays_row *pay_row(unsigned char symbol)
{
    unsigned char i;
    for (i = 0; i < PAYS_COUNT; ++i)
        if (pays[i].symbol == symbol) return &pays[i];
    return &pays[0];
}

/* Credits won per credit bet for the three symbols on the pay line. kind receives 3, 2 or 1 for what paid, else 0. */
static unsigned reels_multiplier(const unsigned char *line, unsigned char *kind)
{
    const pays_row *row = pay_row(line[0]);
    *kind = 0;
    if (line[0] == line[1] && line[1] == line[2]) { *kind = 3; return row->three; }
    if (line[0] == line[1] && row->two) { *kind = 2; return row->two; }
    if (row->one) { *kind = 1; return row->one; }
    return 0;
}

static void reels_clamp_bet(void)
{
    if (bet > credits) bet = credits;
    if (bet > tuning[0].bet_max) bet = tuning[0].bet_max;
    if (bet < tuning[0].bet_min) bet = tuning[0].bet_min;
}

static void reels_new_session(unsigned long seed)
{
    unsigned char i;
    table_srand(seed + tuning[0].seed);
    credits = tuning[0].start_credits;
    bet = tuning[0].bet_min;
    phase = REELS_PLAY;
    session_end = REELS_END_NONE;
    spins = wins_count = 0;
    last_win = 0;
    win_kind = 0;
    hold_spent = hold_used = 0;
    for (i = 0; i < REELS_REELS; ++i) { held[i] = 0; stop_at[i] = (unsigned char)(i * 3); }
}

static void reels_change_bet(int delta)
{
    bet += delta;
    reels_clamp_bet();
}

static unsigned char reels_toggle_hold(unsigned char reel)
{
    if (phase != REELS_PLAY || reel >= REELS_REELS || hold_spent || !tuning[0].hold_enabled || spins == 0) return 0;
    held[reel] = (unsigned char)!held[reel];
    return 1;
}

/* One spin: pays the bet, draws the stops of the reels that are not held and pays the line. Returns 0 when it cannot spin. */
static unsigned char reels_spin(void)
{
    unsigned char i, line[REELS_REELS], any_held = 0;
    unsigned multiplier;
    if (phase != REELS_PLAY || credits < bet || bet < tuning[0].bet_min) return 0;
    credits -= bet;
    for (i = 0; i < REELS_REELS; ++i) {
        if (held[i] && !hold_spent) any_held = 1;
        else stop_at[i] = (unsigned char)table_rand(REELS_STOPS);
        held[i] = 0;
    }
    hold_spent = any_held;
    hold_used = any_held;
    for (i = 0; i < REELS_REELS; ++i) line[i] = reel_show(i, 0);
    multiplier = reels_multiplier(line, &win_kind);
    last_win = (long)multiplier * bet;
    win_symbol = win_kind ? line[0] : 255;
    credits += last_win;
    ++spins;
    if (last_win > 0) ++wins_count;
    if (credits >= (long)tuning[0].target) { phase = REELS_OVER; session_end = REELS_END_WIN; }
    else if (credits < tuning[0].bet_min) { phase = REELS_OVER; session_end = REELS_END_LOSE; }
    else reels_clamp_bet();
    return 1;
}

#ifdef RETRO_TEST_HOOKS
/* Test hooks of the Tests pane (never compiled into a real build): the table of endings, the ending reached (-1 while
 * the game goes on) and the observable state as key=value lines. */
#include <stdio.h>
static const char *const test_endings[] = {"win", "lose", "quit"};
static int test_ending(void)
{
    if (session_end == REELS_END_WIN) return 0;
    if (session_end == REELS_END_LOSE) return 1;
    return quit_flag ? 2 : -1;
}
static void test_dump(void)
{
    printf("credits=%ld\nbet=%ld\nspins=%u\nwins=%u\nlast_win=%ld\nphase=%u\nline=%u%u%u\n", credits, bet, spins, wins_count, last_win,
           (unsigned)phase, (unsigned)reel_show(0, 0), (unsigned)reel_show(1, 0), (unsigned)reel_show(2, 0));
}
#endif
#endif
