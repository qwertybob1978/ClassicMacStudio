
#include "retro_input.h"
#include "retro_game.h"
#include <string.h>

#if RETRO_GRAPHICS
#include "retro_gfx.h"
#endif
#if defined(__C64__) || defined(__C128__) || defined(__APPLE2__) || defined(__APPLE2ENH__) || defined(__ATARI__)
#include <joystick.h>
#elif defined(__DOS__)
#include <conio.h>
#elif defined(__SPECTRUM__) || defined(SPECTRUM)
#include <stdlib.h>
#elif defined(__MSX__)
#include "retro_msx.h"
#elif defined(__NES__)
#include "retro_nes.h"
#elif defined(__SMS__)
#include "retro_sega.h"
#elif defined(__LYNX__)
#include <lynx.h>
#elif defined(__MEGADRIVE__)
#include "retro_md.h"
#endif

#define BIT(button) (1U << ((button) - 1))

static const RetroCfg *current;
static unsigned int actions[4];
static int last_key;
static unsigned char requested[5];
#if defined(__C64__) || defined(__C128__) || defined(__APPLE2__) || defined(__APPLE2ENH__) || defined(__ATARI__)
static unsigned char joystick_ready;
#endif

void retro_input_init(const RetroCfg *cfg)
{
    unsigned int i;
    current = cfg;
    memset(actions, 0, sizeof(actions));
    memset(requested, 0, sizeof(requested));
    for (i = 0; i < cfg->binding_count; ++i) requested[cfg->bindings[i].device] = 1;
#if defined(__C64__) || defined(__C128__) || defined(__APPLE2__) || defined(__APPLE2ENH__) || defined(__ATARI__)
    if (!joystick_ready && (requested[1] || requested[2] || requested[4]))
        joystick_ready = joy_install(joy_static_stddrv) == JOY_ERR_OK;
#endif
    last_key = 0;
}

#if defined(__DOS__)
static unsigned int directions(int x, int y, int low, int high)
{
    unsigned int bits = 0;
    if (y < low) bits |= BIT(RETRO_CFG_STICK_UP);
    if (y > high) bits |= BIT(RETRO_CFG_STICK_DOWN);
    if (x < low) bits |= BIT(RETRO_CFG_STICK_LEFT);
    if (x > high) bits |= BIT(RETRO_CFG_STICK_RIGHT);
    return bits;
}
#endif

static void devices(unsigned int bits[5])
{
#if defined(__C64__) || defined(__C128__) || defined(__ATARI__)
    unsigned char i, j;
    if (joystick_ready) {
        for (i = 1; i <= 2; ++i) if (requested[i]) {
            j = joy_read(i - 1);
            if (JOY_UP(j)) bits[i] |= BIT(5);
            if (JOY_DOWN(j)) bits[i] |= BIT(6);
            if (JOY_LEFT(j)) bits[i] |= BIT(7);
            if (JOY_RIGHT(j)) bits[i] |= BIT(8);
            if (JOY_BTN_1(j)) bits[i] |= BIT(1);
        }
    }
#elif defined(__AMIGA__) || defined(__amigaos__) || defined(AMIGA)
    unsigned int i, j, buttons;
    volatile unsigned short *joy = (volatile unsigned short *)0xDFF00A;
    volatile unsigned char *pra = (volatile unsigned char *)0xBFE001;
    volatile unsigned short *potgor = (volatile unsigned short *)0xDFF016;
    buttons = *pra;
    for (i = 1; i <= 2; ++i) if (requested[i]) {
        j = joy[i - 1];
        if (((j >> 1) ^ j) & 0x0100) bits[i] |= BIT(5);
        if (((j >> 1) ^ j) & 0x0001) bits[i] |= BIT(6);
        if (j & 0x0200) bits[i] |= BIT(7);
        if (j & 0x0002) bits[i] |= BIT(8);
        if (!(buttons & (0x20U << i))) bits[i] |= BIT(1);
        if (!(*potgor & (0x0100U << (4 * (i - 1))))) bits[i] |= BIT(2);
    }
    if (requested[3]) {
        if (!(buttons & 0x40)) bits[3] |= BIT(1);
        if (!(*potgor & 0x0400)) bits[3] |= BIT(2);
        if (!(*potgor & 0x0100)) bits[3] |= BIT(3);
    }
#elif defined(__DOS__)
    int samples[4], i, time, status;
#if RETRO_GRAPHICS
    RetroGfxMouse mouse;
    if (requested[3] && retro_gfx_mouse(&mouse)) bits[3] = mouse.buttons & 7;
#endif
    if (requested[1] || requested[2]) {
        memset(samples, 0, sizeof(samples));
        outp(0x201, 0xff);
        for (time = 1; time <= 255; ++time) {
            status = inp(0x201);
            for (i = 0; i < 4; ++i)
                if (samples[i] == 0 && !(status & (1 << i))) samples[i] = time;
            if (!(status & 15)) break;
        }
        status = inp(0x201);
        for (i = 1; i <= 2; ++i) if (requested[i]) {
            if (samples[2 * (i - 1)] && samples[2 * (i - 1) + 1])
                bits[i] = directions(samples[2 * (i - 1)], samples[2 * (i - 1) + 1], 20, 90);
            bits[i] |= ((unsigned int)~status >> (2 * i + 2)) & 3;
        }
    }
#elif defined(__atarist__)
    /* The ST reads one joystick (port 1) through the IKBD; it serves as joystick 1 and 2. */
    extern unsigned char retro_st_joystick(void);
    unsigned char j = retro_st_joystick();
    unsigned int i;
    for (i = 1; i <= 2; ++i) if (requested[i]) {
        if (j & 0x01) bits[i] |= BIT(5);
        if (j & 0x02) bits[i] |= BIT(6);
        if (j & 0x04) bits[i] |= BIT(7);
        if (j & 0x08) bits[i] |= BIT(8);
        if (j & 0x80) bits[i] |= BIT(1);
    }
#elif defined(__SPECTRUM__) || defined(SPECTRUM)
    /* Kempston joystick as joystick 1. */
    if (requested[1]) {
        unsigned char j = (unsigned char)inp(31);
        if (!(j & 0xE0)) {
            if (j & 8) bits[1] |= BIT(5);
            if (j & 4) bits[1] |= BIT(6);
            if (j & 2) bits[1] |= BIT(7);
            if (j & 1) bits[1] |= BIT(8);
            if (j & 16) bits[1] |= BIT(1);
        }
    }
#elif defined(__APPLE2__) || defined(__APPLE2ENH__)
    unsigned char j;
    if (requested[4] && joystick_ready) {
        j = joy_read(0);
        if (JOY_UP(j)) bits[4] |= BIT(5);
        if (JOY_DOWN(j)) bits[4] |= BIT(6);
        if (JOY_LEFT(j)) bits[4] |= BIT(7);
        if (JOY_RIGHT(j)) bits[4] |= BIT(8);
        if (JOY_BTN_1(j)) bits[4] |= BIT(1);
        if (JOY_BTN_2(j)) bits[4] |= BIT(2);
    }
#elif defined(__NES__)
    /* The first controller is joystick 1 and 2. */
    unsigned char i, pad = nes_pad();
    for (i = 1; i <= 2; ++i) if (requested[i]) {
        if (pad & NES_UP) bits[i] |= BIT(5);
        if (pad & NES_DOWN) bits[i] |= BIT(6);
        if (pad & NES_LEFT) bits[i] |= BIT(7);
        if (pad & NES_RIGHT) bits[i] |= BIT(8);
        if (pad & NES_A) bits[i] |= BIT(1);
        if (pad & NES_B) bits[i] |= BIT(2);
    }
#elif defined(__SMS__)
    /* The first pad is joystick 1 and 2. */
    unsigned char i, pad = sega_pad();
    for (i = 1; i <= 2; ++i) if (requested[i]) {
        if (pad & SEGA_UP) bits[i] |= BIT(5);
        if (pad & SEGA_DOWN) bits[i] |= BIT(6);
        if (pad & SEGA_LEFT) bits[i] |= BIT(7);
        if (pad & SEGA_RIGHT) bits[i] |= BIT(8);
        if (pad & SEGA_1) bits[i] |= BIT(1);
        if (pad & SEGA_2) bits[i] |= BIT(2);
    }
#elif defined(__LYNX__)
    /* The direction pad and buttons A and B are joystick 1 and 2. */
    unsigned char i, pad = SUZY.joystick;
    for (i = 1; i <= 2; ++i) if (requested[i]) {
        if (pad & JOYPAD_UP) bits[i] |= BIT(5);
        if (pad & JOYPAD_DOWN) bits[i] |= BIT(6);
        if (pad & JOYPAD_LEFT) bits[i] |= BIT(7);
        if (pad & JOYPAD_RIGHT) bits[i] |= BIT(8);
        if (pad & BUTTON_OUTER) bits[i] |= BIT(1);
        if (pad & BUTTON_INNER) bits[i] |= BIT(2);
    }
#elif defined(__MEGADRIVE__)
    /* The first controller is joystick 1 and 2. */
    unsigned char i, pad = md_pad();
    for (i = 1; i <= 2; ++i) if (requested[i]) {
        if (pad & MD_UP) bits[i] |= BIT(5);
        if (pad & MD_DOWN) bits[i] |= BIT(6);
        if (pad & MD_LEFT) bits[i] |= BIT(7);
        if (pad & MD_RIGHT) bits[i] |= BIT(8);
        if (pad & MD_A) bits[i] |= BIT(1);
        if (pad & MD_B) bits[i] |= BIT(2);
    }
#elif defined(__MSX__)
    unsigned char i, j;
    for (i = 1; i <= 2; ++i) if (requested[i]) {
        j = msx_joystick((unsigned char)(i - 1));
        if (j & 1) bits[i] |= BIT(5);
        if (j & 2) bits[i] |= BIT(6);
        if (j & 4) bits[i] |= BIT(7);
        if (j & 8) bits[i] |= BIT(8);
        if (j & 16) bits[i] |= BIT(1);
        if (j & 32) bits[i] |= BIT(2);
    }
#else
    (void)bits;
#endif
}

static int read_key(void)
{
    int key;
#if RETRO_GRAPHICS
#ifdef RETRO_GFX_PHYSICAL_KEYS
    key = retro_gfx_input_key();
#else
    key = retro_gfx_poll_key();
#endif
#else
    key = retro_poll_key();
#if defined(__C64__) || defined(__C128__)
    if (key == 0x91) return RETRO_CFG_UP;
    if (key == 0x11) return RETRO_CFG_DOWN;
    if (key == 0x9d) return RETRO_CFG_LEFT;
    if (key == 0x1d) return RETRO_CFG_RIGHT;
    if (key == 3) return RETRO_QUIT;
#elif defined(__ATARI__)
    if (key == 28) return RETRO_CFG_UP;
    if (key == 29) return RETRO_CFG_DOWN;
    if (key == 30) return RETRO_CFG_LEFT;
    if (key == 31) return RETRO_CFG_RIGHT;
#elif defined(__APPLE2__) || defined(__APPLE2ENH__)
    if (key == 0x0b) return RETRO_CFG_UP;
    if (key == 0x0a) return RETRO_CFG_DOWN;
    if (key == 0x08) return RETRO_CFG_LEFT;
    if (key == 0x15) return RETRO_CFG_RIGHT;
#elif defined(__CPM)
    if (key == 0x0b) return RETRO_CFG_UP;
    if (key == 0x0a) return RETRO_CFG_DOWN;
    if (key == 0x08) return RETRO_CFG_LEFT;
    if (key == 0x0c) return RETRO_CFG_RIGHT;
#endif
#endif
    if (key >= 'a' && key <= 'z') return key - 'a' + 65;
    if (key >= 'A' && key <= 'Z') return key - 'A' + 65;
    return key;
}

void retro_input_poll(void)
{
    unsigned int i, active[5];
    const RetroCfgBinding *binding;
    memset(actions, 0, sizeof(actions));
    memset(active, 0, sizeof(active));
    last_key = read_key();
    if (!current) return;
    devices(active);
    for (i = 0; i < current->binding_count; ++i) {
        binding = &current->bindings[i];
        if (binding->device ? (active[binding->device] & BIT(binding->code)) != 0 : binding->code == last_key)
            actions[binding->player - 1] |= 1U << binding->action;
    }
}

unsigned int retro_input_actions(unsigned char player)
{
    return player >= 1 && player <= 4 ? actions[player - 1] : 0;
}

int retro_input_quit(void) { return last_key == 27 || last_key == RETRO_QUIT; }
int retro_input_pause(void) { return last_key == 80; }
int retro_input_key(void) { return last_key; }
