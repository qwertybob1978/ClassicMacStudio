/*
 * Control Panel: clock format, desktop background, sound on/off, the device of the programs' tones with a test, the
 * card (with port, IRQ and DMA) the Tracker and Tune Deck play on, and information about the computer. Keys: Up/Down
 * select, Enter or Right change. Settings are saved in DWM.CFG.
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
#include <string.h>
#include "../dwm_internal.h"
#include "../dwm_video.h"

#ifdef __amigaos__
#define ITEMS 7                  /* the music cards (rows 7 to 10) are PC hardware */
#else
#define ITEMS 11
#endif
#define ROW_H 12                 /* all of it fits below the menu bar of a 640 x 200 screen */
#define WIDTH 302
#define HEIGHT (ITEMS * ROW_H + 40)

static const char *const patterns[3] = { "plain", "dots", "grey" };

#ifndef __amigaos__
/* The music cards: the driver ids of the DOS tracker (dossynth.c, dospcm.c), and BLASTER. */
static const struct { const char *id, *name; } music_cards[] = {
    { "blaster", "BLASTER" }, { "sb16", "Sound Blaster 16" }, { "sbprov2", "Sound Blaster Pro" },
    { "sb2.0", "Sound Blaster 2.0" }, { "sb", "Sound Blaster 1.x" }, { "es1371", "Ensoniq PCI" },
    { "wss", "Windows Sound Sys" }, { "gus", "Gravis Ultrasound" }, { "opl3", "OPL3 FM" }, { "adlib", "AdLib OPL2" },
    { "cms", "Game Blaster" }, { "pssj", "Tandy/PCjr" }, { "ps1", "PS/1 audio" }, { "mmb", "Music Board" },
    { "ssi2001", "SSI-2001 SID" }, { "mpu401", "MIDI MPU-401" }, { "speaker-tone", "PC speaker" }
};
#define MUSIC_CARDS ((int)(sizeof music_cards / sizeof music_cards[0]))
static const unsigned ports[] = { 0, 0x220, 0x240, 0x260, 0x280, 0x300, 0x330, 0x530 };
static const signed char irqs[] = { -1, 2, 3, 5, 7, 9, 10, 11 };
static const signed char dmas[] = { -1, 0, 1, 3 };

static int music_card(void)
{
    int i;
    for (i = 0; i < MUSIC_CARDS; ++i)
        if (stricmp(music_cards[i].id, dwm_settings.music_card) == 0) return i;
    return 0;
}

/* The value after "value" in a list, the first after the last and for one that is not in it. */
static int next_of(const signed char *list, int count, int value)
{
    int i;
    for (i = 0; i < count; ++i)
        if (list[i] == value) return list[(i + 1) % count];
    return list[0];
}
#endif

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
    char text[48], number[8];
    int i;
    (void)window;
    for (i = 0; i < ITEMS; ++i) {
        const char *mark = i == selected ? ">" : " ";
        switch (i) {
        case 0: sprintf(text, "%s Clock        %s", mark, dwm_settings.clock12 ? "12 hours" : "24 hours"); break;
        case 1: sprintf(text, "%s Background   %s", mark, patterns[dwm_settings.pattern % 3]); break;
        case 2: sprintf(text, "%s Sound        %s", mark, dwm_settings.sound ? "on" : "off"); break;
        case 3: sprintf(text, "%s Sound device %s", mark, dwm_sound_name(dwm_settings.sound_card)); break;
#ifndef __amigaos__
        case 7: sprintf(text, "%s Music card   %s", mark, music_cards[music_card()].name); break;
        case 8:
            if (dwm_settings.music_port) sprintf(number, "%Xh", dwm_settings.music_port);
            sprintf(text, "%s Music port   %s", mark, dwm_settings.music_port ? number : "automatic");
            break;
        case 9:
        case 10: {
            int value = i == 9 ? dwm_settings.music_irq : dwm_settings.music_dma;
            if (value >= 0) sprintf(number, "%d", value);
            sprintf(text, "%s Music %s    %s", mark, i == 9 ? "IRQ" : "DMA", value >= 0 ? number : "automatic");
            break;
        }
#endif
        case 4: sprintf(text, "%s Colours      %s", mark, dwm_video_depth() == 1 ? "black and white" : dwm_scheme_names[dwm_settings.scheme % DWM_SCHEMES]); break;
        case 5: sprintf(text, "%s Desktop      colour %u", mark, dwm_theme[DWM_C_DESKTOP]); break;
        default: sprintf(text, "%s Test sound", mark); break;      /* 6 */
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
#ifndef __amigaos__
    case 7:
        strcpy(dwm_settings.music_card, music_cards[(music_card() + 1) % MUSIC_CARDS].id);
        break;
    case 8: {
        int i;
        for (i = 0; i < 8 && ports[i] != (unsigned)dwm_settings.music_port; ++i) { }
        dwm_settings.music_port = (int)ports[(i + 1) % 8];
        break;
    }
    case 9: dwm_settings.music_irq = next_of(irqs, sizeof irqs, dwm_settings.music_irq); break;
    case 10: dwm_settings.music_dma = next_of(dmas, sizeof dmas, dwm_settings.music_dma); break;
#endif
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
    for (i = 0; i < ITEMS; ++i) rows[i] = dwm_label(window, 6, 4 + i * ROW_H, "");
    sprintf(text, "Processor %s", processor());
    dwm_label(window, 6, ITEMS * ROW_H + 8, text);
#ifdef __amigaos__
    (void)pages; (void)free_pages; (void)frame;
    sprintf(text, "Kickstart %u, %luK chip, %luK fast free", (unsigned)((struct Library *)SysBase)->lib_Version,
            AvailMem(MEMF_CHIP) / 1024UL, AvailMem(MEMF_FAST) / 1024UL);
#else
    int86(0x12, &regs, &regs);
    dwm_ems_status(&pages, &free_pages, &frame);
    sprintf(text, "Memory %uK, EMS %uK, DOS %u.%02u", regs.w.ax, pages * 16, _osmajor, _osminor);
#endif
    dwm_label(window, 6, ITEMS * ROW_H + 18, text);
    sprintf(text, "Display %s", dwm_screen()->display);
    dwm_label(window, 6, ITEMS * ROW_H + 28, text);
    show(window, rows, selected);
    dwm_unlock();

    while (dwm_wait(window, &event, -1) != DWM_EV_CLOSE) {
        int act = 0;
        if (event.type == DWM_EV_KEY) {
            if (event.code == DWM_KEY_UP) selected = (selected + ITEMS - 1) % ITEMS;
            else if (event.code == DWM_KEY_DOWN) selected = (selected + 1) % ITEMS;
            else if (event.code == 13 || event.code == DWM_KEY_RIGHT || event.code == ' ') act = 1;
        } else if (event.type == DWM_EV_CLICK && event.y >= 2 && event.y < 2 + ITEMS * ROW_H) {
            selected = (event.y - 2) / ROW_H;
            act = 1;
        }
        if (act) change(selected);
        dwm_lock();
        show(window, rows, selected);
        dwm_unlock();
    }
}
