#ifndef CMS_HCM_ENGINE_H
#define CMS_HCM_ENGINE_H

#include "hcm_data.h"
#include "hcm_rooms.scene.h"

/* Rooms are the scenes of hcm_rooms.cmscene; every topic is a scene item (one notebook entry); the tables of hcm.cmdata
 * hold media, computers, places, cases and the per-case leads that replace the generic text of a topic. */
#if HCM_ROOMS_ITEMS > 32 || HCM_ROOMS_SCENES != PLACES_COUNT
#error Keep at most 32 topics and one places row per scene.
#endif
#if CASES_COUNT < 1 || CASES_COUNT > 5 || MEDIA_COUNT > 8 || MACHINES_COUNT > 9
#error HCM supports up to five cases, eight media and nine computers.
#endif

enum HcmPage { HCM_TITLE, HCM_BRIEF, HCM_ROOM, HCM_MAP, HCM_COMPUTERS, HCM_EXHIBIT, HCM_NOTES, HCM_MACHINE_NOTES,
    HCM_MEDIA, HCM_MACHINE, HCM_CONFIRM, HCM_RESULT };
enum HcmEnding { HCM_RUNNING = -1, HCM_WIN, HCM_WRONG_PAIR, HCM_WRONG_MEDIA, HCM_WRONG_MACHINE, HCM_CLOSED };

static unsigned char hcm_page, hcm_back, hcm_case, hcm_room, hcm_minutes, hcm_note, hcm_notes_page;
static unsigned char hcm_machine, hcm_medium, hcm_computer, hcm_remote;
static unsigned char hcm_looked[MACHINES_COUNT];
static unsigned long hcm_seen;
static unsigned short hcm_ticks;
static signed char hcm_ending = HCM_RUNNING;
static const char *hcm_message;
static char hcm_buf[160];

static unsigned char hcm_count(unsigned long mask)
{
    unsigned char n = 0;
    while (mask) { n += (unsigned char)(mask & 1); mask >>= 1; }
    return n;
}

/* Appends text to hcm_buf at position pos; returns the new length. */
static unsigned char hcm_put(unsigned char pos, const char *text)
{
    while (*text && pos < sizeof hcm_buf - 1) hcm_buf[pos++] = *text++;
    hcm_buf[pos] = 0;
    return pos;
}

static const char *hcm_item_text(unsigned char item)
{
    unsigned char i;
    for (i = 0; i < LEADS_COUNT; ++i)
        if (leads[i].scenario == hcm_case && leads[i].topic == item) return leads[i].text;
    return hcm_rooms_item_text[item];
}

static void hcm_arrive(unsigned char room)
{
    hcm_room = room;
    hcm_message = places[room].intro;
}

static void hcm_start(unsigned char file)
{
    unsigned char i;
    hcm_case = file;
    hcm_page = HCM_BRIEF;
    hcm_minutes = tuning[0].minutes;
    hcm_seen = 0;
    hcm_note = 0;
    hcm_notes_page = 0;
    hcm_ending = HCM_RUNNING;
    for (i = 0; i < MACHINES_COUNT; ++i) hcm_looked[i] = 0;
    hcm_arrive(HCM_ROOMS_START);
}

static int hcm_spend(unsigned char cost)
{
    if (hcm_minutes > cost) {
        hcm_minutes -= cost;
        return 1;
    }
    hcm_minutes = 0;
    hcm_ending = HCM_CLOSED;
    hcm_page = HCM_RESULT;
    return 0;
}

/* Topic hotspots of the current room, in menu order (scene hotspots that take an item). */
static int hcm_topic_spot(unsigned char menu_index)
{
    unsigned char spot, n = 0;
    for (spot = 0; spot < HCM_ROOMS_HOTSPOTS; ++spot) {
        if (hcm_rooms_hot_scene[spot] != hcm_room || hcm_rooms_hot_take[spot] == HCM_ROOMS_NONE) continue;
        if (n++ == menu_index) return spot;
    }
    return -1;
}

static int hcm_topic_action(unsigned char menu_index)
{
    int spot = hcm_topic_spot(menu_index);
    unsigned char clue, needs;
    if (spot < 0) return 0;
    clue = hcm_rooms_hot_take[spot];
    needs = hcm_rooms_hot_needs[spot];
    if (needs != HCM_ROOMS_NONE && !(hcm_seen & (1ul << needs))) {
        hcm_message = hcm_rooms_hot_look[spot];
        return 1;
    }
    if (hcm_spend(hcm_rooms_hot_use[spot][0] == 't' ? tuning[0].talk : tuning[0].examine)) {
        hcm_seen |= 1ul << clue;
        hcm_note = clue;
        hcm_message = hcm_item_text(clue);
    }
    return 1;
}

static int hcm_travel(int key)
{
    unsigned char spot;
    for (spot = 0; spot < HCM_ROOMS_HOTSPOTS; ++spot) {
        if (hcm_rooms_hot_scene[spot] != hcm_room || hcm_rooms_hot_goto[spot] == HCM_ROOMS_NONE) continue;
        if (hcm_rooms_hot_names[spot][0] != key) continue;
        if (hcm_spend(tuning[0].travel)) {
            hcm_arrive(hcm_rooms_hot_goto[spot]);
            hcm_page = HCM_ROOM;
        }
        return 1;
    }
    return 0;
}

/* The nth computer on show in the current room, or 255. */
static unsigned char hcm_exhibit_at(unsigned char n)
{
    unsigned char m;
    for (m = 0; m < MACHINES_COUNT; ++m)
        if (machines[m].era == hcm_room && n-- == 0) return m;
    return 255;
}

static void hcm_fact(unsigned char fact)
{
    unsigned char bit = (unsigned char)(1u << fact), pos = 0, i, first = 1;
    if (!(hcm_looked[hcm_machine] & bit)) {
        if (hcm_remote) { hcm_message = "Not examined yet. Visit the exhibit to find out."; return; }
        if (!hcm_spend(tuning[0].ask)) return;
        hcm_looked[hcm_machine] |= bit;
    }
    hcm_buf[0] = 0;
    if (fact == 0) {
        unsigned short year = machines[hcm_machine].year;
        char digits[5];
        digits[0] = (char)('0' + year / 1000); digits[1] = (char)('0' + year / 100 % 10);
        digits[2] = (char)('0' + year / 10 % 10); digits[3] = (char)('0' + year % 10); digits[4] = 0;
        pos = hcm_put(0, digits);
        pos = hcm_put(pos, ". ");
        hcm_put(pos, machines[hcm_machine].specs);
    } else if (fact == 1) {
        pos = hcm_put(0, "Takes: ");
        for (i = 0; i < MEDIA_COUNT; ++i) {
            if (!(machines[hcm_machine].accepts & (1u << i))) continue;
            if (!first) pos = hcm_put(pos, ", ");
            pos = hcm_put(pos, media[i].label);
            first = 0;
        }
        hcm_put(pos, ".");
    } else {
        hcm_put(0, machines[hcm_machine].ports);
    }
    hcm_message = hcm_buf;
}

static void hcm_open_exhibit(unsigned char machine, unsigned char remote)
{
    hcm_back = hcm_page;
    hcm_machine = machine;
    hcm_remote = remote;
    hcm_message = "Ask what you want to know. Each new answer costs a minute.";
    hcm_page = HCM_EXHIBIT;
}

static int hcm_step(int key)
{
    int number = key - '1';
    unsigned char m;

    if (key == 'r') {
        hcm_page = HCM_TITLE;
        hcm_ending = HCM_RUNNING;
        return 1;
    }
    switch (hcm_page) {
    case HCM_TITLE:
        if (key == ' ' || key == '\r') number = (int)(hcm_ticks % CASES_COUNT);
        if (number >= 0 && number < CASES_COUNT) {
            hcm_start((unsigned char)number);
            return 1;
        }
        break;
    case HCM_BRIEF:
        hcm_page = HCM_ROOM;
        return 1;
    case HCM_ROOM:
        if (key == 'g') hcm_page = HCM_MAP;
        else if (key == 'n') { hcm_page = HCM_NOTES; hcm_notes_page = (unsigned char)(hcm_note / 6); }
        else if (key == 'a') hcm_page = HCM_MEDIA;
        else if (key == 'c' && hcm_exhibit_at(0) != 255) hcm_page = HCM_COMPUTERS;
        else if (number >= 0 && number < 9) return hcm_topic_action((unsigned char)number);
        else return 0;
        return 1;
    case HCM_MAP:
        if (key == 'b') hcm_page = HCM_ROOM;
        else return hcm_travel(key);
        return 1;
    case HCM_COMPUTERS:
        if (key == 'b') hcm_page = HCM_ROOM;
        else if (number >= 0 && (m = hcm_exhibit_at((unsigned char)number)) != 255) hcm_open_exhibit(m, 0);
        else return 0;
        return 1;
    case HCM_EXHIBIT:
        if (key == 'b') hcm_page = hcm_back;
        else if (number >= 0 && number < 3) hcm_fact((unsigned char)number);
        else return 0;
        return 1;
    case HCM_NOTES:
        if (key == 'b') hcm_page = HCM_ROOM;
        else if (key == 'c') hcm_page = HCM_MACHINE_NOTES;
        else if (key == 'n' && (hcm_notes_page + 1) * 6 < HCM_ROOMS_ITEMS) ++hcm_notes_page;
        else if (key == 'p' && hcm_notes_page) --hcm_notes_page;
        else if (number >= 0 && number < 6 && hcm_notes_page * 6 + number < HCM_ROOMS_ITEMS) hcm_note = (unsigned char)(hcm_notes_page * 6 + number);
        else return 0;
        return 1;
    case HCM_MACHINE_NOTES:
        if (key == 'b') hcm_page = HCM_NOTES;
        else if (number >= 0 && number < MACHINES_COUNT) hcm_open_exhibit((unsigned char)number, 1);
        else return 0;
        return 1;
    case HCM_MEDIA:
        if (key == 'b') hcm_page = HCM_ROOM;
        else if (number >= 0 && number < MEDIA_COUNT) {
            hcm_medium = (unsigned char)number;
            hcm_page = HCM_MACHINE;
        } else return 0;
        return 1;
    case HCM_MACHINE:
        if (key == 'b') hcm_page = HCM_MEDIA;
        else if (number >= 0 && number < MACHINES_COUNT) {
            hcm_computer = (unsigned char)number;
            hcm_page = HCM_CONFIRM;
        } else return 0;
        return 1;
    case HCM_CONFIRM:
        if (key == 'b') hcm_page = HCM_MACHINE;
        else if (key == 'y' || key == '\r') {
            if (hcm_spend(tuning[0].attach)) {
                unsigned char good_medium = hcm_medium == cases[hcm_case].medium;
                unsigned char good_machine = hcm_computer == cases[hcm_case].machine;
                hcm_ending = good_medium && good_machine ? HCM_WIN : good_medium ? HCM_WRONG_MACHINE :
                    good_machine ? HCM_WRONG_MEDIA : HCM_WRONG_PAIR;
                hcm_page = HCM_RESULT;
            }
        } else return 0;
        return 1;
    }
    return 0;
}

#if defined(RETRO_TEST_HOOKS) && RETRO_TEST_HOOKS
#include <stdio.h>
static const char *test_endings[] = { "win", "wrong-pair", "wrong-media", "wrong-machine", "closed" };
static int test_ending(void) { return hcm_ending; }
static void test_dump(void)
{
    printf("minutes=%u\nroom=%u\nseen=%lu\nclues=%u\ncase=%u\npage=%u\n",
        (unsigned)hcm_minutes, (unsigned)hcm_room, hcm_seen, (unsigned)hcm_count(hcm_seen),
        (unsigned)hcm_case, (unsigned)hcm_page);
}
#endif

#endif
