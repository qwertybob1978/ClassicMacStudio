/* ss_term_cpc.c - terminal layer for the Amstrad CPC: mode 1 (40 x 25) through the firmware jump blocks. */
#include <string.h>
#include "ss_term.h"

/* AMSDOS through the cassette jump block; the file handle is 0 for the file being read and 1 for the one written. */
unsigned char ss_cas_buffer[2048];
const char *ss_cas_name;
unsigned char ss_cas_length;
unsigned char ss_cas_byte;

static int cas_quiet(void) __naked
{
#asm
    EXTERN firmware
    ld   a,255
    call firmware
    defw $BC6B          ; CAS NOISY: no messages on the screen
    ret
#endasm
}

static int cas_in_open(void) __naked
{
#asm
    EXTERN firmware
    ld   a,(_ss_cas_length)
    ld   b,a
    ld   hl,(_ss_cas_name)
    ld   de,_ss_cas_buffer
    call firmware
    defw $BC77          ; CAS IN OPEN: carry when the file was found
    ld   hl,0
    ret  c
    dec  hl
    ret
#endasm
}

static int cas_out_open(void) __naked
{
#asm
    EXTERN firmware
    ld   a,(_ss_cas_length)
    ld   b,a
    ld   hl,(_ss_cas_name)
    ld   de,_ss_cas_buffer
    call firmware
    defw $BC8C          ; CAS OUT OPEN
    ld   hl,1
    ret  c
    ld   hl,-1
    ret
#endasm
}

/* The next byte, or -1 at the end of the file. */
static int cas_in_char(void) __naked
{
#asm
    EXTERN firmware
    call firmware
    defw $BC80          ; CAS IN CHAR: carry and A, or no carry at the end
    ld   h,0
    ld   l,a
    ret  c
    ld   hl,-1
    ret
#endasm
}

static int cas_out_char(void) __naked
{
#asm
    EXTERN firmware
    ld   a,(_ss_cas_byte)
    call firmware
    defw $BC95          ; CAS OUT CHAR
    ld   hl,0
    ret  c
    dec  hl
    ret
#endasm
}

static int cas_in_close(void) __naked
{
#asm
    EXTERN firmware
    call firmware
    defw $BC7A          ; CAS IN CLOSE
    ld   hl,0
    ret  c
    dec  hl
    ret
#endasm
}

static int cas_out_close(void) __naked
{
#asm
    EXTERN firmware
    call firmware
    defw $BC8F          ; CAS OUT CLOSE: the file gets its name now
    ld   hl,0
    ret  c
    dec  hl
    ret
#endasm
}

int ss_cpc_open(const char *name, int write)
{
    cas_quiet();
    ss_cas_name = name;
    ss_cas_length = (unsigned char)strlen(name);
    return write ? cas_out_open() : cas_in_open();
}

int ss_cpc_read(char *data, int size)
{
    int count = 0, byte;
    while (count < size) {
        byte = cas_in_char();
        if (byte == -1 || byte == 0x1a) break;      /* 0x1A pads an ASCII file */
        data[count++] = (char)byte;
    }
    return count;
}

int ss_cpc_write(const char *data, int size)
{
    int count;
    for (count = 0; count < size; ++count) {
        ss_cas_byte = (unsigned char)data[count];
        if (cas_out_char() != 0) break;
    }
    return count;
}

int ss_cpc_close(int write)
{
    return write ? cas_out_close() : cas_in_close();
}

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

static int wait_key(void) __naked
{
#asm
    EXTERN firmware
    call firmware
    defw $BB06          ; KM WAIT CHAR
    ld   h,0
    ld   l,a
    ret
#endasm
}

void term_init(void)
{
    vdu(4);             /* MODE 1 */
    vdu(1);
    vdu(12);
}

void term_done(void)
{
    vdu(12);
}

int term_width(void)
{
    return 40;
}

int term_height(void)
{
    return 25;
}

void term_clear(void)
{
    vdu(12);
}

void term_at(int x, int y, const char *text, int inverse)
{
    if (inverse) vdu(24);       /* swaps pen and paper */
    vdu(31);
    vdu((unsigned char)(x + 1));
    vdu((unsigned char)(y + 1));
    /* A character in the last cell of the screen would scroll it. */
    while (*text && !(y == 24 && x >= 39)) {
        vdu((unsigned char)*text++);
        ++x;
    }
    if (inverse) vdu(24);
}

int term_key(void)
{
    int key;
#ifdef SS_DEMO
    /* Test builds only: scripted keystrokes (term key codes) are returned before the real keyboard is read. */
#include "ss_demo.h"
    static const char *demo = SS_DEMO_KEYS;
    if (*demo != 0) { return (unsigned char)*demo++; }
#endif
    key = wait_key();
    switch (key) {
    case 0xf0: return K_UP;
    case 0xf1: return K_DOWN;
    case 0xf2: return K_LEFT;
    case 0xf3: return K_RIGHT;
    case 127: return K_BS;
    case 0xfc: return K_ESC;
    case 0x05: return K_UP;             /* WordStar diamond: ^E ^X ^D */
    case 0x18: return K_DOWN;
    case 0x04: return K_RIGHT;
    default: return key;
    }
}

const char *term_name(void)
{
    return "AMSTRAD CPC";
}
