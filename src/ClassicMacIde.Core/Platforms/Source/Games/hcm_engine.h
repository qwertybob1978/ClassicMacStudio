#ifndef CMS_HCM_ENGINE_H
#define CMS_HCM_ENGINE_H

#include "hcm_data.h"
#include "hcm_rules.rules.h"
#include "hcm_rooms.scene.h"

#if HCM_ROOMS_ITEMS != 6 || GALLERIES_COUNT != HCM_ROOMS_SCENES || CLUES_COUNT != CASES_COUNT * HCM_ROOMS_ITEMS
#error Keep six dossier entries per case and one gallery row per scene.
#endif
#if CASES_COUNT < 1 || CASES_COUNT > 3 || MEDIA_COUNT > 6 || MACHINES_COUNT > 6
#error HCM supports up to three cases and six choices per attachment screen.
#endif
#if HCM_RULES_RULE_MINUTES < 1 || HCM_RULES_RULE_MINUTES > 99
#error The closing clock holds 1 to 99 minutes.
#endif

enum HcmPage { HCM_TITLE, HCM_GALLERY, HCM_DOSSIER, HCM_MEDIA, HCM_MACHINE, HCM_CONFIRM, HCM_RESULT };
enum HcmEnding { HCM_RUNNING = -1, HCM_WIN, HCM_WRONG_PAIR, HCM_CLOSED };

static unsigned char hcm_page, hcm_case, hcm_room, hcm_minutes, hcm_seen;
static unsigned char hcm_note, hcm_latest, hcm_medium, hcm_computer;
static signed char hcm_ending = HCM_RUNNING;

static void hcm_start(unsigned char file)
{
    hcm_case = file;
    hcm_page = HCM_GALLERY;
    hcm_room = HCM_ROOMS_START;
    hcm_minutes = HCM_RULES_RULE_MINUTES;
    hcm_seen = 0;
    hcm_note = 0;
    hcm_latest = HCM_ROOMS_NONE;
    hcm_ending = HCM_RUNNING;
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

static int hcm_gallery_action(int key)
{
    unsigned char spot, next, clue, cost, needs;

    for (spot = 0; spot < HCM_ROOMS_HOTSPOTS; ++spot) {
        if (hcm_rooms_hot_scene[spot] != hcm_room || hcm_rooms_hot_names[spot][0] != key)
            continue;
        next = hcm_rooms_hot_goto[spot];
        clue = hcm_rooms_hot_take[spot];
        needs = hcm_rooms_hot_needs[spot];
        if (needs != HCM_ROOMS_NONE && !(hcm_seen & (1u << needs))) return 0;
        if (next != HCM_ROOMS_NONE) {
            if (hcm_spend(HCM_RULES_RULE_TRAVEL)) {
                hcm_room = next;
                hcm_latest = HCM_ROOMS_NONE;
            }
        } else if (clue != HCM_ROOMS_NONE) {
            cost = key == 'e' ? HCM_RULES_RULE_EXAMINE : HCM_RULES_RULE_TALK;
            if (hcm_spend(cost)) {
                hcm_seen |= 1u << clue;
                hcm_note = hcm_latest = clue;
            }
        }
        return 1;
    }
    return 0;
}

static int hcm_step(int key)
{
    int number = key - '1';

    if (key == 'r') {
        hcm_page = HCM_TITLE;
        hcm_ending = HCM_RUNNING;
        return 1;
    }
    switch (hcm_page) {
    case HCM_TITLE:
        if (key == ' ' || key == '\r') number = 0;
        if (number >= 0 && number < CASES_COUNT) {
            hcm_start((unsigned char)number);
            return 1;
        }
        break;
    case HCM_GALLERY:
        if (key == 'n') hcm_page = HCM_DOSSIER;
        else if (key == 'a') hcm_page = HCM_MEDIA;
        else return hcm_gallery_action(key);
        return 1;
    case HCM_DOSSIER:
        if (key == 'b' || key == 'n') hcm_page = HCM_GALLERY;
        else if (number >= 0 && number < HCM_ROOMS_ITEMS) hcm_note = (unsigned char)number;
        else return 0;
        return 1;
    case HCM_MEDIA:
        if (key == 'b') hcm_page = HCM_GALLERY;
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
            if (hcm_spend(HCM_RULES_RULE_ATTACH)) {
                hcm_ending = hcm_medium == cases[hcm_case].medium &&
                    hcm_computer == cases[hcm_case].machine ? HCM_WIN : HCM_WRONG_PAIR;
                hcm_page = HCM_RESULT;
            }
        } else return 0;
        return 1;
    }
    return 0;
}

#if defined(RETRO_TEST_HOOKS) && RETRO_TEST_HOOKS
#include <stdio.h>
static const char *test_endings[] = { "win", "wrong-pair", "closed" };
static int test_ending(void) { return hcm_ending; }
static void test_dump(void)
{
    printf("minutes=%u\nroom=%u\nseen=%u\ncase=%u\npage=%u\n",
        (unsigned)hcm_minutes, (unsigned)hcm_room, (unsigned)hcm_seen,
        (unsigned)hcm_case, (unsigned)hcm_page);
}
#endif

#endif
