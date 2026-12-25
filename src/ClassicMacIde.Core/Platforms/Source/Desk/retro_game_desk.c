/* retro_game.h in a desktop window: the windowed editions of the character games (GEM and RISC OS), on desk.h.
 * The 40 x 16 grid of 8 x 8 cells is a 320 x 128 canvas, black on white. */
#include <string.h>
#include "retro_game.h"
#include "desk.h"

static unsigned char canvas[128][320];
static int opened, quitting;
/* Paper, ink and a plain grey for what the desktop draws with its other colours. */
static const unsigned char palette[16][3] = { {255, 255, 255}, {0, 0, 0}, {170, 170, 170}, {170, 170, 170}, {170, 170, 170}, {170, 170, 170}, {170, 170, 170}, {170, 170, 170}, {170, 170, 170}, {170, 170, 170}, {170, 170, 170}, {170, 170, 170}, {170, 170, 170}, {170, 170, 170}, {170, 170, 170}, {170, 170, 170} };

static const desk_item game_items[] = {
    { "Action      Space", ' ' }, { "Use             E", 'e' }, { "Confirm    Return", 13 }, { "-", 0 },
    { "Quit", RETRO_QUIT }, { 0, 0 }
};
static const desk_menu menus[] = { { "Game", game_items }, { 0, 0 } };

static void retro_pixel(unsigned short x, unsigned short y, int on)
{
    if (x < 320 && y < 128 && canvas[y][x] != (on != 0)) {
        canvas[y][x] = (unsigned char)(on != 0);
        desk_canvas_dirty(x, y, 1, 1);
    }
}

#include "retro_bitmap.h"
#include "riscos_font.h"                         /* the 8 x 8 font, also used on the ST */

int retro_open(const char *title)
{
    memset(canvas, 0, sizeof canvas);
    desk_canvas(&canvas[0][0], 320, 128, palette);
    if (desk_open(title ? title : "Game", menus, 0, 0, 0)) return 0;
    opened = 1;
    quitting = 0;
    desk_canvas_dirty(0, 0, 320, 128);
    desk_canvas_present();
    return 1;
}

void retro_close(void)
{
    if (opened) desk_close();
    opened = 0;
}

void retro_clear(void)
{
    memset(canvas, 0, sizeof canvas);
    desk_canvas_dirty(0, 0, 320, 128);
}

void retro_text(unsigned char x, unsigned char y, const char *text)
{
    unsigned char row, column, glyph;
    if (y >= 16) return;
    for (; *text && x < 40; ++text, ++x) {
        glyph = (unsigned char)*text;
        if (glyph < 32 || glyph > 126) glyph = '?';
        for (row = 0; row < 8; ++row)
            for (column = 0; column < 8; ++column)
                retro_pixel((unsigned short)(x * 8 + column), (unsigned short)(y * 8 + row),
                            riscos_font[glyph - 32][row] & (0x80 >> column));
    }
}

void retro_wait_frame(void)
{
    desk_canvas_present();
    desk_frame();
}

void retro_beep(void)
{
    int i;
    desk_tone(1, 72, 0);
    for (i = 0; i < 6; ++i) desk_frame();
    desk_tone(1, 0, 0);
}

int retro_poll_key(void)
{
    static const int arrows[4] = { 'w', 's', 'a', 'd' };
    desk_event e;
    if (quitting) return RETRO_QUIT;
    desk_canvas_present();
    switch (desk_wait(&e, 20)) {
    case DESK_KEY:
        if (e.key >= DESK_K_UP && e.key <= DESK_K_RIGHT) return arrows[e.key - DESK_K_UP];
        if (e.key == DESK_K_ESC) { quitting = 1; return RETRO_QUIT; }
        if (e.key == DESK_K_DELETE) return 8;
        return e.key < 128 ? e.key : 0;
    case DESK_CLICK:
        return e.shift ? 'e' : ' ';
    case DESK_MENU:
        if (e.id == RETRO_QUIT) quitting = 1;
        return e.id;
    case DESK_QUIT:
        quitting = 1;
        return RETRO_QUIT;
    default:
        return 0;
    }
}

#ifdef __atarist__
unsigned char retro_st_joystick(void) { return 0; }          /* the desktop owns the mouse and joystick ports */
#endif
