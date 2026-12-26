#include <string.h>
#include "riscos.h"
#include "riscos_screen.h"

#ifdef RETRO_HIRES
#define CANVAS_MAX (512 * 384)   /* the high-resolution games draw 512 x 384 into mode 28, 640 x 480 */
#else
#define CANVAS_MAX (320 * 256)
#endif

/* Modes with 256 colours, best first: 13 (320 x 256), 49 (320 x 480), 28 (640 x 480), 15 (640 x 256). */
#ifdef RETRO_HIRES
static const unsigned char modes[] = { 28 };
#else
static const unsigned char modes[] = { 13, 49, 28, 15 };
#endif

static unsigned char shadow[CANVAS_MAX];
static unsigned char line[1280];
static unsigned char vidc[16];
static unsigned char *screen;
static int canvas_width, canvas_height, line_length, scale_x, scale_y, old_mode, dirty_all;

/* The default 256-colour palette of VIDC: bit 7 B3, 6 G3, 5 G2, 4 R3, 3 B2, 2 R2, 1 and 0 the shared tint. */
static unsigned char nearest(int r, int g, int b)
{
    int code, best = 0;
    long best_distance = 0x7fffffffL;
    for (code = 0; code < 256; ++code) {
        int t = code & 3;
        int cr = (((code >> 4) & 1) << 3 | ((code >> 2) & 1) << 2 | t) * 17;
        int cg = (((code >> 6) & 1) << 3 | ((code >> 5) & 1) << 2 | t) * 17;
        int cb = (((code >> 7) & 1) << 3 | ((code >> 3) & 1) << 2 | t) * 17;
        long distance = (long)(cr - r) * (cr - r) * 3 + (long)(cg - g) * (cg - g) * 4 + (long)(cb - b) * (cb - b) * 2;
        if (distance < best_distance) { best_distance = distance; best = code; }
    }
    return (unsigned char)best;
}

int riscos_screen_open(int width, int height, const unsigned char (*rgb)[3])
{
    static const int wanted[] = { 148, 6, 11, 12, -1 };
    static const char cursor_off[] = { 23, 1, 0, 0, 0, 0, 0, 0, 0, 0 };
    int values[4], i, mode = -1;
    for (i = 0; i < (int)sizeof modes; ++i) {
        if (riscos_mode_valid(modes[i])) { mode = modes[i]; break; }
    }
    if (mode < 0) return 0;
    old_mode = riscos_byte(135, 0, 0) >> 8;
    riscos_vdu(22);
    riscos_vdu(mode);
    riscos_write(cursor_off, sizeof cursor_off);
    riscos_byte(4, 1, 0);       /* cursor keys return 136..139 */
    riscos_byte(229, 1, 0);     /* Escape is an ordinary key */
    riscos_byte(225, 192, 0);   /* function keys return 193 and up */
    riscos_vdu_variables(wanted, values);
    screen = (unsigned char *)values[0];
    line_length = values[1];
    canvas_width = width;
    canvas_height = height;
#ifdef RETRO_HIRES
    scale_x = scale_y = 1;
#else
    scale_x = mode == 28 || mode == 15 ? 2 : 1;
    scale_y = mode == 28 || mode == 49 ? 2 : 1;
#endif
    screen += ((values[3] + 1 - canvas_height * scale_y) / 2) * line_length + (values[2] + 1 - canvas_width * scale_x) / 2;
    for (i = 0; i < 16; ++i) vidc[i] = nearest(rgb[i][0], rgb[i][1], rgb[i][2]);
    dirty_all = 1;
    return 1;
}

int riscos_screen_scale_x(void) { return scale_x; }
int riscos_screen_scale_y(void) { return scale_y; }

void riscos_screen_show(const unsigned char *canvas)
{
    int x, y, i;
    for (y = 0; y < canvas_height; ++y) {
        const unsigned char *from = canvas + y * canvas_width;
        unsigned char *old = shadow + y * canvas_width;
        unsigned char *to;
        if (!dirty_all && memcmp(from, old, canvas_width) == 0) continue;
        memcpy(old, from, canvas_width);
        if (scale_x == 1) {
            for (x = 0; x < canvas_width; ++x) line[x] = vidc[from[x] & 15];
        } else {
            unsigned char *out = line;
            for (x = 0; x < canvas_width; ++x) {
                unsigned char c = vidc[from[x] & 15];
                *out++ = c;
                *out++ = c;
            }
        }
        to = screen + y * scale_y * line_length;
        for (i = 0; i < scale_y; ++i, to += line_length) memcpy(to, line, canvas_width * scale_x);
    }
    dirty_all = 0;
}

void riscos_screen_close(void)
{
    riscos_byte(4, 0, 0);
    riscos_byte(229, 0, 0);
    if (old_mode >= 0 && old_mode < 128) {
        riscos_vdu(22);
        riscos_vdu(old_mode);
    }
}

void riscos_sound_open(void)
{
    /* Two channels, both with the first voice (WaveSynth-Beep). XSound_Configure = &60140. */
    register int r0 asm("r0") = 2;
    register int r1 asm("r1") = 0;
    register int r2 asm("r2") = 0;
    register int r3 asm("r3") = 0;
    register int r4 asm("r4") = 0;
    asm volatile("swi 0x60140" : "+r"(r0), "+r"(r1), "+r"(r2), "+r"(r3), "+r"(r4) : : "lr", "cc", "memory");
    riscos_cli("ChannelVoice 1 1");
    riscos_cli("ChannelVoice 2 1");
}

void riscos_sound(int voice, int note, int duration)
{
    short block[4];
    int pitch = 53 + (note - 60) * 4;   /* BBC pitch: 53 is middle C, 4 per semitone */
    if (pitch < 0) pitch = 0;
    if (pitch > 255) pitch = 255;
    block[0] = (short)(0x10 | (voice ? 2 : 1));    /* flush the channel's queue */
    block[1] = (short)(note ? -12 : 0);
    block[2] = (short)pitch;
    block[3] = (short)(note ? duration : 0);
    riscos_word(7, block);
}
