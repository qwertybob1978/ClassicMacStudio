/* zx_tape.c - see zx_tape.h. */
#include <string.h>
#include "zx_tape.h"

static unsigned char header[17];
static unsigned char *block_start;
static unsigned int block_length;
static unsigned char block_flag;
static unsigned char block_ok;

/*
 * The SA-BYTES (0x04C2) and LD-BYTES (0x0556) routines of the ROM push the address of SA/LD-RET, which ends in a BASIC report when
 * BREAK is held. Both routines are entered just after that push with our own return address instead, so BREAK only
 * cancels the transfer.
 */
static void rom_save(void)
{
#asm
    push ix
    ld ix,(_block_start)
    ld de,(_block_length)
    ld a,(_block_flag)
    ld hl,zx_save_done
    push hl
    jp 0x04C6
zx_save_done:
    ld a,7
    out (254),a
    ei
    pop ix
#endasm
}

/* LD-BYTES: the byte 0x08 is the instruction that swaps AF with its shadow. */
static void rom_load(void)
{
#asm
    push ix
    ld ix,(_block_start)
    ld de,(_block_length)
    ld a,(_block_flag)
    scf
    inc d
    defb 0x08
    dec d
    di
    ld a,0x0f
    out (254),a
    ld hl,zx_load_done
    push hl
    jp 0x0562
zx_load_done:
    ld a,0
    jr nc,zx_load_failed
    inc a
zx_load_failed:
    ld (_block_ok),a
    ld a,7
    out (254),a
    ei
    pop ix
#endasm
}

static void save_block(unsigned char flag, const void *data, unsigned int length)
{
    block_flag = flag;
    block_start = (unsigned char *)data;
    block_length = length;
    rom_save();
}

static unsigned char load_block(unsigned char flag, void *data, unsigned int length)
{
    block_flag = flag;
    block_start = (unsigned char *)data;
    block_length = length;
    rom_load();
    return block_ok;
}

static void pad_name(unsigned char *out, const char *name)
{
    unsigned char i;
    for (i = 0; i < 10; ++i) {
        out[i] = *name ? (unsigned char)*name++ : ' ';
    }
}

static void pause_frames(unsigned char frames)
{
    while (frames--) {
#asm
        ei
        halt
#endasm
    }
}

/* CAPS SHIFT and SPACE held. */
static unsigned char break_pressed(void)
{
#asm
    ld a,0xfe
    in a,(254)
    and 1
    jr nz,zx_no_break
    ld a,0x7f
    in a,(254)
    and 1
    jr nz,zx_no_break
    ld hl,1
    ret
zx_no_break:
    ld hl,0
#endasm
}

int zx_tape_save(const char *name, const void *data, unsigned int length)
{
    header[0] = 3;                                        /* a CODE block */
    pad_name(header + 1, name);
    header[11] = (unsigned char)(length & 255);
    header[12] = (unsigned char)(length >> 8);
    header[13] = (unsigned char)((unsigned int)data & 255);
    header[14] = (unsigned char)((unsigned int)data >> 8);
    header[15] = 0;
    header[16] = 0x80;
    save_block(0x00, header, 17);
    pause_frames(50);
    save_block(0xFF, data, length);
    return 0;
}

int zx_tape_load(const char *name, void *data, unsigned int capacity)
{
    unsigned char wanted[10];
    unsigned int length;
    unsigned char tries;
    pad_name(wanted, name);
    for (tries = 0; tries < 40; ++tries) {
        if (!load_block(0x00, header, 17)) {
            if (break_pressed()) {
                return -1;
            }
            continue;                                     /* a data block or a bad one: keep looking */
        }
        length = (unsigned int)header[11] | ((unsigned int)header[12] << 8);
        if (header[0] == 3 && (name[0] == 0 || memcmp(header + 1, wanted, 10) == 0)) {
            if (length > capacity || !load_block(0xFF, data, length)) {
                return -1;
            }
            return (int)length;
        }
    }
    return -1;
}
