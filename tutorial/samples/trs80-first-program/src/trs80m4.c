/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 */

/* trs80m4.c - the Model 4 native mode runtime declared in trs80m4.h. */
#include "trs80m4.h"

__sfr __at 0x84 m4_port84;               /* memory map 2, 80 columns, inverse, video page */
__sfr __at 0x88 m4_port_crtc_register;
__sfr __at 0x89 m4_port_crtc_value;
__sfr __at 0x90 m4_port90;               /* speaker */
__sfr __at 0xE0 m4_port_irq;             /* interrupt mask (write) and latch (read, active low) */
__sfr __at 0xE4 m4_port_nmi;
__sfr __at 0xEC m4_port_mode;            /* clock speed, wide characters; reading acknowledges the clock tick */

#define VIDEO ((unsigned char *)0xF800)  /* memory map 2 */
#define KEYS  ((volatile unsigned char *)0xF400)
/* Row 7 holds the shift keys. Read it by address: sccz80 turns KEYS[0x80] into the constant 0. */
#define SHIFT_ROW (*(volatile unsigned char *)0xF480)

static unsigned char columns = 80, inverse, cursor_x, cursor_y;
static unsigned char seen[8];
static unsigned char ready;
static volatile unsigned char ticks;                          /* counts clock interrupts */
static volatile unsigned char queue[64], queue_in, queue_out;  /* keys typed while the program was busy */

static void set_modes(void)
{
    m4_port84 = (unsigned char)(inverse ? 0x8E : 0x86);
    m4_port_mode = (unsigned char)(columns == 40 ? 0x54 : 0x50);
}

void m4_init(unsigned char count)
{
#asm
    di
#endasm
    columns = count == 40 ? 40 : 80;
    m4_port_nmi = 0;
    set_modes();
    /* The 60 Hz clock is the only interrupt: it reads the keyboard (RAM is at 0x38 in memory map 2). */
#asm
    ld   a,$C3
    ld   ($0038),a
    ld   hl,m4_interrupt
    ld   ($0039),hl
#endasm
    m4_port_irq = 0x04;
    /* Show the video memory from its first byte. */
    m4_port_crtc_register = 12;
    m4_port_crtc_value = 0;
    m4_port_crtc_register = 13;
    m4_port_crtc_value = 0;
    ready = 1;
    m4_clear();
#asm
    im   1
    ei
#endasm
}

unsigned char m4_columns(void)
{
    return columns;
}

static unsigned char *cell(unsigned char x, unsigned char y)
{
    if (!ready) m4_init(80);
    return VIDEO + (unsigned int)y * 80 + (columns == 40 ? (unsigned int)x * 2 : x);
}

void m4_clear(void)
{
    unsigned int i;
    if (!ready) m4_init(80);
    for (i = 0; i < 1920; ++i) VIDEO[i] = ' ';
    cursor_x = cursor_y = 0;
}

void m4_put(unsigned char x, unsigned char y, unsigned char code)
{
    if (x < columns && y < 24) *cell(x, y) = code;
}

void m4_text(unsigned char x, unsigned char y, const char *text, unsigned char inverted)
{
    while (*text && x < columns) {
        m4_put(x++, y, (unsigned char)(inverted ? (*text | 0x80) : *text));
        ++text;
    }
}

static void line_feed(void)
{
    unsigned int i;
    cursor_x = 0;
    if (cursor_y < 23) {
        ++cursor_y;
        return;
    }
    for (i = 0; i < 1840; ++i) VIDEO[i] = VIDEO[i + 80];
    for (; i < 1920; ++i) VIDEO[i] = ' ';
}

void m4_putc(char c)
{
    if (c == 12) { m4_clear(); return; }
    if (c == '\n' || c == '\r') { line_feed(); return; }
    if (!ready) m4_init(80);
    if (cursor_x >= columns) line_feed();
    m4_put(cursor_x++, cursor_y, (unsigned char)c);
}

/* stdio's console output (putchar, puts, printf). */
#asm
    SECTION code_clib
    PUBLIC  fputc_cons_native
    EXTERN  _m4_putc
fputc_cons_native:
    ld      hl,2
    add     hl,sp
    ld      l,(hl)
    ld      h,0
    push    hl
    call    _m4_putc
    pop     bc
    ret
#endasm

void m4_inverse_mode(unsigned char on)
{
    inverse = on != 0;
    set_modes();
}

void m4_plot(unsigned char x, unsigned char y, unsigned char on)
{
    unsigned char *at, bit, code;
    if (x >= columns * 2 || y >= 72) return;
    at = cell((unsigned char)(x >> 1), (unsigned char)(y / 3));
    bit = (unsigned char)(1 << ((y % 3) * 2 + (x & 1)));
    code = *at;
    if (code < 128 || code > 191) code = 128;
    *at = (unsigned char)(on ? (code | bit) : (code & (unsigned char)~bit));
}

/* The keyboard matrix: eight rows of eight keys. */
static const char plain[] = "@ABCDEFGHIJKLMNOPQRSTUVWXYZ\0\0\0\0\0" "0123456789:;,-./";
static const char shifted[] = "`abcdefghijklmnopqrstuvwxyz\0\0\0\0\0" "0!\"#$%&'()*+<=>?";
static const unsigned char special[] = { M4_KEY_ENTER, M4_KEY_CLEAR, M4_KEY_BREAK, M4_KEY_UP, M4_KEY_DOWN,
                                         M4_KEY_LEFT, M4_KEY_RIGHT, ' ' };

/* Called by the clock interrupt: queues every key that went down since the last tick. */
void m4_clock(void)
{
    unsigned char row, bits, fresh, bit, shift, code, next;
    ++ticks;
    for (row = 0; row < 7; ++row) {
        bits = KEYS[1 << row];
        fresh = (unsigned char)(bits & ~seen[row]);
        seen[row] = bits;
        if (!fresh) continue;
        shift = (unsigned char)(SHIFT_ROW & 0x03);
        for (bit = 0; bit < 8; ++bit) {
            if (!(fresh & (1 << bit))) continue;
            if (row == 6) code = bit == 5 && shift ? M4_KEY_BACK : special[bit];
            else code = (unsigned char)(shift ? shifted[row * 8 + bit] : plain[row * 8 + bit]);
            next = (unsigned char)((queue_in + 1) & 63);
            if (code && next != queue_out) {
                queue[queue_in] = code;
                queue_in = next;
            }
        }
    }
}

#asm
m4_interrupt:
    push af
    push bc
    push de
    push hl
    push ix
    push iy
    call _m4_clock
    in   a,($EC)            ; acknowledge the tick
    pop  iy
    pop  ix
    pop  hl
    pop  de
    pop  bc
    pop  af
    ei
    reti
#endasm

int m4_key(void)
{
    unsigned char code;
    if (!ready) m4_init(80);
    if (queue_in == queue_out) return 0;
    code = queue[queue_out];
    queue_out = (unsigned char)((queue_out + 1) & 63);
    return code;
}

int m4_wait_key(void)
{
    int key;
    while ((key = m4_key()) == 0) m4_wait_tick();
    return key;
}

void m4_wait_tick(void)
{
    unsigned char now;
    unsigned int limit = 20000;                  /* never hang when there is no clock */
    if (!ready) m4_init(80);
    now = ticks;
    while (ticks == now && --limit) {
    }
}

void m4_sound(unsigned char half_period, unsigned int cycles)
{
    volatile unsigned char wait;
    while (cycles--) {
        m4_port90 = 1;
        for (wait = half_period; wait; --wait) {
        }
        m4_port90 = 0;
        for (wait = half_period; wait; --wait) {
        }
    }
}
