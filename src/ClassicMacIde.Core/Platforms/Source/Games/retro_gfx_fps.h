/* Included by a graphical backend. Use monotonic ticks where the machine supplies them. */
#ifndef CMS_RETRO_GFX_FPS_H
#define CMS_RETRO_GFX_FPS_H

#ifdef RETRO_FPS
static unsigned long fps_start;
static unsigned int fps_frames;
static char fps_label[] = "FPS ---";

static void fps_reset(unsigned long now)
{
    fps_start = now;
    fps_frames = 0;
    fps_label[0] = 'F'; fps_label[1] = 'P'; fps_label[2] = 'S';
    fps_label[4] = '-'; fps_label[5] = '-'; fps_label[6] = '-';
}

static void fps_draw(unsigned long now, unsigned long ticks_per_second)
{
    unsigned long elapsed = now - fps_start;
    unsigned int value;
    if (fps_frames < 999) ++fps_frames;
    if (!ticks_per_second || elapsed >= ticks_per_second) {
        /* A clock rollover or a long pause starts a fresh sample. */
        value = !ticks_per_second ? fps_frames :
            (elapsed > 4 * ticks_per_second ? 0 : (unsigned int)(fps_frames * ticks_per_second / elapsed));
        if (value > 999) value = 999;
        fps_label[1] = !ticks_per_second ? 'R' : 'P';
        fps_label[2] = !ticks_per_second ? 'M' : 'S';
        fps_label[4] = (char)('0' + value / 100);
        fps_label[5] = (char)('0' + value / 10 % 10);
        fps_label[6] = (char)('0' + value % 10);
        if (ticks_per_second || value == 999)
        {
            fps_start = now;
            fps_frames = 0;
        }
    }
    retro_gfx_text(RETRO_GFX_COLS - 7, 0, RETRO_WHITE, fps_label);
}
#endif

#endif
