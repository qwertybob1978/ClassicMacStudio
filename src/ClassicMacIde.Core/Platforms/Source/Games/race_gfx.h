/* Sunset Circuit on the graphics layer. The sky is drawn once. The road is redrawn every frame from the engine's band
 * tables: on the full editions with one fill per band and stripe (grass, rumble strip, tarmac, centre line), on the reduced
 * editions (RACE_REDUCED, Commodore 64 and Apple II) from 8 x 8 tiles of which only the changed cells are written. Cars and
 * roadside objects are sprites in three sizes chosen from their distance; the player's car stays at the bottom. */
#define RETRO_ART_RACE
#define RETRO_GFX_LINE_CACHE
#include "retro_art.h"
#include "retro_gfx_game.h"

#ifdef RETRO_GFX_MONO_ART
#include "mono_art.h"
/* The native 1-bit screen has its own inks: a black sky and road, a shaded verge and striped kerbs. */
static unsigned char race_mono;
#define RACE_INK(colour, mono) (race_mono ? (mono) : (colour))
#else
#define RACE_INK(colour, mono) (colour)
#endif

#ifdef __C64__
extern void retro_gfx_c64_set_sprite_colors(unsigned char shared1, unsigned char shared2);
#endif

static int retro_open(const char *title)
{
    unsigned char i;
    if (retro_gfx_open(title)) return 0;
    for (i = 0; i < RACE_ART_COUNT; ++i) art_define(i, art_race[i]);
#ifdef RETRO_GFX_MONO_ART
    mono_art_register(); /* Hercules and compact Macintosh: the whole native screen with its own pictures */
    race_mono = (unsigned char)retro_gfx_mono_active();
#endif
#ifdef __C64__
    retro_gfx_c64_set_sprite_colors(RETRO_WHITE, RETRO_DARK_GREY);
#endif
    return 1;
}

#define RACE_SKY_TOP 16
#define RACE_PLAYER_X 116
#define RACE_PLAYER_Y 168

static const unsigned char race_sky[7] = {RETRO_BLUE, RETRO_BLUE, RETRO_PURPLE, RETRO_PURPLE, RETRO_PINK, RETRO_PINK, RETRO_PINK};
#ifdef RACE_REDUCED
static unsigned char race_shown[13][32];
static unsigned short race_sig[13];
#endif
static char race_last[6][33];

/* The sky near the horizon and the setting sun: redrawn every frame on the full editions (a hill can cover it). */
static void race_draw_horizon(void)
{
    short y, w, dy;
    retro_gfx_fill(0, 72, 256, 16, RACE_INK(RETRO_YELLOW, RETRO_BLACK));
    for (y = 68; y < RACE_HZ; ++y) {
        dy = (short)(RACE_HZ - y);
        for (w = 0; (w + 1) * (w + 1) + dy * dy < 20 * 20; ++w) {
        }
        retro_gfx_fill((short)(176 - w), y, (short)(2 * w), 1, RETRO_WHITE);
    }
}

static void draw_all(void)
{
    unsigned char row;
    retro_gfx_clear(RETRO_BLACK);
    for (row = 0; row < 7; ++row) retro_gfx_fill(0, (short)(RACE_SKY_TOP + row * 8), 256, 8, RACE_INK(race_sky[row], RETRO_BLACK));
    race_draw_horizon();
    retro_gfx_fill(0, RACE_HZ, 256, RACE_N, RETRO_GREEN);
#ifdef RACE_REDUCED
    memset(race_shown, 0, sizeof race_shown);
    memset(race_sig, 0, sizeof race_sig);
#endif
    memset(race_last, 0, sizeof race_last);
    gfx_line(0, 0, 16, RETRO_YELLOW, "SUNSET CIRCUIT");
    gfx_line(0, 1, 3, RETRO_LIGHT_GREY, "SPD");
    gfx_line(7, 1, 4, RETRO_LIGHT_GREY, "TIME");
    gfx_line(15, 1, 3, RETRO_LIGHT_GREY, "LAP");
    gfx_line(24, 1, 3, RETRO_LIGHT_GREY, "POS");
}

#ifndef RACE_REDUCED
/* Fills the part of [x0, x1) that is on the screen. */
static void race_span(short x0, short x1, short y, short h, unsigned char color)
{
    if (x0 < 0) x0 = 0;
    if (x1 > 256) x1 = 256;
    if (x1 > x0 && h > 0) retro_gfx_fill(x0, y, (short)(x1 - x0), h, color);
}

static void race_draw_road(void)
{
    unsigned char j;
    short top, h, hw, cx, rw, lw;
    unsigned char grass, rumble, tarmac;
    race_draw_horizon();
    retro_gfx_fill(0, RACE_HZ, 256, 14, RETRO_GREEN);
    for (j = 0; j < RACE_NB; ++j) {
        if (race_par[j] & 2) continue;
        top = race_top[j];
        h = (short)(race_bot[j] - top);
        if (h <= 0) continue;
        hw = race_hw[j];
        cx = race_cx[j];
        rw = (short)(hw / 7 + 1);
        grass = (race_par[j] & 1) ? RACE_INK(RETRO_LIGHT_GREEN, RETRO_GREEN) : RACE_INK(RETRO_GREEN, RETRO_GREEN);
        rumble = (race_par[j] & 1) ? RETRO_WHITE : RACE_INK(RETRO_RED, RETRO_BLACK);
        tarmac = (race_par[j] & 1) ? RACE_INK(RETRO_GREY, RETRO_BLACK) : RACE_INK(RETRO_DARK_GREY, RETRO_BLACK);
        race_span(0, (short)(cx - hw - rw), top, h, grass);
        race_span((short)(cx - hw - rw), (short)(cx - hw), top, h, rumble);
        race_span((short)(cx - hw), (short)(cx + hw), top, h, tarmac);
        race_span((short)(cx + hw), (short)(cx + hw + rw), top, h, rumble);
        race_span((short)(cx + hw + rw), 256, top, h, grass);
        if (race_par[j] & 1) {
            lw = (short)(hw / 30 + 1);
            race_span((short)(cx - lw), (short)(cx + lw), top, h, RETRO_WHITE);
        }
    }
}
#else
/* One tile row covers one band of eight screen lines (band 12 - row, nearest band 0). Only the rows whose road changed are
 * looked at, and only cells whose tile changed are written. */
static void race_draw_road(void)
{
    unsigned char r, c, j, id, par;
    short hw, cx, a, b, e, f, x;
    for (r = 0; r < 13; ++r) {
        j = (unsigned char)(12 - r);
        hw = race_hw[j];
        cx = race_cx[j];
        par = (unsigned char)(race_par[j] & 1);
        if (race_sig[r] == (unsigned short)(cx * 3 + hw * 7 + par + 1)) continue;
        race_sig[r] = (unsigned short)(cx * 3 + hw * 7 + par + 1);
        /* road cells have their centre between a and b, rumble strips between e and a and between b and f. */
        a = (short)(cx - hw + 5);
        b = (short)(cx + hw - 5);
        e = (short)(cx - hw - 3);
        f = (short)(cx + hw + 3);
        for (c = 0; c < 32; ++c) {
            x = (short)(c * 8 + 4);
            if (x > a && x < b) id = (unsigned char)((x > cx - 3 && x < cx + 3 && par ? RACE_LANE_A : RACE_ROAD_A) + par);
            else if (x > e && x < f) id = (unsigned char)(RACE_RUMBLE_A + par);
            else id = (unsigned char)(RACE_GRASS_A + par);
            if (race_shown[r][c] == id + 1) continue;
            race_shown[r][c] = (unsigned char)(id + 1);
            retro_gfx_tile(c, (unsigned char)(11 + r), id);
        }
    }
}
#endif

/* Draws one thing of `kind` (size picked from the line k) with its base at (sx, sy) on a sprite slot. */
static void race_sprite_at(unsigned char slot, short sx, short sy, unsigned char k, unsigned char kind, unsigned char livery)
{
    unsigned char id, w, h;
    if (kind == 10) { /* rival car */
        if (k >= 70) { id = (unsigned char)(livery ? RACE_RIVAL_B_L_0 : RACE_RIVAL_A_L_0); w = 3; h = 2; }
        else if (k >= 36) { id = (unsigned char)(livery ? RACE_RIVAL_B_M_0 : RACE_RIVAL_A_M_0); w = 2; h = 1; }
        else { id = (unsigned char)(livery ? RACE_RIVAL_B_S : RACE_RIVAL_A_S); w = 1; h = 1; }
    } else if (kind == RACE_KIND_SIGN) {
#ifndef RACE_REDUCED
        if (k >= 64) { id = RACE_SIGN_L_0; w = 2; h = 2; } else
#endif
        if (k >= 30) { id = RACE_SIGN_M_0; w = 2; h = 1; }
        else { id = RACE_SIGN_S; w = 1; h = 1; }
    } else if (kind == RACE_KIND_BOARD) {
        if (k >= 64) { id = RACE_BOARD_L_0; w = 3; h = 2; }
        else if (k >= 30) { id = RACE_BOARD_M_0; w = 2; h = 1; }
        else { id = RACE_BOARD_S; w = 1; h = 1; }
    } else {
#ifndef RACE_REDUCED
        if (k >= 64) { id = RACE_PALM_L_0; w = 2; h = 3; } else
#endif
        if (k >= 30) { id = RACE_PALM_M_0; w = 2; h = 2; }
        else { id = RACE_PALM_S; w = 1; h = 1; }
    }
    sx = (short)(sx - w * 4);
    sy = (short)(sy - h * 8);
#ifdef RACE_REDUCED
    /* Hardware sprites are not clipped to the screen. */
    if (sx < 0 || sx + w * 8 > 256) { retro_gfx_sprite(slot, 0, 0, 255); return; }
#endif
    retro_gfx_sprite_ex(slot, sx, sy, id, w, h);
}

static void race_draw_sprites(void)
{
    unsigned char slot, n, i, best, taken[RACE_MAX_RIVALS], shown[RACE_OBJ_SPR + RACE_RIV_SPR], k;
    unsigned short d, bestd, o;
    short sx, sy;
    memset(taken, 0, sizeof taken);
    memset(shown, 0, sizeof shown);
    for (n = 0; n < RACE_RIV_SPR; ++n) {
        best = 255;
        bestd = 0xFFFF;
        for (i = 0; i < race_nr; ++i) {
            d = race_dist(race_p.pos, race_r[i].pos);
            if (!taken[i] && d < bestd) { bestd = d; best = i; }
        }
        if (best == 255) break;
        taken[best] = 1;
        /* A car keeps its sprite slot (car number modulo the slots) so a hardware sprite is not redrawn when the order changes. */
        slot = (unsigned char)(1 + best % RACE_RIV_SPR);
        if (shown[slot - 1]) continue;
        shown[slot - 1] = 1;
        k = race_screen(bestd, (short)RACE_PCT(race_r[best].x), &sx, &sy);
        if (k) race_sprite_at(slot, sx, sy, k, 10, (unsigned char)(best & 1));
        else retro_gfx_sprite(slot, 0, 0, 255);
    }
    for (n = 0; n < RACE_RIV_SPR; ++n)
        if (!shown[n]) retro_gfx_sprite((unsigned char)(1 + n), 0, 0, 255);
    memset(shown, 0, sizeof shown);
    o = race_optr;
    for (n = 0; n < RACE_OBJ_SPR; ++n) {
        k = 0;
        if (TRK_OBJECTS) {
            if (o >= TRK_OBJECTS) o = 0;
            slot = (unsigned char)(1 + RACE_RIV_SPR + o % RACE_OBJ_SPR);
            d = race_dist(race_p.pos, race_obj_pos[o]);
            k = race_screen(d, trk_obj_offset[o], &sx, &sy);
            if (k) race_sprite_at(slot, sx, sy, k, race_kind[trk_obj_type[o]], 0);
            shown[slot - 1 - RACE_RIV_SPR] = k ? 1 : 0;
            ++o;
        }
    }
    for (n = 0; n < RACE_OBJ_SPR; ++n)
        if (!shown[n]) retro_gfx_sprite((unsigned char)(1 + RACE_RIV_SPR + n), 0, 0, 255);
}

/* The HUD lines are only redrawn when their text changed (text is slow on the 8-bit machines). */
static void race_put(unsigned char slot, unsigned char col, unsigned char row, unsigned char width, unsigned char color, const char *text)
{
    if (strcmp(race_last[slot], text) == 0) return;
    strcpy(race_last[slot], text);
    gfx_line(col, row, width, color, text);
}

/* Appends v in decimal, right aligned in `width` characters (0 = as many as needed). */
static char *race_num(char *p, unsigned v, unsigned char width)
{
    char digits[6];
    unsigned char n = 0;
    do {
        digits[n++] = (char)('0' + v % 10);
        v /= 10;
    } while (v);
    while (width > n) { *p++ = ' '; --width; }
    while (n) *p++ = digits[--n];
    return p;
}

static char *race_str(char *p, const char *s)
{
    while (*s) *p++ = *s++;
    return p;
}

static void race_draw_hud(int paused)
{
    char text[12], *p;
    const char *msg = race_msg;
    unsigned char lap = race_p.lap < TRK_LAPS ? (unsigned char)(race_p.lap + 1) : TRK_LAPS;
    *race_num(text, (unsigned)(race_p.speed >> 4), 3) = 0;
    race_put(0, 3, 1, 3, RETRO_WHITE, text);
    *race_num(text, (unsigned)race_time, 3) = 0;
    race_put(1, 11, 1, 3, RETRO_WHITE, text);
    p = race_num(text, lap, 0);
    p = race_num(race_str(p, "/"), TRK_LAPS, 0);
    *p = 0;
    race_put(2, 18, 1, 5, RETRO_WHITE, text);
    p = race_num(text, race_rank(), 0);
    p = race_num(race_str(p, "/"), (unsigned)(race_nr + 1), 0);
    *p = 0;
    race_put(3, 27, 1, 5, RETRO_WHITE, text);
    if (race_outcome > 0) msg = "YOU WIN! R";
    else if (race_outcome == -1) msg = "TIME UP. R";
    else if (race_outcome == -2) msg = "OUT OF PODIUM R";
    else if (race_outcome == -3) msg = "WRECKED. R";
    else if (paused) msg = "PAUSED";
    else if (race_state == 0) msg = race_count > 70 ? "3" : race_count > 35 ? "2" : "1";
    race_put(4, 16, 0, 16, RETRO_YELLOW, msg);
    race_put(5, 0, 23, 32, RETRO_WHITE, race_state == 0 ? "W GAS S BRAKE A D STEER X COAST" : "");
}

static void draw_frame(int paused)
{
    unsigned char show = (unsigned char)(!race_crash || (race_frame & 4));
    race_project();
    race_draw_road();
    retro_gfx_sprite_ex(0, RACE_PLAYER_X, RACE_PLAYER_Y, show ? RACE_PLAYER_0 : 255, 3, 2);
    race_draw_sprites();
    race_draw_hud(paused);
    retro_gfx_present();
}
