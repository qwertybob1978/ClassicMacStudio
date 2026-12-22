/* Twenty-One Table: an original card game on the public-domain rules of Twenty-One, with a seeded shuffle and a chip bankroll. */
#include <stdio.h>
#include <string.h>
#include "twentyone_engine.h"
#if RETRO_GRAPHICS
#include "game_sound.h"
#else
#define retro_sfx(id) ((void)0)
#define retro_music(on) ((void)0)
#endif

#include "table_ui.h"

#if RETRO_GRAPHICS
#include "twentyone_gfx.h"
#define TOTAL_ROW_DEALER 3
#define DEALER_ROW 5
#define TOTAL_ROW_YOU 9
#define YOU_ROW 11
#define MSG_ROW 15
#define HELP_ROW 20
#else
#define TOTAL_ROW_DEALER 3
#define DEALER_ROW 4
#define TOTAL_ROW_YOU 6
#define YOU_ROW 7
#define MSG_ROW 9
#define HELP_ROW 12
#endif

#if RETRO_GRAPHICS
#define RETRO_TEXT_BEEP() ((void)0)
#else
#define RETRO_TEXT_BEEP() retro_beep()
#endif

static unsigned long idle_frames;
static unsigned char menu_open = 1;

static const char *result_text(void)
{
    switch (round_result) {
    case BJ_WIN: return "YOU WIN THE HAND";
    case BJ_LOSE: return "THE DEALER WINS";
    case BJ_PUSH: return "PUSH: YOUR BET IS RETURNED";
    case BJ_NATURAL: return "TWENTY-ONE! YOU WIN BIG";
    case BJ_BUST: return "BUST OVER 21: YOU LOSE";
    case BJ_DEALER_BUST: return "DEALER BUSTS: YOU WIN";
    default: return "YOUR MOVE";
    }
}

#if RETRO_GRAPHICS
static unsigned char drawn_hand[2][BJ_MAX_HAND + 1];

static void draw_hand(unsigned char who, unsigned char row)
{
    unsigned char i, now[BJ_MAX_HAND + 1];
    if (ui_cleared) {
        memset(drawn_hand, 255, sizeof drawn_hand);
        ui_cleared = 0;
    }
    for (i = 0; i < hand_size[who]; ++i) now[i] = (unsigned char)(hand[who][i] + (who == 1 && i == 1 && phase == BJ_PLAY ? 128 : 0));
    now[hand_size[who]] = 255;
    if (memcmp(now, drawn_hand[who], (size_t)hand_size[who] + 1) == 0) return;
    memcpy(drawn_hand[who], now, (size_t)hand_size[who] + 1);
    retro_gfx_fill(0, (short)(row * 8 - 4), 256, 24, RETRO_BLACK);
    for (i = 0; i < hand_size[who] && i < 7; ++i)
        draw_card((unsigned char)(1 + 4 * i), row, hand[who][i], (unsigned char)(who == 1 && i == 1 && phase == BJ_PLAY));
}
#else
static void draw_hand(unsigned char who, unsigned char row)
{
    char line[UI_COLS + 1], one[8];
    unsigned char i;
    line[0] = 0;
    for (i = 0; i < hand_size[who] && i < 7; ++i) {
        if (who == 1 && i == 1 && phase == BJ_PLAY) strcpy(one, "?? ");
        else sprintf(one, "%s%c ", twentyone_ranks[hand[who][i] % BJ_RANKS], twentyone_suits[hand[who][i] / BJ_RANKS][0]);
        strcat(line, one);
    }
    ui_line(0, row, UI_WHITE, line);
}
#endif

static void draw_menu(void)
{
    char text[40];
    ui_clear();
    ui_line(0, 0, UI_YELLOW, "TWENTY-ONE TABLE");
    ui_line(0, 2, UI_WHITE, "BEAT THE DEALER TO 21 WITHOUT");
    ui_line(0, 3, UI_WHITE, "GOING OVER. ACES COUNT 1 OR 11,");
    ui_line(0, 4, UI_WHITE, "FACES 10. DEALER STANDS ON 17.");
    sprintf(text, "START WITH %ld CHIPS, REACH %ld.", (long)TWENTYONE_RULE_START_CHIPS, (long)TWENTYONE_RULE_TARGET_CHIPS);
    ui_line(0, 6, UI_WHITE, text);
    ui_line(0, 7, UI_WHITE, "A NATURAL 21 PAYS 3 TO 2.");
    ui_line(0, 10, UI_GREEN, "SPACE SIT DOWN AND DEAL");
    ui_line(0, 12, UI_GREY, "THE WAIT BEFORE YOUR FIRST KEY");
    ui_line(0, 13, UI_GREY, "SEEDS THE SHUFFLE.");
    ui_line(0, 15, UI_GREY, "Q QUIT");
    ui_present();
}

static void draw(void)
{
    char text[48];
    sprintf(text, "CHIPS %ld  BET %ld  GOAL %ld", chips, bet, (long)TWENTYONE_RULE_TARGET_CHIPS);
    ui_line(0, 0, UI_YELLOW, "TWENTY-ONE TABLE");
    ui_line(0, 1, UI_WHITE, text);
    if (hand_size[1] == 0) strcpy(text, "DEALER");
    else if (phase == BJ_PLAY) sprintf(text, "DEALER SHOWS %u", (unsigned)bj_value(hand[1][0]) == 11 ? 11u : (unsigned)bj_value(hand[1][0]));
    else sprintf(text, "DEALER %u", (unsigned)bj_total(1));
    ui_line(0, TOTAL_ROW_DEALER, UI_CYAN, text);
    draw_hand(1, DEALER_ROW);
    if (hand_size[0] == 0) strcpy(text, "YOU");
    else sprintf(text, "YOU %u%s", (unsigned)bj_total(0), bj_soft(0) && bj_total(0) < 21 ? " SOFT" : "");
    ui_line(0, TOTAL_ROW_YOU, UI_CYAN, text);
    draw_hand(0, YOU_ROW);
    if (phase == BJ_BET) ui_line(0, MSG_ROW, UI_YELLOW, "PLACE YOUR BET");
    else if (phase == BJ_SESSION_OVER) ui_line(0, MSG_ROW, UI_YELLOW, session_end == BJ_END_WIN ? "YOU REACHED THE GOAL! YOU WIN" : "YOU CANNOT COVER A BET. GAME OVER");
    else ui_line(0, MSG_ROW, UI_YELLOW, result_text());
    if (phase == BJ_BET) {
        ui_line(0, HELP_ROW, UI_GREY, "A/D LOWER/RAISE BET  SPACE DEAL");
        ui_line(0, (unsigned char)(HELP_ROW + 1), UI_GREY, "Q QUIT");
    } else if (phase == BJ_PLAY) {
        ui_line(0, HELP_ROW, UI_GREY, bj_can_double() ? "H HIT  S STAND  D DOUBLE DOWN" : "H HIT  S STAND");
        ui_line(0, (unsigned char)(HELP_ROW + 1), UI_GREY, "Q QUIT");
    } else {
        ui_line(0, HELP_ROW, UI_GREY, phase == BJ_SESSION_OVER ? "R NEW GAME  Q QUIT" : "SPACE NEXT HAND  Q QUIT");
        ui_line(0, (unsigned char)(HELP_ROW + 1), UI_GREY, "");
    }
    ui_present();
}

/* The effect of what one key did: the card or chip, then the result of a finished round or session. */
static void table_sound(unsigned char phase_before, unsigned char hand_before, long bet_before)
{
    if (phase != phase_before && (phase == BJ_ROUND_OVER || phase == BJ_SESSION_OVER)) {
        if (phase == BJ_SESSION_OVER) retro_sfx(session_end == BJ_END_WIN ? SFX_JINGLE_GOAL : SFX_JINGLE_BROKE);
        else if (round_result == BJ_NATURAL) retro_sfx(SFX_JINGLE_NATURAL);
        else if (round_result == BJ_WIN || round_result == BJ_DEALER_BUST) retro_sfx(SFX_JINGLE_WIN);
        else if (round_result == BJ_PUSH) retro_sfx(SFX_PUSH);
        else if (round_result == BJ_BUST) retro_sfx(SFX_BUST);
        else retro_sfx(SFX_LOSE);
    } else if (hand_size[0] != hand_before) retro_sfx(SFX_DEAL);
    else if (phase == BJ_BET && bet != bet_before) retro_sfx(SFX_CHIP);
    else if (phase != phase_before && phase == BJ_PLAY) retro_sfx(SFX_DEAL);
}

int main(void)
{
    int key, running = 1;
    unsigned char phase_before, hand_before;
    long bet_before;
    if (!retro_open("Twenty-One Table")) return 1;
    draw_menu();
    retro_music(1);
    while (running) {
        key = retro_poll_key();
        if (!key) {
            if (menu_open) ++idle_frames;
            retro_wait_frame();
            continue;
        }
        if (key == RETRO_QUIT) break;
        if (key == 'q' || key == 'Q') {
            quit_flag = 1;
            break;
        }
        if (key == RETRO_REDRAW) {
            ui_clear();
            if (menu_open) draw_menu(); else draw();
            continue;
        }
        if (menu_open) {
            if (ui_is_confirm(key)) {
                bj_new_session(idle_frames);
                menu_open = 0;
                ui_clear();
                draw();
            }
            continue;
        }
        phase_before = phase; hand_before = hand_size[0]; bet_before = bet;
        switch (key) {
        case 'a': case 'A': bj_change_bet(-1); break;
        case 'd': case 'D':
            if (phase == BJ_BET) bj_change_bet(1);
            else if (bj_double()) { RETRO_TEXT_BEEP(); }
            break;
        case 'h': case 'H': bj_hit(); break;
        case 's': case 'S': bj_stand(); break;
        case 'r': case 'R':
            if (phase == BJ_SESSION_OVER) { bj_new_session(idle_frames + rounds + 1); ui_clear(); }
            break;
        default:
            if (ui_is_confirm(key)) {
                if (phase == BJ_BET) bj_deal();
                else if (phase == BJ_ROUND_OVER) bj_next_round();
            }
            break;
        }
#if RETRO_GRAPHICS
        table_sound(phase_before, hand_before, bet_before);
#else
        (void)phase_before; (void)hand_before; (void)bet_before;
        if (phase == BJ_ROUND_OVER && round_result == BJ_NATURAL) retro_beep();
#endif
        draw();
    }
    retro_close();
    return 0;
}
