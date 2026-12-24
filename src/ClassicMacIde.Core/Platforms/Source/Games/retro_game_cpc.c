/* Text backend for the Amstrad CPC: mode 1 (40 x 25) through the firmware jump blocks. */
#include "retro_game.h"

static void vdu(unsigned char value) __naked
{
    (void)value;
#asm
    EXTERN firmware
    ld   hl,2
    add  hl,sp
    ld   a,(hl)
    call firmware
    defw $BB5A          ; TXT OUTPUT
    ret
#endasm
}

/* The waiting key, or 0 when there is none. */
static int read_key(void) __naked
{
#asm
    EXTERN firmware
    call firmware
    defw $BB09          ; KM READ CHAR
    ld   h,0
    ld   l,a
    ret  c
    ld   l,h
    ret
#endasm
}

static void flyback(void) __naked
{
#asm
    EXTERN firmware
    call firmware
    defw $BD19          ; MC WAIT FLYBACK
    ret
#endasm
}

void retro_clear(void)
{
    vdu(12);
}

void retro_text(unsigned char x, unsigned char y, const char *text)
{
    vdu(31);                    /* LOCATE, columns and rows from 1 */
    vdu((unsigned char)(x + 1));
    vdu((unsigned char)(y + 1));
    while (*text) {
        vdu((unsigned char)*text++);
    }
}

int retro_poll_key(void)
{
    return read_key();
}

int retro_open(const char *title)
{
    (void)title;
    vdu(4);                     /* MODE 1 */
    vdu(1);
    vdu(12);
    return 1;
}

void retro_close(void)
{
    retro_clear();
}

void retro_wait_frame(void)
{
    flyback();
}

void retro_beep(void)
{
    vdu(7);
}

#include "retro_text_cells.h"
