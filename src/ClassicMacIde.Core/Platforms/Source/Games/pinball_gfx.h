/* Orbit Pinball on the graphics layer: the table is a 24 x 72 tile map of which 23 rows are shown (the view scrolls one
 * cell at a time, a shadow of the screen means only the cells that changed are drawn). The ball, the plunger head and the
 * two flippers (32 x 24, four by three tiles, three poses) are sprites. The right 8 columns are the score panel. */
#define RETRO_ART_PINBALL
#define RETRO_GFX_LINE_CACHE
#include "retro_art.h"
#include "retro_gfx_game.h"
#ifdef RETRO_GFX_MONO_ART
#include "mono_art.h"
#endif

#define PIN_VIEW_ROWS 23
#define PIN_FL_BASE PINA_FLL0_0

static int retro_open(const char *title)
{
    unsigned char i;
    if (retro_gfx_open(title)) return 0;
    for (i = 0; i < PINA_ART_COUNT; ++i) art_define(i, art_pinball[i]);
#ifdef RETRO_GFX_MONO_ART
    mono_art_register(); /* Hercules and compact Macintosh: the whole native screen with its own pictures */
#endif
    return 1;
}

static unsigned char pin_shown[PIN_COLS * PIN_VIEW_ROWS];
static char pin_hud_last[24][9];

static void hud(unsigned char row, unsigned char color, const char *text)
{
    char padded[9];
    unsigned char n = 0;
    while (text[n] && n < 8) { padded[n] = text[n]; ++n; }
    while (n < 8) padded[n++] = ' ';
    padded[8] = 0;
    if (memcmp(pin_hud_last[row], padded, 9) == 0) return;
    memcpy(pin_hud_last[row], padded, 9);
    gfx_line(24, row, 8, color, padded);
}

static void draw_map(void)
{
    unsigned char col, row, id;
    unsigned char *shown = pin_shown;
    const unsigned char *map = pin_map + (unsigned)pin_cam_row * PIN_COLS;
    for (row = 0; row < PIN_VIEW_ROWS; ++row) {
        for (col = 0; col < PIN_COLS; ++col) {
            id = *map++;
            if (*shown != id + 1) {
                *shown = (unsigned char)(id + 1);
                retro_gfx_tile(col, row, id);
            }
            ++shown;
        }
    }
}

static void draw_all(void)
{
    retro_gfx_clear(RETRO_BLACK);
    memset(pin_shown, 0, sizeof pin_shown);
    memset(pin_hud_last, 0, sizeof pin_hud_last);
    pin_dirty = 1;
    gfx_line(0, 23, 32, RETRO_LIGHT_GREY, "AD FLIP SPACE PLUNGE W NUDGE PRQ");
}

static unsigned char pin_pose(unsigned char q)
{
    return (unsigned char)(q < 6 ? 0 : q < 18 ? 1 : 2);
}

static void draw_hud(int paused)
{
    char text[12];
    unsigned char i;
    unsigned long award = (unsigned long)bonus[pin_bonus_idx].value * pin_mult;
    hud(0, RETRO_YELLOW, "ORBIT");
    hud(1, RETRO_YELLOW, "PINBALL");
    hud(3, RETRO_LIGHT_BLUE, "SCORE");
    sprintf(text, "%07lu", pin_score % 10000000UL);
    hud(4, RETRO_WHITE, text);
    sprintf(text, "BALL %u/%u", (unsigned)pin_ball, (unsigned)tuning[0].balls);
    hud(6, RETRO_WHITE, text);
    sprintf(text, "MULT X%u", (unsigned)pin_mult);
    hud(7, RETRO_ORANGE, text);
    hud(9, RETRO_LIGHT_BLUE, "BONUS");
    sprintf(text, "%lu", award);
    hud(10, RETRO_WHITE, text);
    sprintf(text, "GOAL %luK", tuning[0].target_score / 1000UL);
    hud(12, RETRO_LIGHT_GREY, text);
    for (i = 0; i < 8; ++i) text[i] = (char)(pin_charge * 8 > i * tuning[0].plunge_max ? (pin_charge ? '=' : ' ') : '.');
    text[8] = 0;
    hud(14, RETRO_CYAN, pin_state == PIN_WAIT ? text : "");
    hud(16, RETRO_YELLOW,
        pin_state == PIN_OVER ? (pin_outcome > 0 ? "YOU WIN!" : "GAME OVR") :
        paused ? "PAUSED" : pin_state == PIN_BONUS ? "BONUS" : pin_msg == PIN_MSG_TILT ? "TILT!" :
        pin_msg == PIN_MSG_SKILL ? "SKILL!" : pin_msg == PIN_MSG_SAVED ? "BALL SVD" : pin_msg == PIN_MSG_MULT ? "MULT UP" :
        pin_msg == PIN_MSG_BANK ? "TARGETS" : pin_msg == PIN_MSG_ORBIT ? "ORBIT!" :
        pin_state == PIN_WAIT ? "LAUNCH" : "");
    if (pin_state == PIN_OVER) hud(18, RETRO_LIGHT_GREY, "R=AGAIN");
    else if (pin_state == PIN_BONUS) { sprintf(text, "+%lu", pin_last_bonus); hud(18, RETRO_WHITE, text); }
    else hud(18, RETRO_LIGHT_GREY, pin_save ? "SAVE ON" : "");
}

static void draw_frame(int paused)
{
    short top = (short)((short)pin_cam_row * 8);
    short bx = (short)(pin_x / 256 - 4), by = (short)(pin_y / 256 - 4 - top);
    unsigned char s;
    short fx;
    if (pin_dirty) { draw_map(); pin_dirty = 0; }
    draw_hud(paused);
    retro_gfx_sprite(0, bx, by, by > -8 && by < PIN_VIEW_ROWS * 8 ? PINA_BALL : 255);
    {
        short py = (short)(548 + pin_charge * 6 / (tuning[0].plunge_max ? tuning[0].plunge_max : 1) - top);
        retro_gfx_sprite(1, 176, py, py > -8 && py < PIN_VIEW_ROWS * 8 ? PINA_PLUNGER : 255);
    }
    for (s = 0; s < 2; ++s) {
        short fy = (short)((short)flippers[s].y - 12 - top);
        fx = (short)(s ? (short)flippers[s].x - 27 : (short)flippers[s].x - 4);
        retro_gfx_sprite_ex((unsigned char)(2 + s), fx, fy, fy > -24 && fy < PIN_VIEW_ROWS * 8 ?
                            (unsigned char)(PIN_FL_BASE + (s * 3 + pin_pose(pin_fl_pos[s])) * 12) : 255, 4, 3);
    }
    retro_gfx_present();
}
