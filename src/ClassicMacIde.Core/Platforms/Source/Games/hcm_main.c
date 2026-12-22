/* HCM: an original museum mystery for the portable game layer. */
#include "hcm_engine.h"
#include "hcm_config.h"
#if defined(RETRO_GRAPHICS) && !defined(HCM_TEXT)
#include "hcm_gfx.h"
#elif defined(RETRO_GRAPHICS)
/* The Game Test driver can observe a text workspace on the host. */
#include "retro_gfx_game.h"
#define hcm_open(title) (retro_gfx_open(title) == 0)
#define hcm_clear() retro_gfx_clear(RETRO_BLACK)
#define hcm_illustrate(picture) ((void)0)
#define hcm_line(row, tone, text) retro_gfx_text(1, row, RETRO_WHITE, text)
#else
#include "retro_game.h"
#define hcm_open retro_open
#define hcm_clear retro_clear
#ifdef HCM_TERMINAL_ART
#include "hcm_terminal.h"
#else
#define hcm_illustrate(picture) ((void)0)
#endif
#define hcm_line(row, tone, text) retro_text(1, row, text)
#endif

#define INK 0
#define ACCENT 1
#define MUTED 2
#define HCM_LINE_WIDTH 29

/* Break clues at words so every renderer shows the full text. */
static void hcm_paragraph(unsigned char row, unsigned char end_row, const char *text)
{
    char line[HCM_LINE_WIDTH + 1];
    unsigned char count, end, i;
    while (*text && row < end_row) {
        count = end = 0;
        while (count < HCM_LINE_WIDTH && text[count]) {
            if (text[count] == ' ') end = count;
            ++count;
        }
        if (text[count] && text[count] != ' ' && end) count = end;
        for (i = 0; i < count; ++i) line[i] = text[i];
        line[count] = 0;
        hcm_line(row++, INK, line);
        text += count;
        while (*text == ' ') ++text;
    }
}

static void hcm_choice(unsigned char row, unsigned char index, const char *label)
{
    char line[HCM_LINE_WIDTH + 1];
    unsigned char pos = 3;
    line[0] = '1' + index;
    line[1] = ' ';
    line[2] = ' ';
    while (*label && pos < HCM_LINE_WIDTH) line[pos++] = *label++;
    line[pos] = 0;
    hcm_line(row, INK, line);
}

static const char *hcm_clue(unsigned char item)
{
    return clues[hcm_case * HCM_ROOMS_ITEMS + item].text;
}

static void hcm_render(void)
{
    unsigned char i;
    char clock[] = "HCM          Closing in 00m";
    hcm_clear();
    if (hcm_page == HCM_TITLE) {
        hcm_line(0, ACCENT, "HCM");
        hcm_line(1, INK, "Where in the Museum");
        hcm_line(2, INK, "is my Home Computer?");
        hcm_illustrate(HCM_PICTURE_TITLE);
        hcm_paragraph(6, 10, "Silicon Valley founder Qwertybob left a crypto wallet. Your M5 Mac and Windows PC can't read it.");
        for (i = 0; i < CASES_COUNT; ++i) hcm_choice(10 + i, i, cases[i].title);
        hcm_line(13, MUTED, "Space Start   Q Quit");
#ifdef HCM_HAS_TUNE
        hcm_line(14, MUTED, "M Replay theme");
#endif
        hcm_line(15, MUTED, "For the HomeComputerMuseum");
        return;
    }

    clock[24] = '0' + hcm_minutes / 10;
    clock[25] = '0' + hcm_minutes % 10;
    hcm_line(0, ACCENT, clock);
    switch (hcm_page) {
    case HCM_GALLERY:
        hcm_line(1, INK, galleries[hcm_room].title);
        hcm_illustrate(hcm_room);
        if (hcm_latest == HCM_ROOMS_NONE)
            hcm_paragraph(7, 10, galleries[hcm_room].label);
        else
            hcm_paragraph(7, 10, hcm_clue(hcm_latest));
        hcm_line(10, INK, "1 1970s   2 1980s   3 1990s");
        hcm_line(11, MUTED, "E Examine exhibit");
        hcm_line(12, MUTED, galleries[hcm_room].visitor);
        hcm_line(14, ACCENT, "N Dossier   A Attach media");
        hcm_line(15, MUTED, "R Title     Q Quit");
        break;
    case HCM_DOSSIER:
        hcm_line(1, INK, "DOSSIER / FIELD NOTES");
        for (i = 0; i < HCM_ROOMS_ITEMS; ++i)
            hcm_choice(3 + i, i, hcm_seen & (1u << i) ? hcm_rooms_item_names[i] : "[uncollected]");
        hcm_paragraph(10, 14, hcm_seen & (1u << hcm_note) ? hcm_clue(hcm_note) : "This page is empty.");
        hcm_line(14, ACCENT, "1-6 Read     B Back");
        break;
    case HCM_MEDIA:
        hcm_line(1, INK, "ATTACH / SELECT MEDIA");
        for (i = 0; i < MEDIA_COUNT; ++i) hcm_choice(3 + i, i, media[i].label);
        hcm_line(14, ACCENT, "B Back to gallery");
        break;
    case HCM_MACHINE:
        hcm_line(1, INK, "ATTACH / SELECT COMPUTER");
        for (i = 0; i < MACHINES_COUNT; ++i) hcm_choice(3 + i, i, machines[i].label);
        hcm_line(14, ACCENT, "B Back to media");
        break;
    case HCM_CONFIRM:
        hcm_line(1, INK, "ATTACH MEDIA TO COMPUTER");
        hcm_line(3, ACCENT, media[hcm_medium].label);
        hcm_line(4, INK, machines[hcm_computer].label);
        hcm_illustrate(HCM_PICTURE_MEDIA + hcm_medium);
        hcm_line(9, MUTED, "One attempt. Check your pair.");
        hcm_line(14, ACCENT, "Y Attach     B Back");
        break;
    case HCM_RESULT:
        if (hcm_ending == HCM_WIN) {
            hcm_line(2, ACCENT, "WALLET RECOVERED");
            hcm_paragraph(4, 9, "The catalogue lights up. Qwertybob left a note: Keep these machines running.");
        } else if (hcm_ending == HCM_WRONG_PAIR) {
            hcm_line(2, ACCENT, "WRONG PAIR");
            hcm_paragraph(4, 9, "The bench can't read it. The curator returns the media to its sleeve.");
        } else {
            hcm_line(2, ACCENT, "MUSEUM CLOSED");
            hcm_paragraph(4, 9, "The last bell rings. The curator locks the bench and files your dossier.");
        }
        hcm_line(14, ACCENT, "R Title     Q Quit");
        break;
    }
}

int main(void)
{
    int key;
    if (!hcm_open("HCM")) return 1;
    hcm_render();
#ifdef HCM_HAS_TUNE
    hcm_tune();
#endif
    for (;;) {
        retro_wait_frame();
        key = retro_poll_key();
        if (key == RETRO_QUIT || key == 'q' || key == 'Q') break;
        if (key >= 'A' && key <= 'Z') key += 'a' - 'A';
#ifdef HCM_HAS_TUNE
        if (key == 'm' && hcm_page == HCM_TITLE) hcm_tune();
#endif
        if (key) {
            if (key == RETRO_REDRAW || hcm_step(key)) hcm_render();
        }
    }
    retro_close();
    return 0;
}
