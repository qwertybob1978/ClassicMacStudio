/*
 * Control Panel: clock format, desktop background, sound on/off, sound device with a test, and information about the
 * computer. Keys: Up/Down select, Enter or Right change. Settings are saved in DWM.CFG.
 */
#ifdef __amigaos__
#include <exec/execbase.h>
#include <proto/exec.h>
#else
#include <dos.h>
#include <i86.h>
#endif
#include <stdio.h>
#include <stdlib.h>
#include "../dwm_internal.h"
#include "../dwm_video.h"

#define ITEMS 7
#define ROW_H 16
#define WIDTH 302
#define HEIGHT (ITEMS * ROW_H + 60)

static const char *const patterns[3] = { "plain", "dots", "grey" };

#if defined(__386__)
static const char *processor(void) { return "80386 or later, protected"; }
#elif defined(__amigaos__)
static const char *processor(void)
{
    extern struct ExecBase *SysBase;
    UWORD flags = SysBase->AttnFlags;
    return (flags & (1 << 7)) ? "68060" : (flags & AFF_68040) ? "68040" : (flags & AFF_68030) ? "68030"
           : (flags & AFF_68020) ? "68020" : (flags & AFF_68010) ? "68010" : "68000";
}
#else
/* 8086/8088 (and the 80186 and NEC V20) push SP after decrementing it, a 286 before. AAD with base 16 is obeyed by
 * Intel chips and ignored (base ten is used) by the NEC V20 and V30. */
static unsigned pushed_difference(void);
#pragma aux pushed_difference = "push sp" "pop ax" "sub ax, sp" value [ax];
static unsigned aad_sixteen(void);
#pragma aux aad_sixteen = "mov ax, 0103h" 0xD5 0x10 value [ax];

static const char *processor(void)
{
    if (pushed_difference() == 0) return "80286 or later";
    return (aad_sixteen() & 0xFF) == 0x13 ? "8086/8088/80186" : "NEC V20/V30";
}
#endif

static void show(DwmWindow *window, void **rows, int selected)
{
    char text[48];
    int i;
    (void)window;
    for (i = 0; i < ITEMS; ++i) {
        const char *mark = i == selected ? ">" : " ";
        switch (i) {
        case 0: sprintf(text, "%s Clock        %s", mark, dwm_settings.clock12 ? "12 hours" : "24 hours"); break;
        case 1: sprintf(text, "%s Background   %s", mark, patterns[dwm_settings.pattern % 3]); break;
        case 2: sprintf(text, "%s Sound        %s", mark, dwm_settings.sound ? "on" : "off"); break;
        case 3: sprintf(text, "%s Sound device %s", mark, dwm_sound_name(dwm_settings.sound_card)); break;
        case 4: sprintf(text, "%s Colours      %s", mark, dwm_video_depth() == 1 ? "black and white" : dwm_scheme_names[dwm_settings.scheme % DWM_SCHEMES]); break;
        case 5: sprintf(text, "%s Desktop      colour %u", mark, dwm_theme[DWM_C_DESKTOP]); break;
        default: sprintf(text, "%s Test sound", mark); break;
        }
        dwm_set_text(rows[i], text);
    }
}

static void recolour(void)
{
    dwm_lock();
    dwm_apply_colours();
    dwm_refresh_screen();
    dwm_unlock();
}

static void change(int item)
{
    int card;
    switch (item) {
    case 0: dwm_settings.clock12 = !dwm_settings.clock12; break;
    case 1: dwm_settings.pattern = (dwm_settings.pattern + 1) % 3; dwm_refresh_screen(); break;
    case 2:
        dwm_settings.sound = !dwm_settings.sound;
        if (!dwm_settings.sound) { dwm_tone(0, 0, 0); dwm_tone(1, 0, 0); }
        break;
    case 3:
        card = dwm_settings.sound_card;
        do card = (card + 1) % dwm_sound_cards(); while (!dwm_sound_available(card));
        dwm_sound_select(card);
        break;
    case 4:
        dwm_settings.scheme = (dwm_settings.scheme + 1) % DWM_SCHEMES;
        recolour();
        break;
    case 5:
        dwm_settings.colour[DWM_C_DESKTOP] = (dwm_theme[DWM_C_DESKTOP] + 1) & 15;
        recolour();
        break;
    default: dwm_sound_test(); return;
    }
    dwm_settings_save();
}

void app_control(void)
{
    DwmWindow *window = dwm_open("Control Panel", WIDTH, HEIGHT);
    DwmEvent event;
    void *rows[ITEMS];
    int i, selected = 0;
    char text[48];
    unsigned pages, free_pages, frame;
#ifndef __amigaos__
    union REGS regs;
#endif

    if (window == NULL) return;
    dwm_lock();
    for (i = 0; i < ITEMS; ++i) rows[i] = dwm_label(window, 6, 6 + i * ROW_H, "");
    sprintf(text, "Processor %s", processor());
    dwm_label(window, 6, ITEMS * ROW_H + 10, text);
#ifdef __amigaos__
    (void)pages; (void)free_pages; (void)frame;
    sprintf(text, "Kickstart %u, %luK chip, %luK fast free", (unsigned)((struct Library *)SysBase)->lib_Version,
            AvailMem(MEMF_CHIP) / 1024UL, AvailMem(MEMF_FAST) / 1024UL);
#else
    int86(0x12, &regs, &regs);
    dwm_ems_status(&pages, &free_pages, &frame);
    sprintf(text, "Memory %uK, EMS %uK, DOS %u.%02u", regs.w.ax, pages * 16, _osmajor, _osminor);
#endif
    dwm_label(window, 6, ITEMS * ROW_H + 22, text);
    sprintf(text, "Display %s", dwm_screen()->display);
    dwm_label(window, 6, ITEMS * ROW_H + 34, text);
    show(window, rows, selected);
    dwm_unlock();

    while (dwm_wait(window, &event, -1) != DWM_EV_CLOSE) {
        int act = 0;
        if (event.type == DWM_EV_KEY) {
            if (event.code == DWM_KEY_UP) selected = (selected + ITEMS - 1) % ITEMS;
            else if (event.code == DWM_KEY_DOWN) selected = (selected + 1) % ITEMS;
            else if (event.code == 13 || event.code == DWM_KEY_RIGHT || event.code == ' ') act = 1;
        } else if (event.type == DWM_EV_CLICK && event.y >= 4 && event.y < 4 + ITEMS * ROW_H) {
            selected = (event.y - 4) / ROW_H;
            act = 1;
        }
        if (act) change(selected);
        dwm_lock();
        show(window, rows, selected);
        dwm_unlock();
    }
}
