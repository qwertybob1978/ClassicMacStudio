/*
 * Stopwatch: an LVGL timer counts tenths of a second; three buttons start/stop, take a lap and reset.
 * Controls in form order: time, Start, Lap, Reset, three lap lines.
 */
#include "lvgl.h"

static lv_obj_t *time_label, *start_label, *lap_label[3];
static uint32_t elapsed, started_at, lap_times[3];
static int running, laps;

static uint32_t now(void)
{
    return running ? elapsed + lv_tick_elaps(started_at) : elapsed;
}

static void show_time(lv_obj_t *label, const char *prefix, uint32_t ms)
{
    lv_label_set_text_fmt(label, "%s%02d:%02d.%d", prefix,
        (int)(ms / 60000u), (int)(ms / 1000u % 60u), (int)(ms / 100u % 10u));
}

static void show_laps(void)
{
    static const char *const name[3] = { "Lap 1  ", "Lap 2  ", "Lap 3  " };
    int i;
    for (i = 0; i < 3; i++) {
        if (i < laps) show_time(lap_label[i], name[i], lap_times[i]);
        else lv_label_set_text(lap_label[i], "");
    }
}

static void on_tick(lv_timer_t *timer)
{
    (void)timer;
    if (running) show_time(time_label, "", now());
}

void OnStartClick(void)
{
    if (running) elapsed = now();
    else started_at = lv_tick_get();
    running = !running;
    lv_label_set_text(start_label, running ? "Stop" : "Start");
    show_time(time_label, "", now());
}

void OnLapClick(void)
{
    if (!running) return;
    if (laps == 3) { lap_times[0] = lap_times[1]; lap_times[1] = lap_times[2]; laps = 2; }
    lap_times[laps++] = now();
    show_laps();
}

void OnResetClick(void)
{
    running = laps = 0;
    elapsed = 0;
    lv_label_set_text(start_label, "Start");
    show_time(time_label, "", 0);
    show_laps();
}

void form_ready(void)
{
    lv_obj_t *screen = lv_scr_act();
    int i;
    time_label = lv_obj_get_child(screen, 0);
    start_label = lv_obj_get_child(lv_obj_get_child(screen, 1), 0);
    for (i = 0; i < 3; i++) lap_label[i] = lv_obj_get_child(screen, 4 + i);
    lv_timer_create(on_tick, 100, NULL);
    OnResetClick();
}
