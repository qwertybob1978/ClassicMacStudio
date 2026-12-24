/* Flip Fields for the Game Boy: trap your rival's discs on the 8 x 8 board. The rules are flip_engine.h and
 * flip.cmrules (Rules editor); the picture is flip.cmsprites (Sprites editor). You play dark against the computer. */
#include <string.h>
#include "retro_gb.h"
#include "gb_art.h"
#include "flip_engine.h"
#include "game_sound.h"

static uint8_t record[2]; /* games won and lost */
static uint8_t shown[FLIP_CELLS];
static uint8_t level_choice = 1;

static void draw_cursor(void)
{
    int16_t x = (cursor % FLIP_N) * 16, y = 8 + (cursor / FLIP_N) * 16;
    if (finished || turn != FLIP_DARK) {
        gb_hide_sprites();
        return;
    }
    gb_sprite(0, x, y, ART_OBJ_CURSOR);
    gb_sprite(1, x + 8, y, ART_OBJ_CURSOR + 1);
    gb_sprite(2, x, y + 8, ART_OBJ_CURSOR + 2);
    gb_sprite(3, x + 8, y + 8, ART_OBJ_CURSOR + 3);
}

static void draw_board(void)
{
    uint8_t cell, tile, show = (uint8_t)(hints && !finished && turn == FLIP_DARK);
    for (cell = 0; cell < FLIP_CELLS; ++cell) {
        tile = board[cell] == FLIP_DARK ? ART_DARK : board[cell] == FLIP_LIGHT ? ART_LIGHT :
            (show && flip_gain(board, cell, FLIP_DARK)) ? ART_HINT : ART_EMPTY;
        if (shown[cell] == tile) continue;
        shown[cell] = tile;
        gb_tile16((uint8_t)(2 * (cell % FLIP_N)), (uint8_t)(1 + 2 * (cell / FLIP_N)), tile);
    }
    gb_number(17, 3, flip_discs(board, FLIP_DARK), 2);
    gb_number(17, 7, flip_discs(board, FLIP_LIGHT), 2);
    draw_cursor();
}

static void notice(const char *text)
{
    char line[GB_COLS + 1];
    uint8_t i;
    memset(line, ' ', GB_COLS);
    line[GB_COLS] = 0;
    for (i = 0; i < GB_COLS && text[i]; ++i) line[i] = text[i];
    gb_text(0, 17, line);
}

static void start_screen(void)
{
    uint8_t i;
    static const char *const names[3] = {"EASY", "MEDIUM", "HARD"};
    gb_cls();
    gb_center(1, "FLIP FIELDS");
    gb_tile16(6, 3, ART_DARK);
    gb_tile16(12, 3, ART_LIGHT);
    gb_center(7, "TRAP AND FLIP");
    for (i = 0; i < 3; ++i) {
        gb_text(6, (uint8_t)(9 + i), i + 1 == level_choice ? ">" : " ");
        gb_text(8, (uint8_t)(9 + i), names[i]);
    }
    gb_center(13, "A START");
    gb_text(2, 15, "WON");
    gb_number(6, 15, record[0], 3);
    gb_text(11, 15, "LOST");
    gb_number(16, 15, record[1], 3);
}

static void menu(void)
{
    int key;
    start_screen();
    for (;;) {
        key = retro_gfx_poll_key();
        if (key == ' ' || key == 'p') return;
        if ((key == 'w' && level_choice > 1) || (key == 's' && level_choice < 3)) {
            level_choice = (uint8_t)(key == 'w' ? level_choice - 1 : level_choice + 1);
            start_screen();
        }
        retro_gfx_present();
    }
}

static void computer_turns(void)
{
    uint8_t cell;
    while (!finished && turn == FLIP_LIGHT) {
        notice("COMPUTER THINKS...");
        draw_board();
        cell = flip_choose(FLIP_LIGHT, ai_level);
        if (cell == FLIP_NONE || !flip_move(cell)) break;
        retro_sfx(SFX_FLIP);
    }
    if (passed_side && !finished) {
        retro_sfx(SFX_PASS);
        notice(passed_side == FLIP_LIGHT ? "COMPUTER PASSES" : "NO MOVE FOR YOU");
    } else {
        notice("A PLAY  B HINTS");
    }
    draw_board();
}

static void start_game(void)
{
    gb_cls();
    memset(shown, 0, sizeof shown);
    flip_new_game(0, 1, level_choice);
    cursor = 19;
    gb_text(16, 2, "YOU");
    gb_text(16, 6, "CPU");
    computer_turns();
}

void main(void)
{
    int key;
    gb_open();
    if (!gb_load(record, sizeof record)) record[0] = record[1] = 0;
    retro_music(1);
    menu();
    start_game();
    for (;;) {
        key = retro_gfx_poll_key();
        if (key == 'w' && cursor >= FLIP_N) cursor -= FLIP_N;
        else if (key == 's' && cursor < FLIP_CELLS - FLIP_N) cursor += FLIP_N;
        else if (key == 'a' && cursor % FLIP_N) --cursor;
        else if (key == 'd' && cursor % FLIP_N < FLIP_N - 1) ++cursor;
        else if (key == 'e') { hints = (unsigned char)!hints; draw_board(); }
        else if (key == 'p') { menu(); start_game(); }
        else if (key == ' ' && !finished) {
            if (flip_move(cursor)) {
                retro_sfx(SFX_PLACE);
                draw_board();
                computer_turns();
                if (finished) {
                    uint8_t mine = flip_discs(board, FLIP_DARK), theirs = flip_discs(board, FLIP_LIGHT);
                    notice(mine > theirs ? "YOU WIN!   START" : mine < theirs ? "YOU LOSE   START" : "DRAW       START");
                    retro_sfx(mine > theirs ? SFX_JINGLE_WIN : mine < theirs ? SFX_JINGLE_LOSE : SFX_JINGLE_DRAW);
                    if (mine > theirs && record[0] < 255) ++record[0];
                    if (mine < theirs && record[1] < 255) ++record[1];
                    gb_save(record, sizeof record);
                }
            } else retro_sfx(SFX_ILLEGAL);
        }
        if (key) draw_cursor();
        retro_gfx_present();
    }
}
