/* Depot Shift: original warehouse puzzles with one-crate pushes. */
#include <stdio.h>
#include "depot_engine.h"

static const char *notice;

#if defined(__VIC20__)
#define NOTICE_PUSH "PUSH THE BOXES HOME" /* 22 columns */
#else
#define NOTICE_PUSH "PUSH EACH CRATE ONTO A GOAL"
#endif

#if RETRO_GRAPHICS
#include "game_sound.h"
#include "depot_gfx.h"
#else
#include "retro_game.h"
#define retro_sfx(id) ((void)0)
#define retro_music(on) ((void)0)

static const unsigned char artwork[][8] = {
    {0, 0, 0, 0, 0, 0, 0, 0},
    {0xff, 0x11, 0x11, 0xff, 0x44, 0x44, 0xff, 0},
    {0, 0, 0x18, 0x18, 0x7e, 0x18, 0x18, 0},
    {0, 0x7e, 0x62, 0x52, 0x4a, 0x46, 0x7e, 0},
    {0, 0x7e, 0x42, 0x5a, 0x5a, 0x42, 0x7e, 0}
};
static const char glyphs[] = " #.$*";
static const unsigned char worker[8] = {0, 0x18, 0x18, 0x7e, 0x18, 0x24, 0x42, 0};
static unsigned char drawn[DEPOT_CELLS];
static char screen[16][39];

static void line_at(unsigned char row, const char *text)
{
    char line[39];
    unsigned char n = 0, old = (unsigned char)strlen(screen[row]);
    while (*text && n < 38) line[n++] = *text++;
    line[n] = 0;
    if (strcmp(screen[row], line) == 0) return;
    memcpy(screen[row], line, n + 1);
    while (n < old) line[n++] = ' ';
    line[n] = 0;
    retro_text(1, row, line);
}

static void clear_screen(void)
{
    retro_clear();
    memset(drawn, DEPOT_NONE, sizeof drawn);
    memset(screen, 0, sizeof screen);
}

static void draw_board(void)
{
    unsigned char cell, tile, signature, x, y;
    for (cell = 0; cell < DEPOT_CELLS; ++cell) {
        tile = board[cell] == DEPOT_WALL ? 1 :
               board[cell] == (DEPOT_CRATE | DEPOT_GOAL) ? 4 :
               board[cell] == DEPOT_CRATE ? 3 : board[cell] == DEPOT_GOAL ? 2 : 0;
        signature = tile + (cell == player ? 8 : 0);
        if (drawn[cell] == signature) continue;
        drawn[cell] = signature;
        x = 2 + 2 * (cell % DEPOT_WIDTH);
        y = 4 + cell / DEPOT_WIDTH;
        retro_tile(x, y, artwork[tile], glyphs[tile]);
        if (cell == player) retro_sprite(x, y, worker, '@');
    }
}

static void draw(void)
{
    char text[80];
    line_at(0, "DEPOT SHIFT");
    sprintf(text, "%u/%u %s", (unsigned)level_index + 1, (unsigned)LEVELS_COUNT, levels[level_index].name);
    line_at(1, text);
    sprintf(text, "MOVES %lu  PUSHES %lu", moves, pushes);
    line_at(2, text);
    draw_board();
#if defined(__VIC20__)
    line_at(12, "WASD MOVE  U UNDO");
    line_at(13, "R RESET    Q QUIT");
    line_at(14, "@ YOU $ BOX . GOAL");
    line_at(15, solved() ? (level_index + 1 == LEVELS_COUNT ? "ALL LEVELS CLEAR!" : "CLEAR! N FOR NEXT") : notice);
#else
    line_at(12, "WASD MOVE U UNDO R RESET Q QUIT");
#if defined(__SORCERER__)
    /* The board uses programmable characters, so the legend shows those shapes. */
    line_at(13, "  WORKER    CRATE    GOAL    DONE");
    retro_tile(1, 13, artwork[0], '@');
    retro_tile(11, 13, artwork[3], '$');
    retro_tile(20, 13, artwork[2], '.');
    retro_tile(28, 13, artwork[4], '*');
#else
    line_at(13, "@ WORKER  $ CRATE  . GOAL  * DONE");
#endif
    line_at(15, solved() ? (level_index + 1 == LEVELS_COUNT ? "ALL LEVELS CLEAR!" : "LEVEL CLEAR! N FOR NEXT LEVEL") : notice);
#endif
}
#endif

static int show_level(unsigned char index)
{
    if (!load_level(index)) {
        clear_screen();
        line_at(1, "INVALID LEVEL DATA. Q QUITS.");
        while (1) {
            int key = retro_poll_key();
            if (key == 'q' || key == 'Q' || key == RETRO_QUIT) return 0;
            retro_wait_frame();
        }
    }
    clear_screen();
    notice = NOTICE_PUSH;
    return 1;
}

int main(void)
{
    int key, moved, running;
    unsigned long before;
    if (!retro_open("Depot Shift")) return 1;
    retro_music(1);
    running = show_level(0);
    if (running) draw();
    while (running) {
        key = retro_poll_key();
        if (!key) { retro_wait_frame(); continue; }
        moved = 0;
        before = pushes;
        switch (key) {
        case 'w': case 'W': moved = move_worker(0, -1); break;
        case 's': case 'S': moved = move_worker(0, 1); break;
        case 'a': case 'A': moved = move_worker(-1, 0); break;
        case 'd': case 'D': moved = move_worker(1, 0); break;
        case 'u': case 'U':
            if (undo_move()) { notice = "MOVE UNDONE"; retro_sfx(SFX_UNDO); }
            else notice = "NO MOVES TO UNDO";
            break;
        case 'r': case 'R': running = show_level(level_index); retro_sfx(SFX_RESET); break;
        case 'n': case 'N':
            if (solved() && level_index + 1 < LEVELS_COUNT) running = show_level(level_index + 1);
            else notice = "COMPLETE THIS LEVEL FIRST";
            break;
        case RETRO_REDRAW: clear_screen(); break;
        case 'q': case 'Q': case RETRO_QUIT: running = 0; break;
        default: continue;
        }
        if (moved) {
            notice = NOTICE_PUSH;
            if (solved()) {
                retro_sfx(SFX_JINGLE_LEVEL_CLEAR);
#if !RETRO_GRAPHICS
                retro_beep();
#endif
            } else if (pushes != before) retro_sfx(SFX_PUSH);
        }
        if (running) draw();
    }
    retro_close();
    return 0;
}

