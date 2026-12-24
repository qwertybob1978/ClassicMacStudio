/* Switchboard: turn off the whole board by toggling cells and their neighbours. */
#include "retro_game.h"
#include "puzzle_level.h"

#define BOARD_SIZE 4

static unsigned int lights;

static void toggle(unsigned char x, unsigned char y)
{
    lights ^= 1u << (y * BOARD_SIZE + x);
}

static void move_at(unsigned char x, unsigned char y)
{
    toggle(x, y);
    if (x > 0) toggle(x - 1, y);
    if (x + 1 < BOARD_SIZE) toggle(x + 1, y);
    if (y > 0) toggle(x, y - 1);
    if (y + 1 < BOARD_SIZE) toggle(x, y + 1);
}

static void reset_board(void)
{
    unsigned char i;
    lights = 0;
    for (i = 0; i < BOARD_SIZE * BOARD_SIZE; ++i) {
        if (PUZZLE_SCRAMBLE & (1u << i)) {
            move_at(i % BOARD_SIZE, i / BOARD_SIZE);
        }
    }
}

static const unsigned char lit[8] = {0, 0x3c, 0x3c, 0x3c, 0x3c, 0x3c, 0x3c, 0};
static const unsigned char dark[8] = {0, 0, 0, 0x18, 0x18, 0, 0, 0};
static const unsigned char cursor[8] = {0xff, 0x81, 0x81, 0x81, 0x81, 0x81, 0x81, 0xff};

static void draw(unsigned char cursor_x, unsigned char cursor_y)
{
    unsigned char x, y;
    for (y = 0; y < BOARD_SIZE; ++y) {
        for (x = 0; x < BOARD_SIZE; ++x) {
            unsigned char on = (lights & (1u << (y * BOARD_SIZE + x))) != 0;
            unsigned char column = 2 + x * 3;
            retro_tile(column, 4 + y, on ? lit : dark, on ? '*' : '.');
            if (x == cursor_x && y == cursor_y)
                retro_sprite(column, 4 + y, cursor, on ? '*' : '.');
            retro_text(column - 1, 4 + y, x == cursor_x && y == cursor_y ? "[" : " ");
            retro_text(column + 1, 4 + y, x == cursor_x && y == cursor_y ? "]" : " ");
        }
    }
    retro_text(2, 9, lights ? "TURN OFF ALL LIGHTS" : "SOLVED! R TO REPLAY");
}

static void draw_screen(unsigned char x, unsigned char y)
{
    retro_clear();
    retro_text(2, 1, "SWITCHBOARD");
#if defined(__VIC20__)
    retro_text(2, 11, "WASD MOVE");
    retro_text(2, 13, "SPACE TOGGLE");
#else
    retro_text(2, 11, "WASD MOVE, SPACE TOGGLE");
#endif
    retro_text(2, 12, "R RESTART, Q QUIT");
    draw(x, y);
}

int main(void)
{
    unsigned char x = 0, y = 0;
    int key;
    if (!retro_open("Switchboard")) return 1;
    reset_board();
    draw_screen(x, y);
    for (;;) {
#if defined(__DOS__)
        {
            /* A click on a lamp moves the cursor there and toggles it (the lamps sit at column 2 + 3x, row 4 + y). */
            unsigned char cx, cy;
            if (retro_mouse_click(&cx, &cy) && cx >= 1 && cx < 1 + 3 * BOARD_SIZE && cy >= 4 && cy < 4 + BOARD_SIZE) {
                x = (unsigned char)((cx - 1) / 3);
                y = (unsigned char)(cy - 4);
                key = ' ';
            } else {
                key = retro_poll_key();
            }
        }
#else
        key = retro_poll_key();
#endif
        if (!key) {
            retro_wait_frame();
            continue;
        }
        switch (key) {
        case 'w': case 'W': if (y > 0) --y; break;
        case 's': case 'S': if (y + 1 < BOARD_SIZE) ++y; break;
        case 'a': case 'A': if (x > 0) --x; break;
        case 'd': case 'D': if (x + 1 < BOARD_SIZE) ++x; break;
        case ' ':
            if (lights) {
                move_at(x, y);
                if (!lights) retro_beep();
            }
            break;
        case 'r': case 'R': reset_board(); x = y = 0; break;
        case RETRO_REDRAW: draw_screen(x, y); continue;
        case 'q': case 'Q': case RETRO_QUIT: retro_close(); return 0;
        default: continue;
        }
        draw(x, y);
    }
}
