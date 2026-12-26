/*
 * Tune Deck: the music player of Panels, with a tape deck's display (two reels that turn while it plays, the time, a
 * spectrum of the channels), transport buttons, position and volume bars and a list of every song (*.CTS) next to
 * DWM.EXE. It shares the music engine with the Tracker, so only one of them ever plays.
 *
 * Keys: Enter or Space play the selected song, P pause, S stop, N / B next or previous, R repeat one, + / - volume,
 * Left / Right order, Up / Down choose a song. Mouse: the bars set position and volume; a click selects a song, a second
 * click plays it.
 */
#include <stdio.h>
#include <string.h>

#include "../music/dwm_music.h"
#include "../music/dwm_music_ui.h"
#include "song_data.h"

#define DISPLAY_H 56
#define SEEK_Y 58
#define SEEK_H 9
#define BUTTON_Y 69
#define LIST_Y 92
#define ITEM_H 10
#define BARS 16
#define BUTTONS 6
#define VOLUME_X 172

enum { B_PREVIOUS = 1, B_PLAY, B_PAUSE, B_STOP, B_NEXT, B_REPEAT };

static SongState view;
static int chosen, list_top, turn;
static unsigned char bars[BARS];
static unsigned long seconds;

static int list_rows(int height) { int n = (height - 2) / ITEM_H; return n < 1 ? 1 : n; }

/* The tape deck's digits: seven segments, a bit each: top, upper right, lower right, bottom, lower left, upper left,
 * middle. */
static void digit(const UiCanvas *c, int x, int y, int value, unsigned char colour)
{
    static const unsigned char segments[10] = { 0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F };
    unsigned char s = segments[value % 10];
    if (s & 0x01) ui_fill(c, x + 2, y, 8, 2, colour);
    if (s & 0x02) ui_fill(c, x + 10, y + 2, 2, 8, colour);
    if (s & 0x04) ui_fill(c, x + 10, y + 12, 2, 8, colour);
    if (s & 0x08) ui_fill(c, x + 2, y + 20, 8, 2, colour);
    if (s & 0x10) ui_fill(c, x, y + 12, 2, 8, colour);
    if (s & 0x20) ui_fill(c, x, y + 2, 2, 8, colour);
    if (s & 0x40) ui_fill(c, x + 2, y + 10, 8, 2, colour);
}

static void reel(const UiCanvas *c, int x, int y, int step, unsigned char colour)
{
    /* Three spokes, twelve positions of a turn. */
    static const signed char dx[12] = { 0, 6, 10, 12, 10, 6, 0, -6, -10, -12, -10, -6 };
    int k;
    ui_circle(c, x, y, 14, colour);
    ui_circle(c, x, y, 4, colour);
    for (k = 0; k < 3; ++k) {
        int at = (step + k * 4) % 12;
        ui_line(c, x + dx[at] * 4 / 12, y + dx[(at + 9) % 12] * 4 / 12, x + dx[at], y + dx[(at + 9) % 12], colour);
    }
}

static void paint_display(const UiCanvas *c)
{
    static char text[64];
    int mono = ui_mono(), i, x, loaded = music_current() >= 0;
    unsigned char back = mono ? dwm_theme[DWM_C_TEXT] : 0, ink = mono ? dwm_theme[DWM_C_FACE] : 10;
    unsigned char soft = mono ? dwm_theme[DWM_C_FACE] : 14;
    int spectrum = c->width - BARS * 6 - 4;

    ui_fill(c, 0, 0, c->width, c->height, back);
    reel(c, 18, 21, turn, soft);
    reel(c, 52, 21, (turn + 2) % 12, soft);
    ui_line(c, 18, 36, 52, 36, soft);                        /* the tape */

    digit(c, 76, 8, (int)(seconds / 600 % 6), ink);
    digit(c, 92, 8, (int)(seconds / 60 % 10), ink);
    ui_fill(c, 108, 14, 2, 3, ink);
    ui_fill(c, 108, 22, 2, 3, ink);
    digit(c, 114, 8, (int)(seconds / 10 % 6), ink);
    digit(c, 130, 8, (int)(seconds % 10), ink);
    ui_text(c, 76, 33, music_state() == MUSIC_PLAYING ? "PLAY" : music_state() == MUSIC_PAUSED ? "PAUSE" : "STOP", soft);
    if (music_repeat()) ui_text(c, 122, 33, "REP", soft);

    for (i = 0; i < BARS && spectrum > 150; ++i) {
        int k, height = bars[i] / 2;                          /* 0..64 -> 0..32 */
        for (k = 0; k < height; k += 3)
            ui_fill(c, spectrum + i * 6, 34 - k, 5, 2, mono ? ink : k > 24 ? 9 : k > 17 ? 11 : 10);
        ui_fill(c, spectrum + i * 6, 37, 5, 1, soft);
    }

    if (music_message()[0]) sprintf(text, "%.60s", music_message());
    else if (loaded) sprintf(text, "%d. %.40s", music_current() + 1, music_title(music_current()));
    else sprintf(text, "%s", "No tape in the deck");
    ui_text(c, 4, 46, text, ink);
}

static void paint_bars(const UiCanvas *c)
{
    unsigned char face = dwm_theme[DWM_C_FACE], ink = dwm_theme[DWM_C_TEXT];
    unsigned char fill = ui_mono() ? ink : 4;
    int orders = music_current() >= 0 ? SONG_ORDERS : 1, position;
    static char text[24];
    int width = c->width - 56;                          /* the bar; the order's number follows it */

    ui_fill(c, 0, 0, c->width, c->height, face);
    /* The position in the song's order list, with a knob. */
    ui_fill(c, 2, 1, width, SEEK_H - 2, ink);
    ui_fill(c, 3, 2, width - 2, SEEK_H - 4, face);
    position = (int)((long)(width - 10) * view.order / (orders > 1 ? orders - 1 : 1));
    ui_fill(c, 3, 2, position + 4, SEEK_H - 4, fill);
    ui_fill(c, 3 + position, 0, 8, SEEK_H, ink);
    sprintf(text, "%d/%d", view.order + 1, orders);
    ui_text(c, width + 6, 0, text, ink);
}

static void paint_volume(const UiCanvas *c)
{
    unsigned char face = dwm_theme[DWM_C_FACE], ink = dwm_theme[DWM_C_TEXT];
    int i, lit = music_volume() / 8;
    ui_fill(c, 0, 0, c->width, c->height, face);
    for (i = 0; i < 8; ++i) {
        int h = 4 + i * 2;
        ui_fill(c, i * 8, 19 - h, 6, h, ink);
        if (i >= lit) ui_fill(c, i * 8 + 1, 20 - h, 4, h - 2, face);
    }
}

static void paint_list(const UiCanvas *c)
{
    unsigned char back = ui_mono() ? dwm_theme[DWM_C_FACE] : 15, ink = dwm_theme[DWM_C_TEXT];
    unsigned char bar = ui_mono() ? ink : 4, bar_ink = ui_mono() ? back : 15;
    int count = music_count(), rows = list_rows(c->height), i;
    static char text[64];

    ui_fill(c, 0, 0, c->width, c->height, ink);
    ui_fill(c, 1, 1, c->width - 2, c->height - 2, back);
    if (chosen < list_top) list_top = chosen;
    if (chosen >= list_top + rows) list_top = chosen - rows + 1;
    for (i = 0; i < rows && list_top + i < count; ++i) {
        int at = list_top + i, y = 2 + i * ITEM_H;
        if (at == chosen) ui_fill(c, 2, y - 1, c->width - 8, ITEM_H, bar);
        sprintf(text, "%c%2d %.40s", at == music_current() ? '>' : ' ', at + 1, music_title(at));
        ui_text(c, 4, y, text, at == chosen ? bar_ink : ink);
    }
    if (count > rows) {                                       /* where in the list the window is */
        int length = (c->height - 2) * rows / count, from = (c->height - 2 - length) * list_top / (count - rows);
        ui_fill(c, c->width - 5, 1 + from, 4, length, ink);
    }
}

/* The channels' levels sorted by pitch into bars, falling slowly. */
static void spectrum(void)
{
    int i;
    for (i = 0; i < BARS; ++i) bars[i] = bars[i] > 8 ? (unsigned char)(bars[i] - 8) : 0;
    if (music_state() != MUSIC_PLAYING || music_current() < 0) return;
    for (i = 0; i < SONG_TRACKS; ++i) {
        int band = (view.pitches[i] / 16 - 30) / 4, level = view.levels[i];
        if (!level) continue;
        if (song_instruments[view.instruments[i] < song.instruments ? view.instruments[i] : 0].wave == WAVE_NOISE) band = BARS - 2;
        if (band < 0) band = 0;
        if (band >= BARS) band = BARS - 1;
        if (bars[band] < level) bars[band] = (unsigned char)level;
        if (band > 0 && bars[band - 1] < level / 2) bars[band - 1] = (unsigned char)(level / 2);
        if (band < BARS - 1 && bars[band + 1] < level / 2) bars[band + 1] = (unsigned char)(level / 2);
    }
}

static void play_chosen(void)
{
    if (music_load(chosen)) (void)music_play();
}

void app_deck(void)
{
    static const int icons[BUTTONS] = { DWM_ICON_PREV, DWM_ICON_PLAY, DWM_ICON_PAUSE, DWM_ICON_STOP, DWM_ICON_NEXT,
                                        DWM_ICON_REPEAT };
    const DwmScreen *screen = dwm_screen();
    int width = 320, height = screen->height >= 340 ? 250 : 170, i, last_song = -1, last_order = -1, last_state = -1;
    int frame = 0;
    DwmWindow *window;
    DwmEvent event;
    lv_obj_t *display, *seek, *volume, *list;

    list_top = turn = 0;
    seconds = 0;
    memset(&view, 0, sizeof view);
    memset(bars, 0, sizeof bars);
    window = dwm_open("Tune Deck", width, height);
    if (window == NULL) return;
    music_attach();
    chosen = music_current() < 0 ? 0 : music_current();
    (void)music_count();

    dwm_lock();
    display = ui_area(window, 0, 0, width, DISPLAY_H, paint_display);
    seek = ui_area(window, 0, SEEK_Y, width, SEEK_H, paint_bars);
    for (i = 0; i < BUTTONS; ++i) (void)dwm_icon_button(window, 2 + i * 26, BUTTON_Y, 24, 20, icons[i], i + 1);
    (void)dwm_icon_label(window, VOLUME_X, BUTTON_Y + 4, DWM_ICON_VOLUME, 12);
    volume = ui_area(window, VOLUME_X + 18, BUTTON_Y, 64, 20, paint_volume);
    list = ui_area(window, 0, LIST_Y, width, height - LIST_Y, paint_list);
    dwm_unlock();

    while (dwm_wait(window, &event, 100) != DWM_EV_CLOSE) {
        int action = 0, changed = 0, count = music_count();
        SongState now;

        if (event.type == DWM_EV_COMMAND) {
            action = event.code;
            changed = 1;
        } else if (event.type == DWM_EV_RESIZE) {
            width = event.x;
            height = event.y;
            dwm_lock();
            lv_obj_set_width(display, (lv_coord_t)width);
            lv_obj_set_width(seek, (lv_coord_t)width);
            lv_obj_set_size(list, (lv_coord_t)width, (lv_coord_t)(height > LIST_Y + 12 ? height - LIST_Y : 12));
            dwm_unlock();
            changed = 1;
        } else if (event.type == DWM_EV_CLICK) {
            changed = 1;
            if (event.y >= SEEK_Y && event.y < SEEK_Y + SEEK_H + 1 && music_current() >= 0) {
                if (event.x < width - 54) music_seek((int)((long)event.x * SONG_ORDERS / (width - 54)));
            } else if (event.y >= BUTTON_Y && event.y < BUTTON_Y + 20 && event.x >= VOLUME_X + 18 && event.x < VOLUME_X + 82) {
                music_set_volume(((event.x - VOLUME_X - 18) / 8 + 1) * 8);
            } else if (event.y >= LIST_Y + 1) {
                int at = list_top + (event.y - LIST_Y - 1) / ITEM_H;
                if (at >= 0 && at < count) {
                    if (at == chosen) play_chosen();
                    else chosen = at;
                }
            }
        } else if (event.type == DWM_EV_KEY) {
            int key = event.code;
            changed = 1;
            if (key == DWM_KEY_UP && count) chosen = (chosen + count - 1) % count;
            else if (key == DWM_KEY_DOWN && count) chosen = (chosen + 1) % count;
            else if (key == 13 || key == ' ') play_chosen();
            else if (key == 'p' || key == 'P') action = B_PAUSE;
            else if (key == 's' || key == 'S') action = B_STOP;
            else if (key == 'n' || key == 'N') action = B_NEXT;
            else if (key == 'b' || key == 'B') action = B_PREVIOUS;
            else if (key == 'r' || key == 'R') action = B_REPEAT;
            else if (key == '+' || key == '=') music_set_volume(music_volume() + 8);
            else if (key == '-') music_set_volume(music_volume() - 8);
            else if (key == DWM_KEY_LEFT) music_seek(view.order - 1);
            else if (key == DWM_KEY_RIGHT) music_seek(view.order + 1);
        }

        switch (action) {
        case B_PREVIOUS: music_step(-1); break;
        case B_PLAY:
            if (music_state() == MUSIC_PAUSED) music_pause();
            else if (music_current() != chosen) play_chosen();
            else (void)music_play();
            break;
        case B_PAUSE: music_pause(); break;
        case B_STOP: music_stop(); break;
        case B_NEXT: music_step(1); break;
        case B_REPEAT: music_set_repeat(!music_repeat()); break;
        }

        (void)music_view(&now);
        dwm_lock();
        view = now;
        /* The list follows the song that plays. */
        if (music_current() != last_song) {
            last_song = music_current();
            if (last_song >= 0) chosen = last_song;
            changed = 1;
        }
        if (music_state() == MUSIC_PLAYING) {
            turn = (turn + 1) % 12;
            seconds = music_seconds();
        } else if (music_state() == MUSIC_STOPPED) {
            seconds = 0;
        }
        spectrum();
        /* A slow machine: the reels and bars every other pass, the rest only when it changes. */
        if (changed || music_state() != last_state || (music_state() == MUSIC_PLAYING && ++frame % 2 == 0))
            lv_obj_invalidate(display);
        if (changed || now.order != last_order) lv_obj_invalidate(seek);
        if (changed) {
            lv_obj_invalidate(volume);
            lv_obj_invalidate(list);
        }
        last_order = now.order;
        last_state = music_state();
        dwm_unlock();
    }
}
