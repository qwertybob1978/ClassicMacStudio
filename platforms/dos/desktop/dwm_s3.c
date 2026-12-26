/*
 * S3 acceleration, see dwm_s3.h. Screen to screen copy with the 8514/A style drawing engine that the S3 911 and
 * every later chip (801, 864, Trio, ViRGE in this mode) have, driven through its I/O ports.
 */
#include <conio.h>

#include "dwm_s3.h"

#define CUR_Y 0x82E8
#define CUR_X 0x86E8
#define DEST_Y 0x8AE8
#define DEST_X 0x8EE8
#define WIDTH_1 0x96E8
#define COMMAND 0x9AE8             /* written: the command; read: bit 9 = busy */
#define FOREGROUND_MIX 0xBAE8
#define WRITE_MASK 0xAAE8
#define READ_MASK 0xAEE8
#define MULTIFUNCTION 0xBEE8       /* bits 15-12 choose the register */

#define BITBLT 0xC011              /* copy a rectangle, draw, write */
#define X_POSITIVE 0x0020
#define Y_POSITIVE 0x0080

static unsigned char ready;

static unsigned char crtc_read(unsigned char index)
{
    outp(0x3D4, index);
    return (unsigned char)inp(0x3D5);
}

static void crtc_write(unsigned char index, unsigned char value)
{
    outp(0x3D4, index);
    outp(0x3D5, value);
}

/* The engine finishes a screen full in a fraction of a second; a card that never does is not waited for. */
static void wait_idle(void)
{
    unsigned long spin;
    for (spin = 0; spin < 400000UL && (inpw(COMMAND) & 0x0200); ++spin) { }
    if (spin >= 400000UL) ready = 0;
}

int dwm_s3_start(unsigned width)
{
    unsigned char id, code;

    ready = 0;
    if (width == 640) code = 0x40;
    else if (width == 800) code = 0x80;
    else return 0;
    crtc_write(0x38, 0x48);              /* the two keys of the S3 registers */
    crtc_write(0x39, 0xA5);
    id = crtc_read(0x30);
    if (id < 0x81 || id > 0xEF) return 0;
    crtc_write(0x40, (unsigned char)(crtc_read(0x40) | 1));            /* drawing engine ports on */
    /* The engine's own idea of a line: the screen width, one byte a pixel. */
    crtc_write(0x50, (unsigned char)((crtc_read(0x50) & 0x0E) | code));
    outpw(0x4AE8, 0x0003);
    ready = 1;
    wait_idle();
    return ready;
}

int dwm_s3_copy(int x, int y, int width, int height, int to_x, int to_y)
{
    unsigned command = BITBLT | X_POSITIVE | Y_POSITIVE;

    if (!ready || width <= 0 || height <= 0) return 0;
    /* Overlapping rectangles: start at the edge that is overwritten last. */
    if (to_x > x) {
        command &= ~X_POSITIVE;
        x += width - 1;
        to_x += width - 1;
    }
    if (to_y > y) {
        command &= ~Y_POSITIVE;
        y += height - 1;
        to_y += height - 1;
    }
    wait_idle();
    outpw(MULTIFUNCTION, 0x1000);                        /* scissors: top, left, bottom, right */
    outpw(MULTIFUNCTION, 0x2000);
    outpw(MULTIFUNCTION, 0x3000 | 0x0FFF);
    outpw(MULTIFUNCTION, 0x4000 | 0x0FFF);
    outpw(MULTIFUNCTION, 0xA000);                        /* no pattern */
    wait_idle();
    outpw(MULTIFUNCTION, 0xE000);
    outpw(WRITE_MASK, 0xFFFF);
    outpw(READ_MASK, 0xFFFF);
    outpw(FOREGROUND_MIX, 0x0067);                       /* source: display memory, copied */
    wait_idle();
    outpw(CUR_X, x);
    outpw(CUR_Y, y);
    outpw(DEST_X, to_x);
    outpw(DEST_Y, to_y);
    wait_idle();
    outpw(WIDTH_1, width - 1);
    outpw(MULTIFUNCTION, height - 1);                    /* register 0: lines */
    outpw(COMMAND, command);
    wait_idle();                                         /* before the processor writes to the picture again */
    return ready;
}
