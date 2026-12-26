/*
 * Tracker: the DOS tracker in a window. It shows the pattern that is playing with one column a channel, level meters
 * over them and transport buttons; the sequencer and the sound card drivers are the DOS tracker's own, through the
 * music engine that Tune Deck shares.
 *
 * Keys: Space play or pause, S stop, N / B next or previous song, + / - order, Left / Right channels, 1-9 0 mute,
 * L the list of songs (Up, Down, Enter, Esc), < / > volume. Mouse: a channel's head mutes it, a song in the list plays it.
 */
#include <stdio.h>
#include <string.h>

#include "../music/dwm_music.h"
#include "../music/dwm_music_ui.h"
#include "song_data.h"

#define BUTTONS 9
#define TOOLBAR_H 22
#define HEAD_Y 10                 /* in the view: under the status line */
#define ROWS_Y 34
#define ROW_H 9
#define CHANNEL_W 88
#define NUMBER_W 24
#define LINE_MAX (3 + 11 * 8 + 1)

enum { B_PREVIOUS = 1, B_PLAY, B_STOP, B_NEXT, B_ORDER_DOWN, B_ORDER_UP, B_LEFT, B_RIGHT, B_LIST };

static SongState view;            /* what the window shows: written by the program, read when it is drawn */
static int first_channel, listing, chosen, list_top;

static int channels_shown(int width)
{
    int n = (width - NUMBER_W) / CHANNEL_W;
    return n < 1 ? 1 : n > 8 ? 8 : n;
}

static void colours(unsigned char *back, unsigned char *ink, unsigned char *dim, unsigned char *bar, unsigned char *bar_ink)
{
    if (ui_mono()) {
        *back = dwm_theme[DWM_C_FACE];
        *ink = *dim = dwm_theme[DWM_C_TEXT];
        *bar = dwm_theme[DWM_C_TEXT];
        *bar_ink = dwm_theme[DWM_C_FACE];
    } else {
        *back = 0;                /* black */
        *ink = 7;                 /* silver */
        *dim = 6;                 /* teal */
        *bar = 4;                 /* navy */
        *bar_ink = 15;
    }
}

static void paint_list(const UiCanvas *c, int rows, unsigned char ink, unsigned char bar, unsigned char bar_ink)
{
    int i, count = music_count();
    if (chosen < list_top) list_top = chosen;
    if (chosen >= list_top + rows) list_top = chosen - rows + 1;
    for (i = 0; i < rows && list_top + i < count; ++i) {
        int y = HEAD_Y + 2 + i * ROW_H, at = list_top + i;
        if (at == chosen) ui_fill(c, 0, y, c->width, ROW_H, bar);
        ui_text(c, 8, y, at == music_current() ? ">" : " ", at == chosen ? bar_ink : ink);
        ui_text(c, 24, y, music_title(at), at == chosen ? bar_ink : ink);
    }
    if (!count) ui_text(c, 8, HEAD_Y + 2, music_message(), ink);
}

static void paint(const UiCanvas *c)
{
    static char line[LINE_MAX];
    unsigned char back, ink, dim, bar, bar_ink;
    int shown = channels_shown(c->width), rows = (c->height - ROWS_Y) / ROW_H, i, k, song_loaded = music_current() >= 0;

    colours(&back, &ink, &dim, &bar, &bar_ink);
    ui_fill(c, 0, 0, c->width, c->height, back);
    if (music_message()[0])
        sprintf(line, "%.60s", music_message());
    else
        sprintf(line, "ORD %02X/%02X PAT %02X ROW %02X SPD %02X %lu:%02lu %.40s", view.order, song_loaded ? SONG_ORDERS : 0,
                view.pattern, view.row, view.speed, music_seconds() / 60, music_seconds() % 60,
                music_state() == MUSIC_PAUSED ? "PAUSED" : music_device());
    ui_text(c, 2, 1, line, ink);

    if (listing) {
        paint_list(c, (c->height - HEAD_Y - 2) / ROW_H, ink, bar, bar_ink);
        return;
    }
    if (!song_loaded) {
        ui_text(c, 8, ROWS_Y, music_message()[0] ? music_message() : "No song loaded. L lists them.", ink);
        return;
    }

    for (i = 0; i < shown && first_channel + i < SONG_TRACKS; ++i) {
        int channel = first_channel + i, x = NUMBER_W + i * CHANNEL_W, level = view.levels[channel];
        int length = (level * (CHANNEL_W - 10)) / 64;
        sprintf(line, "%2d %.7s", channel + 1, view.muted[channel] ? "(muted)" : song_track_names[channel]);
        ui_text(c, x + 2, HEAD_Y + 2, line, dim);
        /* The meter: a frame, filled with green, then yellow, then red. */
        ui_fill(c, x + 2, HEAD_Y + 12, CHANNEL_W - 6, 10, dim);
        ui_fill(c, x + 3, HEAD_Y + 13, CHANNEL_W - 8, 8, back);
        if (length > CHANNEL_W - 10) length = CHANNEL_W - 10;
        if (ui_mono()) {
            for (k = 0; k + 3 <= length; k += 4) ui_fill(c, x + 4 + k, HEAD_Y + 14, 3, 6, ink);
        } else {
            int green = (CHANNEL_W - 10) * 6 / 10, yellow = (CHANNEL_W - 10) * 85 / 100;
            ui_fill(c, x + 4, HEAD_Y + 14, length < green ? length : green, 6, 10);
            if (length > green) ui_fill(c, x + 4 + green, HEAD_Y + 14, (length < yellow ? length : yellow) - green, 6, 11);
            if (length > yellow) ui_fill(c, x + 4 + yellow, HEAD_Y + 14, length - yellow, 6, 9);
        }
    }

    for (i = 0; i < rows; ++i) {
        int row = view.row - rows / 2 + i, y = ROWS_Y + i * ROW_H, current = i == rows / 2;
        char *to = line;
        unsigned char colour = current ? bar_ink : ui_mono() || (row & 3) == 0 ? (ui_mono() ? ink : 15) : ink;
        if (current) ui_fill(c, 0, y, c->width, ROW_H, bar);
        if (row < 0 || row >= music_rows(view.pattern)) continue;
        sprintf(to, "%02X ", row);
        to += 3;
        for (k = 0; k < shown && first_channel + k < SONG_TRACKS; ++k) {
            format_cell(to, music_cell(view.pattern, row, first_channel + k));
            to[10] = ' ';
            to += 11;
        }
        *to = 0;
        ui_text(c, 2, y, line, colour);
    }
    for (i = 0; i < shown && first_channel + i < SONG_TRACKS; ++i)
        ui_fill(c, NUMBER_W - 2 + i * CHANNEL_W, HEAD_Y, 1, c->height - HEAD_Y, dim);
}

static void redraw(lv_obj_t *area)
{
    dwm_lock();
    lv_obj_invalidate(area);
    dwm_unlock();
}

static void open_list(void)
{
    listing = 1;
    chosen = music_current() < 0 ? 0 : music_current();
    list_top = 0;
}

static void play_chosen(void)
{
    listing = 0;
    if (music_load(chosen)) (void)music_play();
}

void app_tracker(void)
{
    static const int icons[BUTTONS] = { DWM_ICON_PREV, DWM_ICON_PLAY, DWM_ICON_STOP, DWM_ICON_NEXT, DWM_ICON_PAGE_UP,
                                        DWM_ICON_PAGE_DOWN, DWM_ICON_LEFT, DWM_ICON_RIGHT, DWM_ICON_DECK };
    const DwmScreen *screen = dwm_screen();
    int height = screen->height - screen->menu_height - 16, i, shown_state = -1, client_width = 560, client_height;
    DwmWindow *window;
    DwmEvent event;
    lv_obj_t *area;
    void *buttons[BUTTONS];
    unsigned long last_ticks = 0;

    first_channel = listing = 0;
    memset(&view, 0, sizeof view);
    if (height > 300) height = 300;
    client_height = height;
    window = dwm_open("Tracker", client_width, height);
    if (window == NULL) return;
    music_attach();
    if (music_current() < 0 && music_count() > 0) (void)music_load(0);

    dwm_lock();
    for (i = 0; i < BUTTONS; ++i) buttons[i] = dwm_icon_button(window, 2 + i * 22 + (i / 4) * 4, 1, 20, 20, icons[i], i + 1);
    area = ui_area(window, 0, TOOLBAR_H, client_width, client_height - TOOLBAR_H, paint);
    (void)music_view(&view);
    dwm_unlock();

    while (dwm_wait(window, &event, 60) != DWM_EV_CLOSE) {
        int action = 0, changed = 0;
        unsigned long ticks;
        SongState now;

        if (event.type == DWM_EV_COMMAND) {
            action = event.code;
            changed = 1;
        } else if (event.type == DWM_EV_RESIZE) {
            client_width = event.x;
            client_height = event.y;
            dwm_lock();
            lv_obj_set_size(area, (lv_coord_t)client_width, (lv_coord_t)(client_height > TOOLBAR_H ? client_height - TOOLBAR_H : 1));
            dwm_unlock();
            changed = 1;
        } else if (event.type == DWM_EV_CLICK) {
            int x = event.x, y = event.y - TOOLBAR_H;
            if (listing && y >= HEAD_Y + 2) {
                int at = list_top + (y - HEAD_Y - 2) / ROW_H;
                if (at >= 0 && at < music_count()) { chosen = at; play_chosen(); }
                changed = 1;
            } else if (y >= HEAD_Y && y < ROWS_Y && x >= NUMBER_W) {
                music_toggle_mute(first_channel + (x - NUMBER_W) / CHANNEL_W);
                changed = 1;
            }
        } else if (event.type == DWM_EV_KEY) {
            int key = event.code;
            changed = 1;
            if (listing) {
                int count = music_count();
                if (key == DWM_KEY_UP && count) chosen = (chosen + count - 1) % count;
                else if (key == DWM_KEY_DOWN && count) chosen = (chosen + 1) % count;
                else if (key == 13) play_chosen();
                else if (key == 27 || key == 'l' || key == 'L') listing = 0;
            }
            else if (key == ' ') action = B_PLAY;
            else if (key == 's' || key == 'S') action = B_STOP;
            else if (key == 'n' || key == 'N') action = B_NEXT;
            else if (key == 'b' || key == 'B') action = B_PREVIOUS;
            else if (key == '+' || key == '=') action = B_ORDER_UP;
            else if (key == '-') action = B_ORDER_DOWN;
            else if (key == DWM_KEY_LEFT) action = B_LEFT;
            else if (key == DWM_KEY_RIGHT) action = B_RIGHT;
            else if (key == 'l' || key == 'L') action = B_LIST;
            else if (key == '<' || key == ',') music_set_volume(music_volume() - 8);
            else if (key == '>' || key == '.') music_set_volume(music_volume() + 8);
            else if (key >= '1' && key <= '9') music_toggle_mute(key - '1');
            else if (key == '0') music_toggle_mute(9);
        }

        switch (action) {
        case B_PREVIOUS: music_step(-1); break;
        case B_PLAY:
            if (music_state() == MUSIC_STOPPED) (void)music_play();
            else music_pause();
            break;
        case B_STOP: music_stop(); break;
        case B_NEXT: music_step(1); break;
        case B_ORDER_DOWN: music_seek(view.order - 1); break;
        case B_ORDER_UP: music_seek(view.order + 1); break;
        case B_LEFT: if (first_channel > 0) --first_channel; break;
        case B_RIGHT:
            if (music_current() >= 0 && first_channel + channels_shown(client_width) < SONG_TRACKS) ++first_channel;
            break;
        case B_LIST: if (listing) listing = 0; else open_list(); break;
        }
        if (music_current() >= 0 && first_channel >= SONG_TRACKS) first_channel = 0;

        ticks = music_view(&now);
        if (changed || ticks != last_ticks || music_state() != shown_state) {
            /* Rows and meters: drawn again when something in them moved. */
            int moved = changed || now.row != view.row || now.order != view.order || music_state() != shown_state ||
                        memcmp(now.levels, view.levels, sizeof now.levels) != 0;
            last_ticks = ticks;
            dwm_lock();
            view = now;
            if (music_state() != shown_state) {
                shown_state = music_state();
                ui_button_icon(buttons[B_PLAY - 1], shown_state == MUSIC_PLAYING ? DWM_ICON_PAUSE : DWM_ICON_PLAY);
            }
            dwm_unlock();
            if (moved && (!listing || changed)) redraw(area);
        }
    }
}
