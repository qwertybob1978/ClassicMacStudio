#ifndef DWM_INTERNAL_H
#define DWM_INTERNAL_H

#include "FreeRTOS.h"
#include "task.h"
#include "queue.h"
#include "lvgl.h"
#include "dwm.h"
#include "dwm_color.h"

#define DWM_MAX_TASKS     7     /* programs running at once */
#define DWM_MAX_WINDOWS   7
#define DWM_MAX_MENU      16
#define DWM_MENU_HEIGHT   12
#define DWM_TITLE_HEIGHT  12
#define DWM_ITEM_HEIGHT   12
#define DWM_BORDER        3     /* a window's left, right and bottom border, dragged to resize it */
#define DWM_GRIP          12    /* how far along the border a lower corner reaches */
#define DWM_MIN_WIDTH     96
#define DWM_MIN_HEIGHT    24
#define EDGE_LEFT         1
#define EDGE_RIGHT        2
#define EDGE_BOTTOM       4
#define DWM_SLOT_BLOCKS   12
#define DWM_FORM_TIMERS   4     /* LVGL timers of one form */
#define DWM_TIMERS_SEEN   48

#define DWM_KEY_F6     0x140
#define DWM_KEY_F9     0x143
#define DWM_KEY_F10    0x144
#define DWM_KEY_ALT_F4 0x16B

typedef struct DwmSlot {
    const DwmApp *app;                       /* null: free */
    TaskHandle_t task;
    DwmWindow *window;
    int ems_handle;                          /* -1: none */
    unsigned long ems_used;                  /* bytes handed out of the 64 KB page frame */
    void __far *blocks[DWM_SLOT_BLOCKS];     /* far heap blocks, freed when the program ends */
    unsigned long heap_bytes;
    lv_obj_t *form;                          /* an LVGL form program (dwm_lvgl.c) */
    lv_group_t *group;
    lv_timer_t *timers[DWM_FORM_TIMERS];
} DwmSlot;

struct DwmWindow {
    unsigned char used, minimised, closing;
    TickType_t close_tick;
    DwmSlot *slot;
    QueueHandle_t queue;
    lv_obj_t *frame, *title_bar, *title_label, *client;
    lv_obj_t *minimise_button, *close_button;
    lv_coord_t drag_x, drag_y;
    int client_width, client_height;
    unsigned char __far *bits;
    int surface_width, surface_height, stride;
    char title[28];
};

typedef struct DwmSettings {
    int clock12;
    int sound;
    int pattern;          /* desktop: 0 black, 1 dots, 2 grey */
    int sound_card;       /* see dwm_sound.h */
    char video[12];       /* display driver name, see dwm_video.h */
    int scheme;           /* window colours, see dwm_color.h */
    int colour[DWM_COLOURS];   /* a colour of its own instead of the scheme's, or -1 */
    /* The card the Tracker and Tune Deck play on (music/dwm_music.c): "blaster" or a driver id of the DOS tracker. */
    char music_card[14];
    int music_port;            /* 0: from BLASTER or the card's usual one */
    int music_irq, music_dma;  /* -1: from BLASTER or the card's usual one */
    int music_rate;            /* mixing rate in Hz, 0: 11025 */
} DwmSettings;

extern DwmSlot dwm_slots[DWM_MAX_TASKS];
extern DwmSettings dwm_settings;

DwmSlot *dwm_self(void);
/* Ends the calling program as if it had returned. */
void dwm_exit(void);
void dwm_lvgl_initialize(void);
void dwm_bevel(lv_obj_t *obj);
void dwm_form_release(DwmSlot *slot);
DwmSlot *dwm_running(const DwmApp *app);
int dwm_launch(const DwmApp *app);
void dwm_end(DwmSlot *slot);
void dwm_focus(DwmWindow *window);
DwmWindow *dwm_top_window(void);
void dwm_post(DwmWindow *window, int type, int code, int x, int y);
void dwm_key(int key);
void dwm_quit(void);
void dwm_message(const char *text);
void dwm_refresh_screen(void);
unsigned long dwm_free_memory(void);
unsigned long dwm_run_time_counter(void);

/* Applies the scheme and the colours of the settings to the window styles. */
void dwm_apply_colours(void);
void dwm_settings_load(void);
void dwm_settings_save(void);

/* Program memory, in EMS pages when the machine has them (dwm_memory.c). */
void dwm_memory_initialize(void);
void dwm_memory_shutdown(void);
void dwm_memory_open(DwmSlot *slot);
void dwm_memory_close(DwmSlot *slot);
void __far *dwm_memory_alloc(DwmSlot *slot, unsigned size);
void dwm_memory_map(const DwmSlot *slot);
int dwm_ems_present(void);
void dwm_ems_status(unsigned *total_pages, unsigned *free_pages, unsigned *frame);

void dwm_sound_initialize(void);
void dwm_sound_shutdown(void);
const char *dwm_sound_name(int card);
int dwm_sound_available(int card);
void dwm_sound_select(int card);
int dwm_sound_cards(void);
void dwm_sound_test(void);
/* The music takes the speaker or the FM chip: the programs' tones on that device are silent meanwhile. */
#define DWM_CLAIM_SPEAKER 1
#define DWM_CLAIM_OPL     2
void dwm_sound_claim(int devices);
/* Set by the music engine when a program uses it: stop the card at once (also without the kernel), and tell it that a
 * program has ended. 0 while no engine is linked or used. */
extern void (*dwm_music_halt)(void);
extern void (*dwm_music_released)(DwmSlot *slot);
extern void (*dwm_music_report)(void *file);      /* a line for the test scripts' "stats" (a FILE *) */

/* Test scripts (DWM /s FILE). */
void dwm_script_open(const char *path);
void dwm_script_step(void);
void dwm_script_close(void);

#endif
