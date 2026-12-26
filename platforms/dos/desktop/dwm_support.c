/*
 * Settings (DWM.CFG) and test scripts. "DWM /s FILE" plays a script of one command per line, so the desktop can be
 * driven and checked in an emulator without a person at the keyboard:
 *
 *   wait N            N clock ticks (72 per second)
 *   key NAME|NUMBER   a key: up down left right enter esc f6 f9 f10 altf4, a single character, or a BIOS code
 *   click X Y         press the left button there and let go
 *   move X Y          move the pointer there without a button
 *   drag X1 Y1 X2 Y2
 *   dump FILE         the screen as a PBM picture
 *   stats FILE        tasks, memory and sound as text
 *   quit              close the programs and return to DOS
 *   settle N, mark L  drawing times, see dwm_bench.c
 */
#ifndef __amigaos__
#include <conio.h>
#include <dos.h>
#include <i86.h>
#endif
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include "gui.h"
#include "dwm_internal.h"
#include "dwm_video.h"
#include "dwm_bench.h"
#ifndef __amigaos__
#include "dwm_video.h"
#endif

static FILE *script;
static TickType_t script_until;
static int script_waiting;
static unsigned script_settle;
#define DRAG_HOLD 12     /* passes held still at the start: LVGL looks at the pointer every 55 ms */

static int drag_button;
static int mouse_steps;                       /* remaining ticks of a click or drag */
static int drag_x1, drag_y1, drag_x2, drag_y2, drag_total;

void dwm_settings_load(void)
{
    FILE *file = fopen("DWM.CFG", "r");
    char line[64];
    int i;
    dwm_settings.sound_card = -1;
    strcpy(dwm_settings.music_card, "blaster");
    dwm_settings.music_port = 0;
    dwm_settings.music_irq = dwm_settings.music_dma = -1;
    dwm_settings.music_rate = 0;
    for (i = 0; i < DWM_COLOURS; ++i) dwm_settings.colour[i] = -1;
    if (file == NULL) return;
    while (fgets(line, sizeof line, file) != NULL) {
        if (strncmp(line, "clock12=", 8) == 0) dwm_settings.clock12 = atoi(line + 8);
        else if (strncmp(line, "sound=", 6) == 0) dwm_settings.sound = atoi(line + 6);
        else if (strncmp(line, "pattern=", 8) == 0) dwm_settings.pattern = atoi(line + 8);
        else if (strncmp(line, "card=", 5) == 0) dwm_settings.sound_card = atoi(line + 5);
        else if (strncmp(line, "music=", 6) == 0) sscanf(line + 6, "%13s", dwm_settings.music_card);
        else if (strncmp(line, "port=", 5) == 0) dwm_settings.music_port = (int)strtol(line + 5, NULL, 16);
        else if (strncmp(line, "irq=", 4) == 0) dwm_settings.music_irq = atoi(line + 4);
        else if (strncmp(line, "dma=", 4) == 0) dwm_settings.music_dma = atoi(line + 4);
        else if (strncmp(line, "rate=", 5) == 0) dwm_settings.music_rate = atoi(line + 5);
        else if (strncmp(line, "video=", 6) == 0) sscanf(line + 6, "%11s", dwm_settings.video);
        else if (strncmp(line, "scheme=", 7) == 0) dwm_settings.scheme = atoi(line + 7);
        else {
            for (i = 0; i < DWM_COLOURS; ++i) {
                size_t length = strlen(dwm_colour_keys[i]);
                if (strncmp(line, dwm_colour_keys[i], length) == 0 && line[length] == '=')
                    dwm_settings.colour[i] = atoi(line + length + 1) & 255;
            }
        }
    }
    fclose(file);
}

void dwm_settings_save(void)
{
    FILE *file;
    vTaskSuspendAll();                        /* DOS is not re-entrant */
    file = fopen("DWM.CFG", "w");
    if (file != NULL) {
        fprintf(file, "clock12=%d\nsound=%d\npattern=%d\ncard=%d\nvideo=%s\n", dwm_settings.clock12, dwm_settings.sound,
                dwm_settings.pattern, dwm_settings.sound_card, dwm_settings.video);
        fprintf(file, "scheme=%d\n", dwm_settings.scheme);
        fprintf(file, "music=%s\nport=%x\nirq=%d\ndma=%d\nrate=%d\n", dwm_settings.music_card, dwm_settings.music_port,
                dwm_settings.music_irq, dwm_settings.music_dma, dwm_settings.music_rate);
        {
            int i;
            for (i = 0; i < DWM_COLOURS; ++i)
                if (dwm_settings.colour[i] >= 0) fprintf(file, "%s=%d\n", dwm_colour_keys[i], dwm_settings.colour[i]);
        }
        fclose(file);
    }
    (void)xTaskResumeAll();
}

static void dump_screen(const char *name)
{
    static unsigned char pixels[DWM_VIDEO_MAX_WIDTH], line[DWM_VIDEO_MAX_WIDTH * 3];
    FILE *file;
    int colour = dwm_video_depth() != 1;
    unsigned short x, y, i;
    vTaskSuspendAll();
    file = fopen(name, "wb");
    if (file != NULL) {
        fprintf(file, colour ? "P6\n%u %u\n63\n" : "P4\n%u %u\n", dwm_video_width, dwm_video_height);
        for (y = 0; y < dwm_video_height; ++y) {
            dwm_video_read_indices(y, gui_visible_page(), pixels);
            if (colour) {
                for (x = 0; x < dwm_video_width; ++x)
                    for (i = 0; i < 3; ++i) line[x * 3 + i] = dwm_palette[pixels[x] * 3 + i];
                fwrite(line, 1, dwm_video_width * 3, file);
            } else {
                memset(line, 0, dwm_video_width / 8);
                for (x = 0; x < dwm_video_width; ++x)
                    if (!pixels[x]) line[x >> 3] |= (unsigned char)(0x80 >> (x & 7));   /* PBM: 1 is black */
                fwrite(line, 1, dwm_video_width / 8, file);
            }
        }
        fclose(file);
    }
    (void)xTaskResumeAll();
}

static const char *const state_names[] = { "run", "ready", "blocked", "suspended", "deleted", "?" };

static void write_stats(const char *name)
{
    static TaskStatus_t status[DWM_MAX_TASKS + 4];
    unsigned long total = 0, free_bytes = dwm_free_memory();
    unsigned pages = 0, free_pages = 0, frame = 0;
    UBaseType_t count, i;
    FILE *file;

    count = uxTaskGetSystemState(status, DWM_MAX_TASKS + 4, &total);
    dwm_ems_status(&pages, &free_pages, &frame);
    vTaskSuspendAll();
    file = fopen(name, "w");
    if (file != NULL) {
        fprintf(file, "tasks=%u ticks=%u total_run_time=%lu\n", count, xTaskGetTickCount(), total);
        for (i = 0; i < count; ++i)
            fprintf(file, "task %-11s state=%s priority=%u run_time=%lu stack_free=%u\n", status[i].pcTaskName,
                    state_names[status[i].eCurrentState > 4 ? 5 : status[i].eCurrentState],
                    status[i].uxCurrentPriority, status[i].ulRunTimeCounter, status[i].usStackHighWaterMark);
        for (i = 0; i < DWM_MAX_TASKS; ++i)
            if (dwm_slots[i].app != NULL)
                fprintf(file, "program %s heap=%lu ems=%lu handle=%d\n", dwm_slots[i].app->id, dwm_slots[i].heap_bytes,
                        dwm_slots[i].ems_used, dwm_slots[i].ems_handle);
        fprintf(file, "free_memory=%lu\nems=%d pages=%u free=%u frame=%04X\nsound=%s\n", free_bytes, dwm_ems_present(),
                pages, free_pages, frame, dwm_sound_name(dwm_settings.sound_card));
#ifndef __amigaos__
        fprintf(file, "accelerated=%d\n", dwm_video_accelerated());
#endif
        if (dwm_music_report != NULL) dwm_music_report(file);
        fclose(file);
    }
    (void)xTaskResumeAll();
}

static int key_code(const char *word)
{
    static const struct { const char *name; int code; } keys[] = {
        { "up", DWM_KEY_UP }, { "down", DWM_KEY_DOWN }, { "left", DWM_KEY_LEFT }, { "right", DWM_KEY_RIGHT },
        { "enter", 13 }, { "esc", 27 }, { "space", ' ' }, { "tab", 9 }, { "f6", DWM_KEY_F6 }, { "f9", DWM_KEY_F9 },
        { "f10", DWM_KEY_F10 }, { "altf4", DWM_KEY_ALT_F4 } };
    int i;
    for (i = 0; i < (int)(sizeof keys / sizeof keys[0]); ++i)
        if (stricmp(word, keys[i].name) == 0) return keys[i].code;
    return word[1] == 0 ? (unsigned char)word[0] : (int)strtol(word, NULL, 0);
}

void dwm_script_open(const char *path)
{
    script = fopen(path, "r");
}

void dwm_script_close(void)
{
    if (script != NULL) fclose(script);
    script = NULL;
}

/* One step per shell pass. */
void dwm_script_step(void)
{
    char line[96], command[12], word[64];
    GuiMouseState mouse;
    int a, b, c, d;

    if (script == NULL) return;
    if (mouse_steps > 0) {
        int done, moving = drag_total - DRAG_HOLD - 8;       /* hold, move, hold at the end, let go */
        --mouse_steps;
        done = drag_total - mouse_steps - DRAG_HOLD;
        if (done < 0 || moving <= 0) done = 0;
        else if (done > moving) done = moving;
        mouse.x = (unsigned short)(moving > 0 ? drag_x1 + (long)(drag_x2 - drag_x1) * done / moving : drag_x2);
        mouse.y = (unsigned short)(moving > 0 ? drag_y1 + (long)(drag_y2 - drag_y1) * done / moving : drag_y2);
        mouse.buttons = drag_button && mouse_steps > 4 ? GUI_MOUSE_LEFT : 0;
        gui_mouse_inject(&mouse);
        return;
    }
    if (script_settle) {
        if (!dwm_bench_settled(script_settle)) return;
        script_settle = 0;
    }
    if (script_waiting) {
        if ((TickType_t)(script_until - xTaskGetTickCount()) < 0x8000U && script_until != xTaskGetTickCount()) return;
        script_waiting = 0;
    }
    vTaskSuspendAll();
    a = fgets(line, sizeof line, script) != NULL;
    (void)xTaskResumeAll();
    if (!a) {
        dwm_script_close();
        return;
    }
    if (sscanf(line, "%11s", command) != 1 || command[0] == '#') return;
    if (strcmp(command, "wait") == 0 && sscanf(line, "%*s %d", &a) == 1) {
        script_until = (TickType_t)(xTaskGetTickCount() + a);
        script_waiting = 1;
    } else if (strcmp(command, "settle") == 0 && sscanf(line, "%*s %d", &a) == 1) {
        script_settle = (unsigned)a;
    } else if (strcmp(command, "mark") == 0 && sscanf(line, "%*s %63s", word) == 1) {
        dwm_bench_mark(word);
    } else if (strcmp(command, "key") == 0 && sscanf(line, "%*s %63s", word) == 1) {
        dwm_key(key_code(word));
    } else if (strcmp(command, "click") == 0 && sscanf(line, "%*s %d %d", &a, &b) == 2) {
        drag_x1 = drag_x2 = a;
        drag_y1 = drag_y2 = b;
        mouse_steps = drag_total = 16;
        drag_button = 1;
    } else if (strcmp(command, "move") == 0 && sscanf(line, "%*s %d %d", &a, &b) == 2) {
        drag_x1 = drag_x2 = a;
        drag_y1 = drag_y2 = b;
        mouse_steps = drag_total = 16;
        drag_button = 0;
    } else if (strcmp(command, "drag") == 0 && sscanf(line, "%*s %d %d %d %d", &a, &b, &c, &d) == 4) {
        drag_x1 = a; drag_y1 = b; drag_x2 = c; drag_y2 = d;
        mouse_steps = drag_total = 48;
        drag_button = 1;
    } else if (strcmp(command, "dump") == 0 && sscanf(line, "%*s %63s", word) == 1) {
        dump_screen(word);
    } else if (strcmp(command, "stats") == 0 && sscanf(line, "%*s %63s", word) == 1) {
        write_stats(word);
    } else if (strcmp(command, "quit") == 0) {
        dwm_quit();
    }
}
