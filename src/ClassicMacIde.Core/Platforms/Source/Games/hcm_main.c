/* HCM: an original museum mystery for the portable game layer. */
#include "hcm_engine.h"
#include "hcm_config.h"
#if defined(RETRO_GRAPHICS) && !defined(HCM_TEXT)
/* Sound: M is the key of the sound mute here; the tune and effects come from hcm.cmsound (game_sound.h). */
#include "game_sound.h"
#include "hcm_gfx.h"
#elif defined(RETRO_GRAPHICS)
/* The Game Test driver can observe a text workspace on the host. */
#include "retro_gfx_game.h"
#define retro_sfx(id) ((void)0)
#define retro_music(on) ((void)0)
#define hcm_open(title) (retro_gfx_open(title) == 0)
#define hcm_clear() retro_gfx_clear(RETRO_BLACK)
#define hcm_illustrate(picture) ((void)0)
#define hcm_side(row, tone, text) ((void)0)
#define hcm_bar(value, total) ((void)0)
#define hcm_line(row, tone, text) retro_gfx_text(1, row, RETRO_WHITE, text)
#else
#include "retro_game.h"
#define retro_sfx(id) ((void)0)
#define retro_music(on) ((void)0)
#define hcm_open retro_open
#define hcm_clear retro_clear
#ifdef HCM_TERMINAL_ART
#include "hcm_terminal.h"
#else
#define hcm_illustrate(picture) ((void)0)
#endif
#define hcm_side(row, tone, text) ((void)0)
#define hcm_bar(value, total) ((void)0)
#define hcm_line(row, tone, text) retro_text(1, row, text)
#endif

#ifndef HCM_PICTURE_TITLE
#define HCM_PICTURE_TITLE 7
#define HCM_PICTURE_MACHINE 8
#define HCM_PICTURE_MEDIA 17
#endif

#define INK 0
#define ACCENT 1
#define MUTED 2
#define HCM_LINE_WIDTH 29

/* Break text at words so every renderer shows all of it. */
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

static void hcm_choice(unsigned char row, unsigned char tone, char key, const char *label)
{
    char line[HCM_LINE_WIDTH + 1];
    unsigned char pos = 2;
    line[0] = key;
    line[1] = ' ';
    while (*label && pos < HCM_LINE_WIDTH) line[pos++] = *label++;
    line[pos] = 0;
    hcm_line(row, tone, line);
}

static void hcm_two(char *out, unsigned char value)
{
    out[0] = (char)('0' + value / 10);
    out[1] = (char)('0' + value % 10);
}

static void hcm_header(void)
{
    char head[] = "Notes 00/00  Closing in 00m";
    hcm_two(head + 6, hcm_count(hcm_seen));
    hcm_two(head + 9, HCM_ROOMS_ITEMS);
    hcm_two(head + 25, hcm_minutes);
    hcm_line(0, ACCENT, head);
}

static unsigned char hcm_gated(int spot)
{
    unsigned char needs = hcm_rooms_hot_needs[spot];
    return needs != HCM_ROOMS_NONE && !(hcm_seen & (1ul << needs));
}

static void hcm_render_room(void)
{
    unsigned char spot, row = 6;
    char line[HCM_LINE_WIDTH + 1];
    hcm_line(1, INK, places[hcm_room].title);
    hcm_illustrate(hcm_room);
    hcm_paragraph(2, 6, hcm_message);
    for (spot = 0; spot < HCM_ROOMS_HOTSPOTS; ++spot) {
        unsigned char i = 0;
        if (hcm_rooms_hot_scene[spot] != hcm_room || hcm_rooms_hot_take[spot] == HCM_ROOMS_NONE) continue;
        while (hcm_rooms_hot_names[spot][i] && i < 26) { line[i] = hcm_rooms_hot_names[spot][i]; ++i; }
        while (i < 27) line[i++] = ' ';
        line[27] = hcm_seen & (1ul << hcm_rooms_hot_take[spot]) ? '*' : ' ';
        line[28] = 0;
        hcm_line(row++, hcm_gated(spot) ? MUTED : INK, line);
    }
    if (hcm_exhibit_at(0) != 255) hcm_line(10, INK, "C Computers on show");
    hcm_line(11, INK, "G Go to another room");
    hcm_line(12, ACCENT, "N Notebook   A Attach media");
    hcm_line(13, MUTED, "R Title      Q Quit");
    hcm_side(0, ACCENT, places[hcm_room].title);
    hcm_side(2, INK, "Time left");
    hcm_bar(hcm_minutes, tuning[0].minutes);
    {
        char notes[] = "00 of 00";
        hcm_two(notes, hcm_count(hcm_seen));
        hcm_two(notes + 6, HCM_ROOMS_ITEMS);
        hcm_side(5, MUTED, "Notes found");
        hcm_side(6, INK, notes);
    }
}

static void hcm_render_notes(void)
{
    unsigned char i, first = (unsigned char)(hcm_notes_page * 6);
    char title[] = "NOTEBOOK  page 0/0";
    title[15] = (char)('1' + hcm_notes_page);
    title[17] = (char)('0' + (HCM_ROOMS_ITEMS + 5) / 6);
    hcm_line(1, INK, title);
    for (i = 0; i < 6 && first + i < HCM_ROOMS_ITEMS; ++i) {
        char line[HCM_LINE_WIDTH + 1];
        unsigned char at = 2, j = 0;
        const char *name = hcm_seen & (1ul << (first + i)) ? hcm_rooms_item_names[first + i] : "[uncollected]";
        line[0] = first + i == hcm_note ? '>' : ' ';
        line[1] = (char)('1' + i);
        line[2] = ' ';
        at = 3;
        while (name[j] && at < HCM_LINE_WIDTH) line[at++] = name[j++];
        line[at] = 0;
        hcm_line(2 + i, INK, line);
    }
    hcm_paragraph(8, 12, hcm_seen & (1ul << hcm_note) ? hcm_item_text(hcm_note) : "This page is empty.");
    hcm_line(12, ACCENT, "1-6 Read  N Next  P Prev");
    hcm_line(13, MUTED, "C Computer notes  B Back");
}

static void hcm_render_result(void)
{
    unsigned char pos;
    static const char *const heads[] = { "WALLET RECOVERED", "WRONG PAIR", "WRONG MEDIUM", "WRONG COMPUTER", "MUSEUM CLOSED" };
    hcm_line(1, ACCENT, heads[hcm_ending]);
    hcm_illustrate(HCM_PICTURE_MACHINE + hcm_computer);
    hcm_buf[0] = 0;
    if (hcm_ending == HCM_CLOSED) {
        hcm_put(0, "The last bell rings. The curator locks the bench and files your notebook.");
    } else {
        pos = hcm_put(0, "The ");
        pos = hcm_put(pos, machines[hcm_computer].label);
        pos = hcm_put(pos, " and the ");
        pos = hcm_put(pos, media[hcm_medium].label);
        if (hcm_ending == HCM_WIN) {
            pos = hcm_put(pos, " fit. The wallet key glows on screen. Bob's note: Keep these machines running.");
        } else if (hcm_ending == HCM_WRONG_MACHINE) {
            pos = hcm_put(pos, ": the medium is right but that is not Bob's computer. The tape is returned.");
        } else if (hcm_ending == HCM_WRONG_MEDIA) {
            pos = hcm_put(pos, ": the computer is right but not the medium. Bob's package stays sealed.");
        } else {
            pos = hcm_put(pos, " do not match Bob's package. The curator returns it to its sleeve.");
        }
    }
    hcm_paragraph(2, 8, hcm_buf);
    if (hcm_ending != HCM_WIN) {
        pos = hcm_put(0, "Answer: ");
        pos = hcm_put(pos, machines[cases[hcm_case].machine].label);
        pos = hcm_put(pos, " + ");
        hcm_put(pos, media[cases[hcm_case].medium].label);
        hcm_paragraph(10, 13, hcm_buf);
    } else {
        hcm_line(10, MUTED, "Case solved.");
    }
    hcm_line(13, ACCENT, "R Title      Q Quit");
}

static void hcm_render(void)
{
    unsigned char i, n;
    char key[2];
    hcm_clear();
    key[1] = 0;
    if (hcm_page == HCM_TITLE) {
        hcm_line(0, ACCENT, "HCM");
        hcm_line(1, INK, "Where in the Museum is my");
        hcm_line(2, INK, "Home Computer?");
        hcm_illustrate(HCM_PICTURE_TITLE);
        hcm_paragraph(4, 8, "Bob, a Silicon Valley founder, left a crypto wallet on an old medium. Your M5 Mac and PC cannot read it.");
        for (i = 0; i < CASES_COUNT; ++i) hcm_choice(8 + i, INK, (char)('1' + i), cases[i].title);
#ifdef HCM_HAS_TUNE
        hcm_line(8 + CASES_COUNT, ACCENT, "Space Random  M Theme  Q Quit");
#else
        hcm_line(8 + CASES_COUNT, ACCENT, "Space Random        Q Quit");
#endif
        hcm_line(14, MUTED, "A homage to HomeComputerMuseum");
        hcm_side(0, ACCENT, "A fan game for");
        hcm_side(1, INK, "HomeComputer");
        hcm_side(2, INK, "Museum.");
        hcm_side(4, MUTED, "Find Bob's");
        hcm_side(5, MUTED, "medium and");
        hcm_side(6, MUTED, "its computer");
        hcm_side(7, MUTED, "before closing");
        return;
    }

    hcm_header();
    switch (hcm_page) {
    case HCM_BRIEF:
        hcm_line(1, ACCENT, cases[hcm_case].title);
        hcm_illustrate(HCM_PICTURE_TITLE);
        hcm_paragraph(2, 8, cases[hcm_case].brief);
        hcm_paragraph(8, 11, "Visit the galleries, the shop, library, repair area and cafe. Ask, read and test.");
        hcm_line(13, ACCENT, "Space  Start looking");
        hcm_side(0, ACCENT, "Your task:");
        hcm_side(2, INK, "1 Find medium");
        hcm_side(3, INK, "2 Find machine");
        hcm_side(4, INK, "3 Attach them");
        hcm_side(6, MUTED, "One attempt.");
        break;
    case HCM_ROOM:
        hcm_render_room();
        break;
    case HCM_MAP:
        hcm_line(1, INK, "GO TO ANOTHER ROOM");
        n = 2;
        for (i = 0; i < PLACES_COUNT; ++i) {
            key[0] = (char)('1' + i);
            hcm_choice(n++, i == hcm_room ? MUTED : INK, key[0], places[i].title);
        }
        hcm_line(13, ACCENT, "B Back");
        break;
    case HCM_COMPUTERS:
        hcm_line(1, INK, "COMPUTERS ON SHOW");
        for (i = 0; i < 3 && hcm_exhibit_at(i) != 255; ++i) hcm_choice(2 + i, INK, (char)('1' + i), machines[hcm_exhibit_at(i)].label);
        hcm_paragraph(6, 10, "Pick a computer to look at its specs, the media it takes and its ports.");
        hcm_line(13, ACCENT, "B Back");
        break;
    case HCM_EXHIBIT:
        hcm_line(1, INK, machines[hcm_machine].label);
        hcm_illustrate(HCM_PICTURE_MACHINE + hcm_machine);
        hcm_paragraph(2, 6, hcm_message);
        hcm_choice(6, hcm_looked[hcm_machine] & 1 ? MUTED : INK, '1', "Specs and year");
        hcm_choice(7, hcm_looked[hcm_machine] & 2 ? MUTED : INK, '2', "What media does it take?");
        hcm_choice(8, hcm_looked[hcm_machine] & 4 ? MUTED : INK, '3', "Ports, sound and video");
        hcm_line(13, ACCENT, "B Back");
        hcm_side(0, ACCENT, machines[hcm_machine].label);
        hcm_side(2, INK, hcm_looked[hcm_machine] & 1 ? "[x] Specs" : "[ ] Specs");
        hcm_side(3, INK, hcm_looked[hcm_machine] & 2 ? "[x] Media" : "[ ] Media");
        hcm_side(4, INK, hcm_looked[hcm_machine] & 4 ? "[x] Ports" : "[ ] Ports");
        break;
    case HCM_NOTES:
        hcm_render_notes();
        break;
    case HCM_MACHINE_NOTES:
        hcm_line(1, INK, "COMPUTER NOTES");
        for (i = 0; i < MACHINES_COUNT; ++i) {
            char line[HCM_LINE_WIDTH + 1];
            unsigned char at = 0;
            const char *label = machines[i].label;
            while (*label && at < 18) line[at++] = *label++;
            while (at < 19) line[at++] = ' ';
            line[at++] = hcm_looked[i] & 1 ? 'S' : '-';
            line[at++] = hcm_looked[i] & 2 ? 'M' : '-';
            line[at++] = hcm_looked[i] & 4 ? 'P' : '-';
            line[at] = 0;
            hcm_choice(2 + i, hcm_looked[i] ? INK : MUTED, (char)('1' + i), line);
        }
        hcm_line(12, MUTED, "S specs M media P ports");
        hcm_line(13, ACCENT, "B Back");
        break;
    case HCM_MEDIA:
        hcm_line(1, INK, "ATTACH / SELECT MEDIUM");
        for (i = 0; i < MEDIA_COUNT; ++i) hcm_choice(2 + i, INK, (char)('1' + i), media[i].label);
        hcm_line(13, ACCENT, "B Back to the room");
        break;
    case HCM_MACHINE:
        hcm_line(1, INK, "ATTACH / SELECT COMPUTER");
        for (i = 0; i < MACHINES_COUNT; ++i) hcm_choice(2 + i, INK, (char)('1' + i), machines[i].label);
        hcm_line(13, ACCENT, "B Back to the media");
        break;
    case HCM_CONFIRM:
        hcm_line(1, INK, "ATTACH MEDIUM TO COMPUTER");
        hcm_illustrate(HCM_PICTURE_MEDIA + hcm_medium);
        hcm_line(2, ACCENT, media[hcm_medium].label);
        hcm_line(3, INK, machines[hcm_computer].label);
        hcm_paragraph(4, 7, "One attempt only. Check your pair against the notebook.");
        hcm_line(13, ACCENT, "Y Attach     B Back");
        hcm_side(0, ACCENT, "Medium:");
        hcm_side(1, INK, media[hcm_medium].label);
        hcm_side(3, ACCENT, "Computer:");
        hcm_side(4, INK, machines[hcm_computer].label);
        break;
    case HCM_RESULT:
        hcm_render_result();
        break;
    }
}

int main(void)
{
    int key;
    unsigned long before;
    signed char ending;
    if (!hcm_open("HCM")) return 1;
    before = hcm_seen;
    ending = hcm_ending;
    (void)before;
    (void)ending;
    hcm_render();
    retro_music(1);
    for (;;) {
        retro_wait_frame();
        ++hcm_ticks;
        key = retro_poll_key();
        if (key == RETRO_QUIT || key == 'q' || key == 'Q') break;
        if (key >= 'A' && key <= 'Z') key += 'a' - 'A';
        if (key) {
            before = hcm_seen;
            ending = hcm_ending;
            if (key == RETRO_REDRAW) hcm_render();
            else if (hcm_step(key)) {
                if (hcm_ending != ending) retro_sfx(hcm_ending == HCM_WIN ? SFX_JINGLE_SOLVED : hcm_ending == HCM_CLOSED ? SFX_JINGLE_CLOSING_TIME : SFX_WRONG);
                else retro_sfx(hcm_seen != before ? SFX_CLUE : SFX_CLICK);
                hcm_render();
            }
        }
    }
    retro_close();
    return 0;
}
