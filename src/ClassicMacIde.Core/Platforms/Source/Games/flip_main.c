/* Flip Fields: an original disc-flipping board game (the public-domain rules of Reversi) with a computer opponent. */
#include <stdio.h>
#include <string.h>
#include "flip_engine.h"
#if RETRO_GRAPHICS
#include "game_sound.h"
#else
#define retro_sfx(id) ((void)0)
#define retro_music(on) ((void)0)
#endif

#include "table_ui.h"

#if RETRO_GRAPHICS
#include "flip_gfx.h"
#define BOARD_ROW 4
#define NOTICE_ROW 20
#define HELP_ROW 21
#define RESULT_ROW 23
#else
#define BOARD_ROW 3
#define NOTICE_ROW 12
#define HELP_ROW 13
#define RESULT_ROW 15
#endif

static const char *notice = "";
static unsigned char menu_open = 1;

static void result_text(char *text)
{
    unsigned char dark = flip_discs(board, FLIP_DARK), light = flip_discs(board, FLIP_LIGHT);
    const char *who = flip_result() == FLIP_END_DRAW ? "DRAW" :
        players == 2 ? (dark > light ? "DARK WINS" : "LIGHT WINS") : (dark > light ? "YOU WIN" : "YOU LOSE");
    sprintf(text, "%s  %u TO %u", who, (unsigned)dark, (unsigned)light);
}

static const char *status_text(void)
{
    if (finished) return "GAME OVER";
    if (players == 2) return turn == FLIP_DARK ? "DARK MOVES (X)" : "LIGHT MOVES (O)";
    return turn == FLIP_DARK ? "YOUR MOVE" : "COMPUTER MOVES";
}

#if RETRO_GRAPHICS
static unsigned char drawn_kind[FLIP_CELLS];

static void draw_board(void)
{
    unsigned char cell, kind, show = hints && !finished && (players == 2 || turn == FLIP_DARK);
    if (ui_cleared) {
        memset(drawn_kind, 255, sizeof drawn_kind);
        ui_cleared = 0;
    }
    for (cell = 0; cell < FLIP_CELLS; ++cell) {
        kind = board[cell] == FLIP_DARK ? FLIP_ART_DARK : board[cell] == FLIP_LIGHT ? FLIP_ART_LIGHT :
            (show && flip_gain(board, cell, turn)) ? FLIP_ART_HINT : FLIP_ART_EMPTY;
        if (cell == cursor && !finished) kind = (unsigned char)(kind + FLIP_ART_CURSOR);
        else if (((cell & 7) ^ (cell >> 3)) & 1) kind = (unsigned char)(kind + FLIP_ART_ALT);
        if (drawn_kind[cell] == kind) continue;
        drawn_kind[cell] = kind;
        art_cell2x((unsigned char)(8 + 2 * (cell % FLIP_N)), (unsigned char)(BOARD_ROW + 2 * (cell / FLIP_N)), (unsigned char)(4 * kind));
    }
}
#else
static void draw_board(void)
{
    char row[UI_COLS + 1];
    unsigned char x, y, cell, show = (unsigned char)(hints && !finished && (players == 2 || turn == FLIP_DARK));
    for (y = 0; y < FLIP_N; ++y) {
        memset(row, ' ', 4);
        for (x = 0; x < FLIP_N; ++x) {
            cell = (unsigned char)(y * FLIP_N + x);
            row[4 + 3 * x] = cell == cursor && !finished ? '[' : ' ';
            row[5 + 3 * x] = board[cell] == FLIP_DARK ? 'X' : board[cell] == FLIP_LIGHT ? 'O' :
                (show && flip_gain(board, cell, turn)) ? '+' : '.';
            row[6 + 3 * x] = cell == cursor && !finished ? ']' : ' ';
        }
        row[28] = 0;
        ui_line(0, (unsigned char)(BOARD_ROW + y), UI_WHITE, row);
    }
}
#endif

static void draw_menu(void)
{
    char text[40];
    ui_clear();
    ui_line(0, 0, UI_YELLOW, "FLIP FIELDS");
    ui_line(0, 2, UI_WHITE, "TRAP YOUR RIVAL'S DISCS BETWEEN");
    ui_line(0, 3, UI_WHITE, "TWO OF YOURS AND FLIP THEM.");
    ui_line(0, 4, UI_WHITE, "MOST DISCS WHEN THE BOARD IS");
    ui_line(0, 5, UI_WHITE, "FULL WINS. YOU PLAY DARK (X).");
    ui_line(0, 7, UI_GREEN, "1 PLAY EASY COMPUTER");
    ui_line(0, 8, UI_GREEN, "2 PLAY MEDIUM COMPUTER");
    ui_line(0, 9, UI_GREEN, "3 PLAY HARD COMPUTER");
    ui_line(0, 10, UI_GREEN, "P TWO PLAYERS");
    sprintf(text, "N START: %s", flip_names[start_index]);
    ui_line(0, 12, UI_CYAN, text);
    ui_line(0, 14, UI_GREY, "H HINTS ON/OFF   Q QUIT");
    ui_line(0, 15, UI_GREY, hints ? "HINTS ARE ON" : "HINTS ARE OFF");
    ui_present();
}

static void draw(void)
{
    char text[40];
    sprintf(text, "DARK X %u   LIGHT O %u", (unsigned)flip_discs(board, FLIP_DARK), (unsigned)flip_discs(board, FLIP_LIGHT));
    ui_line(0, 0, UI_YELLOW, "FLIP FIELDS");
    ui_line(0, 1, UI_WHITE, text);
    ui_line(0, 2, UI_GREEN, status_text());
    draw_board();
    ui_line(0, NOTICE_ROW, UI_YELLOW, notice);
    ui_line(0, HELP_ROW, UI_GREY, "WASD MOVE  SPACE PLAY  H HINTS");
    ui_line(0, (unsigned char)(HELP_ROW + 1), UI_GREY, "M MENU  Q QUIT");
    if (finished) {
        result_text(text);
        ui_line(0, RESULT_ROW, UI_YELLOW, text);
    } else {
        ui_line(0, RESULT_ROW, UI_YELLOW, "");
    }
    ui_present();
}

static void computer_turns(void)
{
    unsigned char cell;
    while (players == 1 && !finished && turn == FLIP_LIGHT) {
        notice = "COMPUTER THINKS...";
        draw();
        cell = flip_choose(FLIP_LIGHT, ai_level);
        if (cell == FLIP_NONE || !flip_move(cell)) break;
        retro_sfx(SFX_FLIP);
    }
    if (passed_side && !finished) retro_sfx(SFX_PASS);
    if (passed_side) notice = passed_side == FLIP_LIGHT && players == 1 ? "COMPUTER PASSES" : passed_side == FLIP_DARK && players == 1 ? "YOU HAVE NO MOVE: PASS" : "NO MOVE: PASS";
    else if (!finished) notice = "";
    if (finished) {
#if RETRO_GRAPHICS
        if (flip_result() == FLIP_END_DRAW) retro_sfx(SFX_JINGLE_DRAW);
        else if (players == 2 || flip_discs(board, FLIP_DARK) > flip_discs(board, FLIP_LIGHT)) retro_sfx(SFX_JINGLE_WIN);
        else retro_sfx(SFX_JINGLE_LOSE);
#else
        retro_beep();
#endif
    }
}

static void start_game(unsigned char count, unsigned char level)
{
    flip_new_game(start_index, count, level);
    menu_open = 0;
    notice = "";
    ui_clear();
    computer_turns();
}

static void move_cursor(int dx, int dy)
{
    int x = cursor % FLIP_N + dx, y = cursor / FLIP_N + dy;
    if (x >= 0 && x < FLIP_N && y >= 0 && y < FLIP_N) cursor = (unsigned char)(y * FLIP_N + x);
}

int main(void)
{
    int key, running = 1;
    if (!retro_open("Flip Fields")) return 1;
    draw_menu();
    retro_music(1);
    while (running) {
        key = retro_poll_key();
        if (!key) { retro_wait_frame(); continue; }
        if (key == RETRO_QUIT) break;
        if (key == 'q' || key == 'Q') {
            quit_flag = 1;
            break;
        }
        if (key == RETRO_REDRAW) {
            if (menu_open) draw_menu(); else { ui_clear(); draw(); }
            continue;
        }
        if (key == 'h' || key == 'H') hints = (unsigned char)!hints;
        if (menu_open) {
            switch (key) {
            case '1': case '2': case '3': start_game(1, (unsigned char)(key - '0')); break;
            case 'p': case 'P': start_game(2, 1); break;
            case 'n': case 'N': start_index = (unsigned char)((start_index + 1) % FLIP_LEVELS); break;
            default: break;
            }
            if (menu_open) draw_menu(); else draw();
            continue;
        }
        switch (key) {
        case 'w': case 'W': move_cursor(0, -1); break;
        case 's': case 'S': move_cursor(0, 1); break;
        case 'a': case 'A': move_cursor(-1, 0); break;
        case 'd': case 'D': move_cursor(1, 0); break;
        case 'm': case 'M': menu_open = 1; ui_clear(); draw_menu(); continue;
        default:
            if (ui_is_confirm(key) && !finished) {
                if (flip_move(cursor)) { retro_sfx(SFX_PLACE); computer_turns(); }
                else { notice = "NOT A LEGAL MOVE"; retro_sfx(SFX_ILLEGAL); }
            }
            break;
        }
        draw();
    }
    if (finished) quit_flag = 0;
    retro_close();
    return 0;
}
