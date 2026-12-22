/* Self-contained exercise of retro_gfx.h: tile set, colours, text, lines, frames, moving sprites, key polling. */
#include <stdio.h>
#include <string.h>
#include "retro_gfx.h"
#include "retro_game.h"

static unsigned char tile_pixels[64];

static void set_tile(unsigned char id, const char *rows[8], const unsigned char *map)
{
    int x, y;
    for (y = 0; y < 8; ++y)
        for (x = 0; x < 8; ++x)
        {
            char c = rows[y][x];
            tile_pixels[y * 8 + x] = c == '.' ? RETRO_TRANSPARENT : map[c - '0'];
        }
    retro_gfx_define_tile(id, tile_pixels);
}

static void define_tiles(void)
{
    static const unsigned char brickmap[4] = { RETRO_ORANGE, RETRO_BROWN, RETRO_DARK_GREY, RETRO_LIGHT_GREY };
    static const char *brick[8] = { "00000010", "00000010", "00000010", "11111110", "00100000", "00100000", "00100000", "11111110" };
    static const unsigned char ballmap[4] = { RETRO_YELLOW, RETRO_WHITE, RETRO_ORANGE, RETRO_BLACK };
    static const char *ball[8] = { "..0000..", ".001100.", "00112000", "01100000", "00000000", "00000020", ".000020.", "..0000.." };
    static const unsigned char shipmap[4] = { RETRO_LIGHT_BLUE, RETRO_WHITE, RETRO_RED, RETRO_BLUE };
    static const char *s0[8] = { ".......0", "......00", ".....001", "....0011", "...00110", "..001100", ".0011000", "00110000" };
    static const char *s1[8] = { "0.......", "00......", "100.....", "1100....", "01100...", "001100..", "0001100.", "00001100" };
    static const char *s2[8] = { "00000000", "03333330", "33222233", ".333333.", "..3333..", "...22...", "...22...", "....3..." };
    static const char *s3[8] = { "00000000", "03333330", "33222233", ".333333.", "..3333..", "...22...", "...22...", "....3..." };
    static const unsigned char checker[4] = { RETRO_GREEN, RETRO_LIGHT_GREEN, 0, 0 };
    static const char *chk[8] = { "01010101", "10101010", "01010101", "10101010", "01010101", "10101010", "01010101", "10101010" };
    set_tile(1, brick, brickmap);
    set_tile(2, ball, ballmap);
    set_tile(3, s0, shipmap);
    set_tile(4, s1, shipmap);
    set_tile(5, s2, shipmap);
    set_tile(6, s3, shipmap);
    set_tile(7, chk, checker);
}

static void draw_background(void)
{
    int c, col, row;
    char text[40];
    retro_gfx_clear(RETRO_BLACK);
    for (row = 10; row < 24; ++row)
        for (col = 0; col < 32; ++col) retro_gfx_tile(col, row, (row == 10 || row == 23) ? 7 : 1);
    for (c = 0; c < 16; ++c)
    {
        retro_gfx_fill(8 + c * 15, 44, 14, 16, c);
        retro_gfx_frame(8 + c * 15, 44, 14, 16, RETRO_WHITE);
    }
    retro_gfx_line(0, 62, 255, 78, RETRO_YELLOW);
    retro_gfx_line(255, 62, 0, 78, RETRO_PINK);
    retro_gfx_text(1, 0, RETRO_WHITE, "RETRO GFX TEST 256x192");
    retro_gfx_text(1, 1, RETRO_YELLOW, "Tiles, text, lines, sprites");
    retro_gfx_text(1, 2, RETRO_LIGHT_GREEN, "ABCDEFGHIJKLMNOPQRSTUVWXYZ");
    retro_gfx_text(1, 3, RETRO_LIGHT_BLUE, "abcdefghijklmnopqrstuvwxyz 0123456789");
    retro_gfx_text(1, 11, RETRO_WHITE, "WASD/arrows move, Q quits");
    strcpy(text, "colours 0..15");
    retro_gfx_text(1, 12, RETRO_WHITE, text);
}

int main(void)
{
    RetroGfxInfo info;
    int frame = 0, x = 120, y = 130, key, running = 1, dx = 2, dy = 1, bx = 40, by = 120;
    char status[40];
    int last = 0;
#if defined(__DOS__)
    RetroGfxMouse mouse;
    int clicks = 0;
    char mouse_line[40];
#endif
    static const char hex[] = "0123456789ABCDEF";
    if (retro_gfx_open("Retro GFX Test") != 0) return 1;
    retro_gfx_get_info(&info);
    define_tiles();
    draw_background();
    while (running)
    {
        key = retro_gfx_poll_key();
#if defined(__DOS__)
        /* Mouse: a left click moves the big sprite to the pointer; the status line shows position, buttons, clicks.
         * retro_gfx_poll_key() hands a click out as ' ' (and consumes it), so both routes count. */
        if (retro_gfx_mouse(&mouse))
        {
            if (key == ' ') mouse.pressed |= 1;
            if ((mouse.pressed & 1) && mouse.inside) { x = mouse.x - 8; y = mouse.y - 8; ++clicks; }
            sprintf(mouse_line, "mouse %3d,%3d b%d c%d%c", mouse.x, mouse.y, mouse.buttons, clicks, mouse.inside ? ' ' : '*');
        }
        else strcpy(mouse_line, "no mouse");
        retro_gfx_fill(0, 40, 256, 8, RETRO_BLACK);
        retro_gfx_text(1, 5, RETRO_LIGHT_BLUE, mouse_line);
#endif
        if (key == RETRO_QUIT || key == 'q' || key == 'Q') running = 0;
        else if (key == 'a') x -= 4;
        else if (key == 'd') x += 4;
        else if (key == 'w') y -= 4;
        else if (key == 's') y += 4;
        else if (key == RETRO_REDRAW) draw_background();
        bx += dx; by += dy;
        if (bx < 0 || bx > 248) dx = -dx;
        if (by < 96 || by > 176) dy = -dy;
        strcpy(status, "scale N col 000 key 0x00");
        status[6] = (char)('0' + info.scale);
        status[12] = (char)('0' + info.colors / 100);
        status[13] = (char)('0' + info.colors / 10 % 10);
        status[14] = (char)('0' + info.colors % 10);
        if (key > 0 && key < 256) last = key;
        status[22] = hex[last >> 4]; status[23] = hex[last & 15];
        retro_gfx_fill(0, 32, 256, 8, RETRO_BLACK);
        retro_gfx_text(1, 4, RETRO_WHITE, status);
        retro_gfx_sprite(0, bx, by, 2);
        retro_gfx_sprite_ex(1, x, y, 3, 2, 2);
        retro_gfx_sprite(2, 248 - bx, 168, 2);
        retro_gfx_sprite(3, frame % 270 - 8, 100, 2);   /* crosses both edges */
        retro_gfx_present();
        ++frame;
        if (frame == 1) retro_gfx_beep();
    }
    retro_gfx_close();
    return 0;
}
