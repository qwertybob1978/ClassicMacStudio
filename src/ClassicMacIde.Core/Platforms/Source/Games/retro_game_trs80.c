/*
 * Text backend for the TRS-80 Model 4 and 4P: the 40 x 16 game grid on the 40-column wide-character screen. Drawing
 * goes to a copy of the grid that reaches the screen when the game waits or reads a key, so clearing and redrawing
 * each frame does not flicker.
 */
#include <string.h>
#include "retro_game.h"
#include "trs80m4.h"

#define TOP 4                               /* centres the 16 rows on the 24-row screen */

/* The arrow codes of retro_input.h, which only the games with input options carry. */
#define ARROW_UP 272

static char screen[16 * 40];
static unsigned char changed;

static void present(void)
{
    unsigned char *video = (unsigned char *)0xF800 + TOP * 80;
    const char *from = screen;
    unsigned int i;
    if (!changed) return;
    changed = 0;
    for (i = 0; i < 16 * 40; ++i) {
        if (*video != (unsigned char)*from) *video = (unsigned char)*from;
        video += 2;                         /* wide characters show every other byte */
        ++from;
    }
}

void retro_clear(void)
{
    memset(screen, ' ', sizeof(screen));
    changed = 1;
}

void retro_text(unsigned char x, unsigned char y, const char *text)
{
    char *to;
    if (y >= 16) return;
    to = screen + y * 40 + x;
    while (*text && x < 40) {
        *to++ = *text++;
        ++x;
    }
    changed = 1;
}

int retro_poll_key(void)
{
    int key;
    present();
    key = m4_key();
    switch (key) {
    case M4_KEY_UP: return ARROW_UP;
    case M4_KEY_DOWN: return ARROW_UP + 1;
    case M4_KEY_LEFT: return ARROW_UP + 2;
    case M4_KEY_RIGHT: return ARROW_UP + 3;
    case M4_KEY_BACK: return 8;
    case M4_KEY_BREAK: return 27;
    default: return key;
    }
}

int retro_open(const char *title)
{
    (void)title;
    m4_init(40);
    retro_clear();
    return 1;
}

void retro_close(void)
{
    retro_clear();
    retro_text(7, 7, "PRESS RESET TO PLAY AGAIN");
    present();
}

void retro_wait_frame(void)
{
    present();
    m4_wait_tick();
}

void retro_beep(void)
{
    present();
    m4_sound(60, 60);
}

#include "retro_text_cells.h"
