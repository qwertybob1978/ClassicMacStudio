/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 */

/* trs80m4_disk.c - sectors of the disk in drive 0 through the floppy controller (double density, one side). */
#include "trs80m4.h"

static unsigned char disk_track, disk_sector;
static unsigned char *disk_buffer;

/* Returns the controller's error bits, 0 on success. */
static int transfer_read(void) __naked
{
#asm
    ld   a,$81              ; drive 0, double density; starts the motor
    out  ($F4),a
    call disk_idle
    ld   a,(_disk_track)
    out  ($F3),a
    ld   a,$18              ; seek
    out  ($F0),a
    call disk_idle
    ld   a,(_disk_sector)
    out  ($F2),a
    ld   hl,(_disk_buffer)
    ld   a,$80
    out  ($F0),a
    call disk_pause
    ld   bc,$00F3
    ld   de,0               ; give up after a long silence
read_wait:
    in   a,($F0)
    bit  1,a
    jr   z,read_busy
    ini
    jp   read_wait
read_busy:
    bit  0,a
    jr   z,read_end
    dec  de
    ld   a,d
    or   e
    jr   nz,read_wait
    ld   a,$D0
    out  ($F0),a
    ld   hl,$80
    ret
read_end:
    and  $9C                ; not ready, record not found, CRC, lost data
    ld   l,a
    ld   h,0
    ret

disk_idle:
    call disk_pause
    ld   de,0
disk_idling:
    in   a,($F0)
    bit  0,a
    ret  z
    dec  de
    ld   a,d
    or   e
    jr   nz,disk_idling
    ld   a,$D0
    out  ($F0),a
    ret

disk_pause:
    ld   b,20
disk_delay:
    djnz disk_delay
    ret
#endasm
}

static int transfer_write(void) __naked
{
#asm
    ld   a,$81
    out  ($F4),a
    call disk_idle
    ld   a,(_disk_track)
    out  ($F3),a
    ld   a,$18
    out  ($F0),a
    call disk_idle
    ld   a,(_disk_sector)
    out  ($F2),a
    ld   hl,(_disk_buffer)
    ld   a,$A0              ; write one sector
    out  ($F0),a
    call disk_pause
    ld   bc,$00F3
    ld   de,0
write_wait:
    in   a,($F0)
    bit  1,a
    jr   z,write_busy
    outi
    jp   write_wait
write_busy:
    bit  0,a
    jr   z,write_end
    dec  de
    ld   a,d
    or   e
    jr   nz,write_wait
    ld   a,$D0
    out  ($F0),a
    ld   hl,$80
    ret
write_end:
    and  $FC                ; also write protect and write fault
    ld   l,a
    ld   h,0
    ret
#endasm
}

static int attempt(unsigned char writing, unsigned char track, unsigned char sector, unsigned char *buffer)
{
    unsigned char tries;
    int result = -1;
    disk_track = track;
    disk_sector = sector;
    disk_buffer = buffer;
    for (tries = 0; tries < 30 && result; ++tries) {
#asm
        di                      ; the data loop must not be interrupted
#endasm
        result = writing ? transfer_write() : transfer_read();
#asm
        ei
#endasm
        if (result) m4_wait_tick();             /* the motor may still be starting */
    }
    return result;
}

int m4_disk_read(unsigned char track, unsigned char sector, void *buffer)
{
    return attempt(0, track, sector, buffer);
}

int m4_disk_write(unsigned char track, unsigned char sector, const void *buffer)
{
    return attempt(1, track, sector, (unsigned char *)buffer);
}
