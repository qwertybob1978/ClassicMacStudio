/* Twenty-One Table for the Game Boy: beat the dealer to 21. The rules are twentyone_engine.h and twentyone.cmrules
 * (Rules editor); the card picture is twentyone.cmsprites (Sprites editor). The bankroll is kept in save RAM. */
#include <string.h>
#include "retro_gb.h"
#include "gb_art.h"
#include "twentyone_engine.h"
#include "game_sound.h"

#define DEALER_ROW 3
#define PLAYER_ROW 9
#define MAX_SHOWN 6

/* A card is 3 x 4 tiles: a frame, the rank in two font tiles and the suit. */
static void draw_card(uint8_t x, uint8_t y, uint8_t card, uint8_t down)
{
    uint8_t rank = (uint8_t)(card % BJ_RANKS), suit = (uint8_t)(card / BJ_RANKS), i;
    const char *name;
    if (down) {
        for (i = 0; i < 12; ++i) gb_tile((uint8_t)(x + i % 3), (uint8_t)(y + i / 3), ART_BACK);
        return;
    }
    gb_tile(x, y, ART_CARD_TL);
    gb_tile((uint8_t)(x + 1), y, ART_CARD_T);
    gb_tile((uint8_t)(x + 2), y, ART_CARD_TR);
    for (i = 1; i < 3; ++i) {
        gb_tile(x, (uint8_t)(y + i), ART_CARD_L);
        gb_tile((uint8_t)(x + 1), (uint8_t)(y + i), ART_CARD_MIDDLE);
        gb_tile((uint8_t)(x + 2), (uint8_t)(y + i), ART_CARD_R);
    }
    gb_tile(x, (uint8_t)(y + 3), ART_CARD_BL);
    gb_tile((uint8_t)(x + 1), (uint8_t)(y + 3), ART_CARD_B);
    gb_tile((uint8_t)(x + 2), (uint8_t)(y + 3), ART_CARD_BR);
    name = twentyone_ranks[rank];
    gb_text((uint8_t)(x + (name[1] ? 0 : 1)), (uint8_t)(y + 1), name);
    gb_tile((uint8_t)(x + 1), (uint8_t)(y + 2), (uint8_t)(ART_CLUB + suit));
}

static void line(uint8_t row, const char *text)
{
    char out[GB_COLS + 1];
    uint8_t i;
    memset(out, ' ', GB_COLS);
    out[GB_COLS] = 0;
    for (i = 0; i < GB_COLS && text[i]; ++i) out[i] = text[i];
    gb_text(0, row, out);
}

static void draw_hand(uint8_t who, uint8_t row)
{
    uint8_t i, shown = hand_size[who], step;
    for (i = 0; i < 4; ++i) line((uint8_t)(row + i), "");
    if (shown > MAX_SHOWN) shown = MAX_SHOWN;
    step = shown > 6 ? 2 : 3;
    for (i = 0; i < shown; ++i)
        draw_card((uint8_t)(1 + step * i), row, hand[who][i], (uint8_t)(who == 1 && i == 1 && phase == BJ_PLAY));
}

static const char *message(void)
{
    if (phase == BJ_SESSION_OVER) return session_end == BJ_END_WIN ? "TABLE BEATEN!" : "OUT OF CHIPS";
    if (phase == BJ_BET) return "PLACE YOUR BET";
    switch (round_result) {
    case BJ_WIN: return "YOU WIN THE HAND";
    case BJ_LOSE: return "DEALER WINS";
    case BJ_PUSH: return "PUSH: BET BACK";
    case BJ_NATURAL: return "TWENTY-ONE!";
    case BJ_BUST: return "BUST: YOU LOSE";
    case BJ_DEALER_BUST: return "DEALER BUSTS";
    default: return "HIT OR STAND?";
    }
}

static void draw(void)
{
    line(0, "CHIPS      BET");
    gb_number(6, 0, (uint32_t)chips, 4);
    gb_number(15, 0, (uint32_t)bet, 3);
    line(2, "DEALER");
    line(8, "YOU");
    draw_hand(1, DEALER_ROW);
    draw_hand(0, PLAYER_ROW);
    if (hand_size[0]) gb_number(17, 8, bj_total(0), 2);
    if (hand_size[1] && phase != BJ_PLAY) gb_number(17, 2, bj_total(1), 2);
    line(14, message());
    line(16, phase == BJ_PLAY ? "A HIT  B STAND" : phase == BJ_BET ? "A DEAL  <> BET" : "A NEXT HAND");
    line(17, phase == BJ_PLAY && bj_can_double() ? "UP DOUBLE" : "");
}

static void title(void)
{
    gb_cls();
    gb_center(2, "TWENTY-ONE TABLE");
    draw_card(5, 4, 0, 0);
    draw_card(12, 4, 36, 0);
    gb_center(10, "BEAT THE DEALER");
    gb_text(4, 12, "TARGET");
    gb_number(11, 12, TWENTYONE_RULE_TARGET_CHIPS, 4);
    gb_center(15, "A START");
}

static void settle_sound(void)
{
    if (phase == BJ_SESSION_OVER) retro_sfx(session_end == BJ_END_WIN ? SFX_JINGLE_GOAL : SFX_JINGLE_BROKE);
    else if (round_result == BJ_NATURAL) retro_sfx(SFX_JINGLE_NATURAL);
    else if (round_result == BJ_WIN || round_result == BJ_DEALER_BUST) retro_sfx(SFX_JINGLE_WIN);
    else if (round_result == BJ_PUSH) retro_sfx(SFX_PUSH);
    else if (round_result == BJ_BUST) retro_sfx(SFX_BUST);
    else if (round_result == BJ_LOSE) retro_sfx(SFX_LOSE);
}

void main(void)
{
    int key;
    uint16_t waited = 0, stored;
    gb_open();
    retro_music(1);
    title();
    while (retro_gfx_poll_key() != ' ') { ++waited; retro_gfx_present(); }
    bj_new_session((unsigned long)waited + DIV_REG);
    if (gb_load(&stored, sizeof stored) && stored >= TWENTYONE_RULE_MIN_BET && stored < TWENTYONE_RULE_TARGET_CHIPS) chips = stored;
    bj_clamp_bet();
    gb_cls();
    draw();
    for (;;) {
        key = retro_gfx_poll_key();
        if (key) {
            if (phase == BJ_BET) {
                if (key == 'a' || key == 'd') { bj_change_bet(key == 'd' ? 1 : -1); retro_sfx(SFX_CHIP); }
                else if (key == ' ' && bj_deal()) { retro_sfx(SFX_DEAL); settle_sound(); }
            } else if (phase == BJ_PLAY) {
                uint8_t acted = 0;
                if (key == ' ') acted = bj_hit();
                else if (key == 'e') acted = bj_stand();
                else if (key == 'w') acted = bj_double();
                if (acted) { retro_sfx(SFX_DEAL); settle_sound(); }
            } else if (key == ' ') {
                if (phase == BJ_SESSION_OVER) {
                    bj_new_session((unsigned long)DIV_REG + rounds);
                    gb_cls();
                } else bj_next_round();
            }
            draw();
            stored = phase == BJ_SESSION_OVER ? 0 : (uint16_t)chips;
            if (phase != BJ_PLAY) gb_save(&stored, sizeof stored);
        }
        retro_gfx_present();
    }
}
