/*
 * Task Manager: every FreeRTOS task with its state, priority, share of the processor since the last look and unused
 * stack, plus memory and expanded memory. Up/Down (or a click) select, End task (or Delete) closes a program, Switch to
 * (or Enter) brings its window to the front.
 */
#include <stdio.h>
#include <string.h>
#include "FreeRTOS.h"
#include "task.h"
#include "../dwm_internal.h"

#define ROWS 11
#define ROW_H 10
#define LIST_Y 14
#define WIDTH 374
#define HEIGHT (LIST_Y + ROWS * ROW_H + 48)

static const char *const states[] = { "running", "ready", "blocked", "stopped", "ended", "?" };

void app_taskman(void)
{
    static TaskStatus_t status[ROWS];
    static unsigned long last_time[ROWS];
    static TaskHandle_t last_handle[ROWS];
    DwmWindow *window = dwm_open("Task Manager", WIDTH, HEIGHT);
    DwmEvent event;
    void *rows[ROWS], *memory_label, *cpu_label;
    unsigned long total = 0, previous_total = 0, idle_share = 0;
    UBaseType_t count = 0, i, j;
    TaskHandle_t selected = NULL;
    TickType_t shown = 0;
    int refresh = 1, position = 0;
    char text[64];

    if (window == NULL) return;
    memset(last_handle, 0, sizeof last_handle);
    dwm_lock();
    dwm_label(window, 4, 3, "Task        State    Pri  CPU% Stack");
    for (i = 0; i < ROWS; ++i) rows[i] = dwm_label(window, 4, LIST_Y + (int)i * ROW_H, "");
    memory_label = dwm_label(window, 4, LIST_Y + ROWS * ROW_H + 2, "");
    cpu_label = dwm_label(window, 4, LIST_Y + ROWS * ROW_H + 14, "");
    dwm_button(window, 4, HEIGHT - 18, 80, 15, "End task", 1);
    dwm_button(window, 92, HEIGHT - 18, 80, 15, "Switch to", 2);
    dwm_unlock();

    for (;;) {
        if (refresh || (TickType_t)(xTaskGetTickCount() - shown) >= configTICK_RATE_HZ) {
            unsigned long times[ROWS], span;
            unsigned pages, free_pages, frame;
            shown = xTaskGetTickCount();
            refresh = 0;
            count = uxTaskGetSystemState(status, ROWS, &total);
            /* The list keeps the order in which the tasks were created. */
            for (i = 1; i < count; ++i) {
                TaskStatus_t item = status[i];
                for (j = i; j > 0 && status[j - 1].xTaskNumber > item.xTaskNumber; --j) status[j] = status[j - 1];
                status[j] = item;
            }
            span = total - previous_total;
            previous_total = total;
            for (i = 0; i < count; ++i) {
                unsigned long before = 0;
                for (j = 0; j < ROWS; ++j)
                    if (last_handle[j] == status[i].xHandle) before = last_time[j];
                times[i] = status[i].ulRunTimeCounter - before;
                if (status[i].xHandle == xTaskGetIdleTaskHandle() && span)
                    idle_share = times[i] / (span / 100UL + 1UL);
            }
            position = -1;
            dwm_lock();
            for (i = 0; i < ROWS; ++i) {
                text[0] = 0;
                if (i < count) {
                    unsigned long share = span ? times[i] / (span / 100UL + 1UL) : 0;
                    if (status[i].xHandle == selected) position = (int)i;
                    sprintf(text, "%c%-11s %-8s %3u %4lu %6u", status[i].xHandle == selected ? '>' : ' ',
                            status[i].pcTaskName, states[status[i].eCurrentState > 4 ? 5 : status[i].eCurrentState],
                            status[i].uxCurrentPriority, share, status[i].usStackHighWaterMark);
                }
                dwm_set_text(rows[i], text);
            }
            dwm_ems_status(&pages, &free_pages, &frame);
            if (dwm_ems_present())
                sprintf(text, "Free %luK  EMS %u of %uK free", dwm_free_memory() / 1024UL, free_pages * 16, pages * 16);
            else
                sprintf(text, "Free %luK  no expanded memory", dwm_free_memory() / 1024UL);
            dwm_set_text(memory_label, text);
            sprintf(text, "%u tasks, processor %lu%% busy", count, idle_share > 100 ? 0UL : 100UL - idle_share);
            dwm_set_text(cpu_label, text);
            dwm_unlock();
            for (i = 0; i < ROWS; ++i) {
                last_handle[i] = i < count ? status[i].xHandle : NULL;
                last_time[i] = i < count ? status[i].ulRunTimeCounter : 0;
            }
        }
        (void)dwm_wait(window, &event, 200);
        if (event.type == DWM_EV_CLOSE) break;
        if (event.type == DWM_EV_CLICK && event.y >= LIST_Y && event.y < LIST_Y + ROWS * ROW_H) {
            i = (UBaseType_t)((event.y - LIST_Y) / ROW_H);
            if (i < count) selected = status[i].xHandle;
            refresh = 1;
        } else if (event.type == DWM_EV_KEY && (event.code == DWM_KEY_UP || event.code == DWM_KEY_DOWN) && count) {
            position += event.code == DWM_KEY_UP ? -1 : 1;
            if (position < 0) position = (int)count - 1;
            if (position >= (int)count) position = 0;
            selected = status[position].xHandle;
            refresh = 1;
        } else {
            int command = event.type == DWM_EV_COMMAND ? event.code
                          : event.type == DWM_EV_KEY && event.code == 13 ? 2
                          : event.type == DWM_EV_KEY && event.code == 0x153 ? 1 : 0;
            if (command == 0) continue;
            dwm_lock();
            for (i = 0; i < DWM_MAX_TASKS; ++i)
                if (dwm_slots[i].app != NULL && dwm_slots[i].task == selected) {
                    if (command == 1) dwm_end(&dwm_slots[i]);
                    else dwm_focus(dwm_slots[i].window);
                    break;
                }
            if (i == DWM_MAX_TASKS) dwm_message("That task belongs to the system.");
            dwm_unlock();
            refresh = 1;
        }
    }
}
