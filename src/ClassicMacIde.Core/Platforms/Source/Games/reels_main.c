/* Lucky Reels: an original three-reel slot machine with a pay table from the Data editor, a bet, credits and a seeded generator. */
#include <stdio.h>
#include <string.h>
#include "reels_engine.h"
#if RETRO_GRAPHICS
#include "game_sound.h"
#else
#define retro_sfx(id) ((void)0)
#define retro_music(on) ((void)0)
#endif
#include "table_ui.h"

#if RETRO_GRAPHICS
#include "reels_gfx.h"
#define MSG_ROW 12
#define HELP_ROW 19
#else
#define MSG_ROW 9
#define HELP_ROW 12
#endif

static unsigned long idle_frames;
static unsigned char menu_open = 1, pays_open;

static void draw_pays(void)
{
    char text[40];
    unsigned char i;
    ui_clear();
    ui_line(0, 0, UI_YELLOW, "LUCKY REELS PAY TABLE");
    sprintf(text, "%s %-7s %5s %4s %4s", " ", "SYMBOL", "THREE", "TWO", "ONE");
    ui_line(0, 1, UI_GREY, text);
    for (i = 0; i < PAYS_COUNT && i < 8; ++i) {
        sprintf(text, "%s %-7s %5u %4u %4u", symbols[pays[i].symbol].letter, symbols[pays[i].symbol].name,
                (unsigned)pays[i].three, (unsigned)pays[i].two, (unsigned)pays[i].one);
        ui_line(0, (unsigned char)(3 + i), UI_WHITE, text);
    }
    ui_line(0, 12, UI_GREY, "PAYS ARE TIMES YOUR BET, READ");
    ui_line(0, 13, UI_GREY, "FROM THE LEFT REEL ON THE LINE.");
    ui_line(0, 15, UI_GREEN, "ANY KEY GOES BACK");
    ui_present();
}

static void draw_menu(void)
{
    char text[40];
    ui_clear();
    ui_line(0, 0, UI_YELLOW, "LUCKY REELS");
    ui_line(0, 2, UI_WHITE, "THREE REELS, ONE PAY LINE.");
    sprintf(text, "START WITH %u CREDITS.", (unsigned)tuning[0].start_credits);
    ui_line(0, 3, UI_WHITE, text);
    sprintf(text, "REACH %u CREDITS TO WIN.", (unsigned)tuning[0].target);
    ui_line(0, 4, UI_WHITE, text);
    ui_line(0, 5, UI_WHITE, "RUN OUT AND THE MACHINE WINS.");
    ui_line(0, 8, UI_GREEN, "SPACE START PLAYING");
    ui_line(0, 9, UI_GREEN, "P PAY TABLE");
    ui_line(0, 11, UI_GREY, "THE WAIT BEFORE YOUR FIRST KEY");
    ui_line(0, 12, UI_GREY, "SEEDS THE REELS.");
    ui_line(0, 14, UI_GREY, "Q QUIT");
    ui_present();
}

#if RETRO_GRAPHICS
static void draw_reels(const unsigned char *spin_phase)
{
    unsigned char reel;
    for (reel = 0; reel < REELS_REELS; ++reel) {
        if (spin_phase && spin_phase[reel])
            draw_reel_window(reel, (unsigned char)((spin_phase[reel] + 5 * reel) % SYMBOLS_COUNT), (unsigned char)((spin_phase[reel] + 5 * reel + 1) % SYMBOLS_COUNT),
                             (unsigned char)((spin_phase[reel] + 5 * reel + 2) % SYMBOLS_COUNT));
        else draw_reel_window(reel, reel_show(reel, -1), reel_show(reel, 0), reel_show(reel, 1));
    }
    gfx_line(4, 6, 2, UI_RED, ">>");
    gfx_line(27, 6, 2, UI_RED, "<<");
}
#else
static void draw_reels(const unsigned char *spin_phase)
{
    char row[UI_COLS + 1];
    int r;
    unsigned char reel, symbol;
    ui_line(0, 3, UI_GREY, "      +---+---+---+");
    for (r = -1; r <= 1; ++r) {
        strcpy(row, r == 0 ? "   >> |" : "      |");
        for (reel = 0; reel < REELS_REELS; ++reel) {
            symbol = spin_phase && spin_phase[reel] ? (unsigned char)((spin_phase[reel] + 5 * reel + r + 1) % SYMBOLS_COUNT) : reel_show(reel, r);
            strcat(row, " ");
            strcat(row, symbols[symbol].letter);
            strcat(row, " |");
        }
        if (r == 0) strcat(row, " <<");
        ui_line(0, (unsigned char)(4 + r + 1), r == 0 ? UI_YELLOW : UI_WHITE, row);
    }
    ui_line(0, 7, UI_GREY, "      +---+---+---+");
}
#endif

static void draw(const char *message, const unsigned char *spin_phase)
{
    char text[48];
    sprintf(text, "CREDITS %ld  BET %ld  GOAL %u", credits, bet, (unsigned)tuning[0].target);
    ui_line(0, 0, UI_YELLOW, "LUCKY REELS");
    ui_line(0, 1, UI_WHITE, text);
    draw_reels(spin_phase);
    ui_line(0, MSG_ROW, UI_YELLOW, message);
    sprintf(text, "HOLD %c %c %c", held[0] ? '1' : '-', held[1] ? '2' : '-', held[2] ? '3' : '-');
    ui_line(0, (unsigned char)(MSG_ROW + 1), UI_CYAN, spins == 0 || hold_spent || !tuning[0].hold_enabled ? "" : text);
    ui_line(0, HELP_ROW, UI_GREY, "W/S BET  SPACE SPIN");
    ui_line(0, (unsigned char)(HELP_ROW + 1), UI_GREY, "1 2 3 HOLD  P PAYS  Q QUIT");
    if (phase == REELS_OVER) ui_line(0, (unsigned char)(HELP_ROW + 2), UI_GREEN, session_end == REELS_END_WIN ? "JACKPOT TARGET! R NEW GAME" : "OUT OF CREDITS. R NEW GAME");
    else ui_line(0, (unsigned char)(HELP_ROW + 2), UI_GREEN, "");
    ui_present();
}

static void win_text(char *text)
{
    static const char *const names[] = {"", "ONE", "TWO", "THREE"};
    if (!win_kind) strcpy(text, spins ? "NO WIN" : "SPIN TO PLAY");
    else sprintf(text, "%s %s: WIN %ld", names[win_kind], symbols[win_symbol].name, last_win);
}

/* The reels turn for a moment and stop from left to right. */
static void animate(void)
{
    unsigned char spin_phase[REELS_REELS], was_spinning[REELS_REELS], reel, frame, frames = (unsigned char)tuning[0].spin_frames;
    for (reel = 0; reel < REELS_REELS; ++reel) was_spinning[reel] = 0;
    for (frame = 0; frame < frames; ++frame) {
        for (reel = 0; reel < REELS_REELS; ++reel)
            spin_phase[reel] = held[reel] || frame >= (unsigned char)(frames / 2 + reel * (frames / 6 + 1)) ? 0 : (unsigned char)(frame + 1);
        draw("SPINNING...", spin_phase);
        for (reel = 0; reel < REELS_REELS; ++reel)
            if (!held[reel] && !spin_phase[reel] && was_spinning[reel]) retro_sfx(SFX_STOP);
        for (reel = 0; reel < REELS_REELS; ++reel) was_spinning[reel] = spin_phase[reel];
    }
}

static void spin(void)
{
    char text[48];
    unsigned char before[REELS_REELS], i;
    for (i = 0; i < REELS_REELS; ++i) before[i] = held[i];
    if (!reels_spin()) { retro_sfx(SFX_ERROR); return; }
    retro_sfx(SFX_SPIN);
    for (i = 0; i < REELS_REELS; ++i) held[i] = (unsigned char)(before[i] && hold_used);
    animate();
    for (i = 0; i < REELS_REELS; ++i) held[i] = 0;
    win_text(text);
    draw(text, 0);
    if (phase == REELS_OVER) retro_sfx(session_end == REELS_END_WIN ? SFX_JINGLE_JACKPOT : SFX_JINGLE_OUT_OF_CREDITS);
    else if (last_win > 0) retro_sfx(win_kind == 3 ? SFX_JINGLE_BIG_WIN : SFX_WIN);
#if !RETRO_GRAPHICS
    if (last_win > 0) retro_beep();
#endif
}

int main(void)
{
    int key, running = 1;
    char text[48];
    if (!retro_open("Lucky Reels")) return 1;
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
        if (pays_open) {
            pays_open = 0;
            ui_clear();
            if (menu_open) draw_menu(); else { win_text(text); draw(text, 0); }
            continue;
        }
        if (key == 'p' || key == 'P') {
            pays_open = 1;
            draw_pays();
            continue;
        }
        if (key == RETRO_REDRAW) {
            ui_clear();
            if (menu_open) draw_menu(); else { win_text(text); draw(text, 0); }
            continue;
        }
        if (menu_open) {
            if (ui_is_confirm(key)) {
                reels_new_session(idle_frames);
                menu_open = 0;
                ui_clear();
                draw("SPIN TO PLAY", 0);
            }
            continue;
        }
        switch (key) {
        case 'w': case 'W': reels_change_bet(1); retro_sfx(SFX_CLICK); break;
        case 's': case 'S': reels_change_bet(-1); retro_sfx(SFX_CLICK); break;
        case '1': case '2': case '3': if (reels_toggle_hold((unsigned char)(key - '1'))) retro_sfx(SFX_HOLD); break;
        case 'r': case 'R':
            if (phase == REELS_OVER) { reels_new_session(idle_frames + spins + 1); ui_clear(); }
            break;
        default:
            if (ui_is_confirm(key)) { spin(); continue; }
            break;
        }
        win_text(text);
        draw(text, 0);
    }
    retro_close();
    return 0;
}
