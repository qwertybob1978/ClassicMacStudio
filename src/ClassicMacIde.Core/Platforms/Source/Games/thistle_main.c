/* Thistle Raid: the valley drawn as a diagonal strip of diamonds that scrolls down to the left while the plane climbs
 * to the right. Every picture is a sprite of thistle.cmsprites (colour) or thistle_mono.cmsprites (the native 1-bit
 * editions, art drawn for those screens), exported to thistle_art.h. */
#include "retro_game.h"
#include "retro_gfx.h"
#include "retro_input.h"
#include "game_sound.h"
#include "flight_common.h"
#include "thistle_engine.h"
#include "thistle_art.h"

/* Half the width and height of a ground diamond, and how much of a world unit one pixel step is. */
#define HW (FLIGHT_MONO ? 16 : 8)
#define QH (HW / 2)
#define TOP 8
#define HUD_H (FLIGHT_MONO ? 48 : 24)
#define BOTTOM (FLIGHT_H - HUD_H)
#define ORIGIN_X (FLIGHT_W * 5 / 16 - MAP_W / 2 * HW)
#define ORIGIN_Y (BOTTOM * 5 / 8 + 8 - MAP_W / 2 * QH)

static const char *const valley_names[MISSIONS] = { "LOWER VALLEY", "UPPER VALLEY", "THE GORGE", "THE DAM" };
static const char *const sortie_names[MISSIONS] = {
    "SORTIE 1: THE LOWER VALLEY", "SORTIE 2: THE UPPER VALLEY", "SORTIE 3: THE GORGE", "SORTIE 4: THE DAM"
};

static long camera;
static unsigned char shown_mode = 255, frame_count;

#if !FLIGHT_MONO
#define ERASE_MAX 220
static short erase[ERASE_MAX][4];
static unsigned char erase_count;

static void clipped(short x, short y, short w, short h, unsigned char color)
{
    if (y < TOP) { h = (short)(h - (TOP - y)); y = TOP; }
    if (y + h > BOTTOM) h = (short)(BOTTOM - y);
    if (h > 0) retro_gfx_fill(x, y, w, h, color);
}

static void draw_art(unsigned char id, short x, short y)
{
    const ArtPicture *p = &art_table[id];
    const unsigned char *run = art_runs + (unsigned)p->first * 4;
    unsigned short n;
    if (x <= -(short)p->w || x >= FLIGHT_W || y <= TOP - (short)p->h || y >= BOTTOM) return;
    for (n = 0; n < p->count; ++n, run += 4) clipped((short)(x + run[0]), (short)(y + run[1]), run[2], 1, run[3]);
    if (erase_count < ERASE_MAX) {
        erase[erase_count][0] = x; erase[erase_count][1] = y;
        erase[erase_count][2] = p->w; erase[erase_count][3] = p->h;
        ++erase_count;
    }
}
#else
static void draw_art(unsigned char id, short x, short y)
{
    const ArtPicture *p = &art_table[id];
    flight_mono_blit(x, y, p->wbytes, p->h, art_image + p->first, art_mask + p->first);
}
#endif

static short screen_x(long a, short c) { return (short)(ORIGIN_X + ((a - camera) + c) * HW / 16); }
static short screen_y(long a, short c) { return (short)(ORIGIN_Y + (c - (a - camera)) * QH / 16); }

/* The distance ahead of the camera, across the wrap of the valley. */
static long relative(long a) { return wrap_a(a - camera + LENGTH / 2) - LENGTH / 2 + camera; }

/* Drawn every frame, so the sums stay in 16 bits and cells outside the view are not looked at. */
static void draw_ground(void)
{
    static signed char art_of[128];
    static unsigned char ready;
    int first = (int)(camera / 16) - 14, i, j, row, da, x, y;
    if (!ready) {
        for (i = 0; i < 128; ++i) art_of[i] = -1;
        for (i = 0; i < 128; ++i)
            if ((row = kind_of((char)i)) >= 0) art_of[i] = (signed char)kinds[row].art;
        ready = 1;
    }
    for (i = first + (FLIGHT_W / HW) + 20; i >= first; --i) {
        da = (int)((long)i * 16 + 8 - camera);
        x = ORIGIN_X + (da + 8) * HW / 16 - HW;
        y = ORIGIN_Y + (8 - da) * QH / 16;
        for (j = 0; j < MAP_W; ++j, x += HW, y += QH) {
            char c;
            unsigned char id;
            if (x >= FLIGHT_W || y > BOTTOM + 2 * HW) break;
            if (x <= -2 * HW || y < TOP - QH) continue;
            c = cell(i, j);
            if (c == '.' || art_of[c & 127] < 0) continue;
            id = (unsigned char)art_of[c & 127];
            if (c == '~' && (((unsigned)frame_count >> 3) + (unsigned)(i + j)) & 1) id = ART_water2;
            /* Flat ground is centred on its cell; tall things stand on it. */
            draw_art(id, (short)x, (short)(y + QH - art_table[id].h));
        }
    }
}

static void draw_plane(void)
{
    short x = screen_x(plane_a, plane_c), y = screen_y(plane_a, plane_c);
    short lift = (short)(plane_alt * (FLIGHT_MONO ? 2 : 1));
    unsigned char id = bank ? ART_plane_bank : ART_plane;
    if (mode != MODE_PLAY) return;
    if (plane_alt) draw_art(ART_shadow, (short)(x - HW), (short)(y - QH));
    if (!hit_flash || (frame_count & 1))
        draw_art(id, (short)(x - HW * 3 / 2), (short)(y - lift - HW * 2 + QH));
}

static void draw_weapons(void)
{
    int k;
    long a;
    for (k = 0; k < BOMBS; ++k)
        if (bombs[k].live) {
            a = relative(bombs[k].a);
            draw_art(ART_bomb, (short)(screen_x(a, bombs[k].c) - HW / 2),
                     (short)(screen_y(a, bombs[k].c) - bombs[k].alt * (FLIGHT_MONO ? 2 : 1) - QH));
        }
    for (k = 0; k < SHOTS; ++k)
        if (shots[k].live) {
            a = relative(shots[k].a);
            draw_art(ART_round, (short)(screen_x(a, shots[k].c) - HW / 2),
                     (short)(screen_y(a, shots[k].c) - shots[k].alt * (FLIGHT_MONO ? 2 : 1) - QH));
        }
    for (k = 0; k < SHELLS; ++k)
        if (shells[k].live && shells[k].life <= 4) {
            a = relative(shells[k].a);
            draw_art(ART_flak, (short)(screen_x(a, shells[k].c) - HW),
                     (short)(screen_y(a, shells[k].c) - shells[k].alt * (FLIGHT_MONO ? 2 : 1) - HW));
        }
    for (k = 0; k < BLASTS; ++k)
        if (blasts[k].live) {
            a = relative(blasts[k].a);
            draw_art(ART_boom, (short)(screen_x(a, blasts[k].c) - HW), (short)(screen_y(a, blasts[k].c) - HW - QH));
        }
}

static void gauge(unsigned char col, unsigned char row, const char *label, long value)
{
    char line[20], *at = flight_add(line, label);
    flight_add_number(at, value);
    flight_field(col, row, RETRO_WHITE, line, FLIGHT_MONO ? 12 : 8);
}

static void draw_hud(void)
{
    /* The first text row wholly below the view; the 1-bit screens leave a blank line between the rows. */
    unsigned char row = (unsigned char)((BOTTOM + (FLIGHT_MONO ? 8 : 7)) / 8), gap = FLIGHT_MONO ? 2 : 1;
    unsigned char step = !FLIGHT_MONO ? 8 : FLIGHT_W > 600 ? 15 : 12;
    char line[24], *at;
    short height = (short)(FLIGHT_MONO ? plane_alt * 3 : plane_alt), span = (short)(rule(RULES_ceiling) * (FLIGHT_MONO ? 3 : 1));
    gauge(0, row, "ALT ", plane_alt);
    gauge(step, row, "SPD ", speed);
    gauge((unsigned char)(step * 2), row, "FUEL ", fuel);
    gauge(FLIGHT_MONO ? (unsigned char)(step * 3) : 25, row, "ARM ", armor);
    gauge(0, (unsigned char)(row + gap), "BOMB ", bomb_count);
    gauge(step, (unsigned char)(row + gap), "GUN ", ammo);
    at = flight_add(line, "AIM ");
    at = flight_add_number(at, done);
    at = flight_add(at, "/");
    flight_add_number(at, quota());
    flight_field((unsigned char)(step * 2), (unsigned char)(row + gap), done >= quota() ? RETRO_LIGHT_GREEN : RETRO_WHITE, line, FLIGHT_MONO ? 12 : 8);
    gauge(FLIGHT_MONO ? (unsigned char)(step * 3) : 25, (unsigned char)(row + gap), "LIVES ", lives);
    flight_field(0, (unsigned char)(row + 2 * gap), RETRO_YELLOW, message_time ? text[message].line : "", FLIGHT_MONO ? 40 : 30);
#if FLIGHT_MONO
    gauge((unsigned char)(step * 4), row, "SCORE ", score);
    flight_field((unsigned char)(step * 4), (unsigned char)(row + gap), RETRO_WHITE, valley_names[mission], 14);
#else
    /* The score stands in the top line, clear of the messages. */
    gauge(0, 0, "SC ", score);
#endif
#if FLIGHT_MONO
    retro_gfx_fill(0, BOTTOM, FLIGHT_W, 1, RETRO_WHITE);
#endif
    /* The altitude ladder at the left edge. */
    retro_gfx_fill(0, TOP, 6, (short)(BOTTOM - TOP), RETRO_BLACK);
    retro_gfx_fill(1, (short)(BOTTOM - 2 - span), 4, 1, RETRO_WHITE);
    retro_gfx_fill(2, (short)(BOTTOM - 2 - height), 2, (short)(height + 1), RETRO_WHITE);
}

static void draw_play(void)
{
    camera = plane_a;
    ++frame_count;
#if FLIGHT_MONO
    retro_gfx_fill(0, TOP, FLIGHT_W, (short)(BOTTOM - TOP), RETRO_BLACK);
#else
    {
        unsigned char i;
        if (shown_mode != MODE_PLAY) {
            retro_gfx_clear(RETRO_BLACK);
            retro_gfx_fill(0, TOP, FLIGHT_W, (short)(BOTTOM - TOP), RETRO_GREEN);
            erase_count = 0;
        }
        for (i = 0; i < erase_count; ++i)
            clipped(erase[i][0], erase[i][1], erase[i][2], erase[i][3], RETRO_GREEN);
        erase_count = 0;
    }
#endif
    if (shown_mode != MODE_PLAY) {
#if FLIGHT_MONO
        retro_gfx_clear(RETRO_BLACK);
#endif
        flight_center(0, RETRO_YELLOW, "THISTLE RAID");
    }
    draw_ground();
    draw_plane();
    draw_weapons();
    draw_hud();
}

static void draw_page(void)
{
    char line[40], *at;
    unsigned char middle = FLIGHT_ROWS / 2;
    if (shown_mode == mode) return;
    retro_gfx_clear(RETRO_BLACK);
    flight_center(2, RETRO_YELLOW, "THISTLE RAID");
    if (mode == MODE_TITLE) {
        flight_center(4, RETRO_WHITE, text[TEXT_tagline].line);
        draw_art(ART_plane, FLIGHT_W / 2 - HW * 3 / 2, (short)(middle * 8 - HW * 4));
        draw_art(ART_depot, FLIGHT_W / 2 + HW * 2, (short)(middle * 8 - HW * 3));
        draw_art(ART_hangar, FLIGHT_W / 2 - HW * 5, (short)(middle * 8 - HW));
        flight_center((unsigned char)(FLIGHT_ROWS - 10), RETRO_CYAN, "A D STEER   W S CLIMB DIVE");
        flight_center((unsigned char)(FLIGHT_ROWS - 8), RETRO_CYAN, "R F THROTTLE");
        flight_center((unsigned char)(FLIGHT_ROWS - 6), RETRO_CYAN, "SPACE GUNS  E BOMB  Q QUIT");
        flight_center((unsigned char)(FLIGHT_ROWS - 3), RETRO_LIGHT_GREEN, text[TEXT_start].line);
    } else {
        flight_center(middle - 5, RETRO_WHITE, sortie_names[mission]);
        flight_center(middle - 2, RETRO_WHITE, text[TEXT_brief_one + mission].line);
        at = flight_add(line, "DESTROY ");
        at = flight_add_number(at, quota());
        flight_add(at, " TARGETS AND LAND");
        flight_center(middle, RETRO_ORANGE, line);
        flight_center(middle + 3, RETRO_CYAN, "R TO ROLL, W TO LIFT OFF");
        flight_center(middle + 7, RETRO_LIGHT_GREEN, text[TEXT_start].line);
    }
}

static void thistle_draw(void)
{
    if (mode == MODE_PLAY) draw_play();
    else draw_page();
    shown_mode = mode;
}

int main(void)
{
    unsigned int acts;
    int key, ending_before;
    unsigned char lives_before, done_before, hit_before;
    short bombs_before, ammo_before;
    if (retro_gfx_open("Thistle Raid") != 0) return 1;
    flight_no_pointer();
    thistle_new();
    retro_input_init(&cfg_controls);
    retro_music(1);
    do {
        thistle_draw();
        flight_present();
        retro_input_poll();
        key = retro_input_key();
        acts = retro_input_actions(1);
#ifdef RETRO_TEST_HOOKS
        if (key == 'Z') acts = thistle_pilot();
        if (key == RETRO_QUIT) break;
#else
        if (key == RETRO_QUIT || key == 27) ending = 2;
#endif
        ending_before = ending; lives_before = lives; done_before = done; hit_before = armor;
        bombs_before = bomb_count; ammo_before = ammo;
        thistle_step(acts);
        if (ending >= 0 && ending_before < 0) {
            if (ending == 0) retro_sfx(SFX_JINGLE_HOME_AGAIN);
            else if (ending == 1) retro_sfx(SFX_JINGLE_DOWNED);
        } else if (lives != lives_before || done != done_before) retro_sfx(SFX_EXPLODE);
        else if (armor < hit_before) retro_sfx(SFX_HIT);
        else if (bomb_count < bombs_before) retro_sfx(SFX_BOMB);
        else if (ammo < ammo_before) retro_sfx(SFX_GUNS);
    } while (ending < 0);
    thistle_draw();
    retro_gfx_fill(0, (FLIGHT_ROWS / 2 - 3) * 8, FLIGHT_W, 5 * 8, RETRO_BLACK);
    flight_center(FLIGHT_ROWS / 2 - 2, RETRO_YELLOW, text[ending == 0 ? TEXT_won : ending == 1 ? TEXT_lost : TEXT_quit].line);
    flight_center(FLIGHT_ROWS / 2, RETRO_WHITE, "PRESS A KEY");
    flight_present();
#ifndef RETRO_TEST_HOOKS
    if (ending < 2) {
        for (key = 0; key < 40; ++key) { retro_input_poll(); retro_gfx_present(); }
        do { key = retro_gfx_poll_key(); retro_gfx_present(); } while (key == 0 || key == RETRO_REDRAW);
    }
#endif
    retro_music(0);
    retro_gfx_close();
    return 0;
}
