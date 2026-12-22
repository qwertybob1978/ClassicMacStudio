#ifndef CMS_TWENTYONE_ENGINE_H
#define CMS_TWENTYONE_ENGINE_H

/* Twenty-One Table: an original card game on the public-domain rules of Twenty-One (Blackjack) with a chip
 * bankroll. The deck, the stakes and the pay of a natural come from the Cards rules pack twentyone.cmrules; the
 * shuffle is a seeded Fisher-Yates over a linear congruential generator (table_rng.h), so a seed always deals the
 * same cards. Hit, stand and double down; the dealer stands on 17. */
#include <string.h>
#include "table_rng.h"
#include "twentyone_rules.h"

#define BJ_DECK TWENTYONE_DECK
#define BJ_RANKS TWENTYONE_RANKS
#define BJ_MAX_HAND 12

#if TWENTYONE_RANKS != 13 || TWENTYONE_SUITS < 1 || TWENTYONE_DECK > 255
#error Twenty-One Table needs a deck of 13 ranks (ace, 2 to 10, jack, queen, king) in twentyone.cmrules
#endif

enum { BJ_BET, BJ_PLAY, BJ_ROUND_OVER, BJ_SESSION_OVER };
enum { BJ_NONE, BJ_WIN, BJ_LOSE, BJ_PUSH, BJ_NATURAL, BJ_BUST, BJ_DEALER_BUST };
enum { BJ_END_NONE, BJ_END_WIN, BJ_END_LOSE };

static unsigned char deck[BJ_DECK], deck_pos;
static unsigned char hand[2][BJ_MAX_HAND], hand_size[2]; /* 0 = you, 1 = the dealer (the second card is face down while you play) */
static long chips = TWENTYONE_RULE_START_CHIPS;
static long bet = TWENTYONE_RULE_MIN_BET;
static unsigned char phase = BJ_BET, round_result, doubled, quit_flag, session_end;
static unsigned rounds, rounds_won, shuffles;

static unsigned char bj_value(unsigned char card)
{
    unsigned char rank = (unsigned char)(card % BJ_RANKS);
    return rank == 0 ? 11 : rank >= 9 ? 10 : (unsigned char)(rank + 1);
}

/* Best total of a hand: aces count 11 while that does not bust. */
static unsigned char bj_total(unsigned char who)
{
    unsigned char i, total = 0, aces = 0;
    for (i = 0; i < hand_size[who]; ++i) {
        total = (unsigned char)(total + bj_value(hand[who][i]));
        if (bj_value(hand[who][i]) == 11) ++aces;
    }
    while (total > 21 && aces) {
        total = (unsigned char)(total - 10);
        --aces;
    }
    return total;
}

static unsigned char bj_soft(unsigned char who)
{
    unsigned char i, total = 0, aces = 0;
    for (i = 0; i < hand_size[who]; ++i) {
        total = (unsigned char)(total + bj_value(hand[who][i]));
        if (bj_value(hand[who][i]) == 11) ++aces;
    }
    while (total > 21 && aces) {
        total = (unsigned char)(total - 10);
        --aces;
    }
    return (unsigned char)(aces > 0);
}

static void bj_shuffle(void)
{
    unsigned char i, j, swap;
    for (i = 0; i < BJ_DECK; ++i) deck[i] = i;
    for (i = (unsigned char)(BJ_DECK - 1); i > 0; --i) {
        j = (unsigned char)table_rand((unsigned)i + 1);
        swap = deck[i];
        deck[i] = deck[j];
        deck[j] = swap;
    }
    deck_pos = 0;
    ++shuffles;
}

static void bj_give(unsigned char who)
{
    if (deck_pos >= BJ_DECK) bj_shuffle();
    if (hand_size[who] < BJ_MAX_HAND) hand[who][hand_size[who]++] = deck[deck_pos];
    ++deck_pos;
}

/* A new table: the seed decides every shuffle of the session. */
static void bj_new_session(unsigned long seed)
{
    table_srand(seed + TWENTYONE_RULE_SEED);
    chips = TWENTYONE_RULE_START_CHIPS;
    bet = TWENTYONE_RULE_MIN_BET;
    phase = BJ_BET;
    round_result = BJ_NONE;
    session_end = BJ_END_NONE;
    hand_size[0] = hand_size[1] = 0;
    rounds = rounds_won = shuffles = 0;
    bj_shuffle();
}

static void bj_clamp_bet(void)
{
    long top = chips < TWENTYONE_RULE_MAX_BET ? chips : TWENTYONE_RULE_MAX_BET;
    top -= top % TWENTYONE_RULE_BET_STEP;
    if (bet > top) bet = top;
    if (bet < TWENTYONE_RULE_MIN_BET) bet = TWENTYONE_RULE_MIN_BET;
}

static void bj_change_bet(int steps)
{
    if (phase != BJ_BET) return;
    bet += (long)steps * TWENTYONE_RULE_BET_STEP;
    bj_clamp_bet();
}

static void bj_settle(unsigned char result)
{
    long stake = doubled ? bet * 2 : bet;
    round_result = result;
    ++rounds;
    if (result == BJ_WIN || result == BJ_DEALER_BUST) { chips += stake; ++rounds_won; }
    else if (result == BJ_NATURAL) { chips += stake * TWENTYONE_RULE_NATURAL_NUM / TWENTYONE_RULE_NATURAL_DEN; ++rounds_won; }
    else if (result == BJ_LOSE || result == BJ_BUST) chips -= stake;
    phase = BJ_ROUND_OVER;
    if (chips >= TWENTYONE_RULE_TARGET_CHIPS) { phase = BJ_SESSION_OVER; session_end = BJ_END_WIN; }
    else if (chips < TWENTYONE_RULE_MIN_BET) { phase = BJ_SESSION_OVER; session_end = BJ_END_LOSE; }
}

/* Deals the round for the current bet; a natural (21 with two cards) ends it at once. */
static unsigned char bj_deal(void)
{
    if (phase != BJ_BET || bet > chips) return 0;
    if (BJ_DECK - deck_pos < TWENTYONE_RULE_RESHUFFLE_BELOW) bj_shuffle();
    hand_size[0] = hand_size[1] = 0;
    doubled = 0;
    round_result = BJ_NONE;
    bj_give(0);
    bj_give(1);
    bj_give(0);
    bj_give(1);
    phase = BJ_PLAY;
    if (bj_total(0) == 21 || bj_total(1) == 21)
        bj_settle(bj_total(0) == 21 && bj_total(1) == 21 ? BJ_PUSH : bj_total(0) == 21 ? BJ_NATURAL : BJ_LOSE);
    return 1;
}

static void bj_dealer_plays(void)
{
    unsigned char mine = bj_total(0);
    while (bj_total(1) < TWENTYONE_RULE_DEALER_STANDS) bj_give(1);
    if (bj_total(1) > 21) bj_settle(BJ_DEALER_BUST);
    else bj_settle(mine > bj_total(1) ? BJ_WIN : mine < bj_total(1) ? BJ_LOSE : BJ_PUSH);
}

static unsigned char bj_hit(void)
{
    if (phase != BJ_PLAY) return 0;
    bj_give(0);
    if (bj_total(0) > 21) bj_settle(BJ_BUST);
    else if (bj_total(0) == 21) bj_dealer_plays();
    return 1;
}

static unsigned char bj_stand(void)
{
    if (phase != BJ_PLAY) return 0;
    bj_dealer_plays();
    return 1;
}

static unsigned char bj_can_double(void)
{
    return (unsigned char)(TWENTYONE_RULE_DOUBLE_DOWN && phase == BJ_PLAY && hand_size[0] == 2 && chips >= bet * 2);
}

static unsigned char bj_double(void)
{
    if (!bj_can_double()) return 0;
    doubled = 1;
    bj_give(0);
    if (bj_total(0) > 21) bj_settle(BJ_BUST);
    else bj_dealer_plays();
    return 1;
}

static unsigned char bj_next_round(void)
{
    if (phase != BJ_ROUND_OVER) return 0;
    phase = BJ_BET;
    bj_clamp_bet();
    return 1;
}

#ifdef RETRO_TEST_HOOKS
/* Test hooks of the Tests pane (never compiled into a real build): the table of endings, the ending reached (-1 while
 * the game goes on) and the observable state as key=value lines. */
#include <stdio.h>
static const char *const test_endings[] = {"win", "lose", "quit"};
static int test_ending(void)
{
    if (session_end == BJ_END_WIN) return 0;
    if (session_end == BJ_END_LOSE) return 1;
    return quit_flag ? 2 : -1;
}
static void test_dump(void)
{
    printf("chips=%ld\nbet=%ld\nrounds=%u\nwon=%u\nphase=%u\nshuffles=%u\nyou=%u\ndealer=%u\n", chips, bet, rounds, rounds_won,
           (unsigned)phase, shuffles, (unsigned)bj_total(0), (unsigned)bj_total(1));
}
#endif
#endif
