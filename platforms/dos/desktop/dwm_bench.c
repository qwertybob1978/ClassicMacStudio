/*
 * Drawing times of the desktop, for test scripts (DWM /s FILE):
 *
 *   settle N     wait until nothing has been drawn for N ticks
 *   mark LABEL   append to BENCH.TXT how long after the previous mark the last drawing ended, and how much was drawn
 *
 * Both work with whatever renderer is in place, so they compare builds.
 */
#include <stdio.h>
#include <string.h>

#include "FreeRTOS.h"
#include "task.h"
#include "lvgl.h"
#include "dwm_internal.h"
#include "dwm_bench.h"

static unsigned long mark_time, last_time, pixels;
static unsigned long render_start, render_time;
static TickType_t last_tick;
static unsigned refreshes, presents;
static int installed;

/* Counts of dwm_run_time_counter (16 PIT counts, 13.41 microseconds) as milliseconds. */
static unsigned long milliseconds(unsigned long counts) { return counts / 7457UL * 100UL + counts % 7457UL * 100UL / 7457UL; }

static void drawn(void)
{
    last_time = dwm_run_time_counter();
    last_tick = xTaskGetTickCount();
}

static void on_start(lv_disp_drv_t *driver)
{
    (void)driver;
    render_start = dwm_run_time_counter();
}

static void on_done(lv_disp_drv_t *driver, uint32_t time, uint32_t count)
{
    (void)driver;
    (void)time;
    drawn();
    render_time += last_time - render_start;
    pixels += count;
    ++refreshes;
}

/* A program drew its surface straight to the screen. */
void dwm_bench_presented(void)
{
    if (!installed) return;
    drawn();
    ++presents;
}

static void install(void)
{
    lv_disp_t *display = lv_disp_get_default();
    if (installed || display == NULL) return;
    installed = 1;
    display->driver->render_start_cb = on_start;
    display->driver->monitor_cb = on_done;
    mark_time = 0;                          /* the first mark measures from the start of the desktop */
    drawn();
}

int dwm_bench_settled(unsigned ticks)
{
    install();
    return (TickType_t)(xTaskGetTickCount() - last_tick) >= (TickType_t)ticks;
}

void dwm_bench_mark(const char *label)
{
    FILE *file;
    install();
    vTaskSuspendAll();
    file = fopen("BENCH.TXT", "a");
    if (file != NULL) {
        fprintf(file, "%-12s latency_ms=%lu render_ms=%lu refreshes=%u pixels=%lu presents=%u\n", label,
                milliseconds(last_time - mark_time), milliseconds(render_time), refreshes, pixels, presents);
        fclose(file);
    }
    (void)xTaskResumeAll();
    mark_time = last_time = dwm_run_time_counter();
    last_tick = xTaskGetTickCount();
    render_time = pixels = 0;
    refreshes = presents = 0;
}
