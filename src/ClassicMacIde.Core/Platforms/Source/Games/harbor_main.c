/* Breakwater Ledger: a turn-based coastal cargo business. */
#include <stdio.h>
#include <string.h>
#include "management_engine.h"

static Company company;
static unsigned char good, destination;
static const char *notice;

#if RETRO_GRAPHICS
/* M repairs the hull in this game, so the sound is muted with X. */
#define RETRO_SOUND_MUTE_KEY 'x'
#include "game_sound.h"
#include "harbor_gfx.h"
#else
#include "retro_game.h"
#define retro_sfx(id) ((void)0)
#define retro_music(on) ((void)0)

static char screen[14][39];

static void clear_screen(void)
{
    retro_clear();
    memset(screen, 0, sizeof screen);
}

static void put_line(unsigned char row, const char *text)
{
    char line[39];
    unsigned char length = 0;
    unsigned char previous = (unsigned char)strlen(screen[row]);
    unsigned char n;
    while (*text && length < 38) line[length++] = *text++;
    line[length] = 0;
    if (strcmp(screen[row], line) == 0) return;
    memcpy(screen[row], line, length + 1);

    n = length;
    while (n < previous) line[n++] = ' ';
    line[n] = 0;
    retro_text(1, row, line);
}

static void draw(void)
{
    char text[100];
    Voyage trip;
    int status = finished(&company);
    forecast(&company, destination, &trip);
    put_line(0, "BREAKWATER LEDGER");
    sprintf(text, "%s  DAY %u/%u", company.scenario->name,
            (unsigned)company.day, (unsigned)company.scenario->deadline);
    put_line(1, text);
    sprintf(text, "%s  CASH %ld/%lu", ports[company.port].name,
            company.cash, company.scenario->cash_goal);
    put_line(2, text);
    sprintf(text, "FUEL %u/%u  HULL %u  HOLD %u/%u",
            (unsigned)company.fuel, (unsigned)TANK, (unsigned)company.hull,
            (unsigned)cargo_used(&company), (unsigned)company.capacity);
    put_line(3, text);
    sprintf(text, "FUEL $%u/UNIT  REPAIR $3/POINT", (unsigned)ports[company.port].fuel_price);
    put_line(4, text);
    sprintf(text, "%s: BUY %u SELL %u OWN %u", goods[good].name, buy_price(&company, good),
            sell_price(&company, good), (unsigned)company.cargo[good]);
    put_line(5, text);
    sprintf(text, "TO %s: %uD %uF %uH $%u", ports[destination].name,
            (unsigned)trip.days, (unsigned)trip.fuel, (unsigned)trip.wear, trip.fees);
    put_line(6, text);
    sprintf(text, "%s %s %u/%u +$%u",
            ports[company.scenario->contract_port].name, goods[company.scenario->contract_good].name,
            (unsigned)company.delivered, (unsigned)company.scenario->contract_tons,
            company.scenario->contract_bonus);
    put_line(7, text);
    sprintf(text, "ARRIVAL %s SALE: %u", goods[good].name,
            (unsigned)(market[destination * GOODS + good].sell + (company.day + trip.days + good) % 4));
    put_line(8, text);
    put_line(9, "G GOODS  B BUY  S SELL  L DELIVER");
    put_line(10, "D ROUTE  V SAIL  F FUEL  M REPAIR");
    put_line(11, "U HOLD $180  1/2 NEW GAME  Q QUIT");
    put_line(13, status > 0 ? "CHARTER COMPLETE!" :
             status < 0 ? "DEADLINE MISSED. 1/2 NEW GAME" : notice);
}
#endif

static unsigned char acted, acted_ok;

static void result_message(enum Result result, const char *success)
{
    acted = 1;
    acted_ok = result == OK;
    switch (result) {
    case OK: notice = success; break;
    case NO_MONEY: notice = "INSUFFICIENT CASH"; break;
    case NO_ROOM: notice = "ALREADY FULL"; break;
    case NO_STOCK: notice = "NO MATCHING CARGO IN HOLD"; break;
    case NO_FUEL: notice = "REFUEL BEFORE SAILING"; break;
    case NO_HULL: notice = "REPAIR BEFORE SAILING"; break;
    case SAME_PORT: notice = "CHECK CONTRACT DESTINATION"; break;
    case FINISHED: notice = "PRESS 1 TO 4 FOR A NEW CHARTER"; break;
    }
}

static void choose_scenario(unsigned char index)
{
    start_company(&company, &scenarios[index]);
    good = 0;
    destination = 1;
    notice = "TRADE AND FULFIL YOUR CONTRACT";
}

#ifdef RETRO_TEST_HOOKS
/* Test hooks of the Tests pane (never compiled into a real build). Each engine exposes the same three things:
 * test_endings, the table of its endings (id strings); test_ending(), the index of the ending reached or -1 while
 * the game goes on; and test_dump(), its observable state as key=value lines that script assertions read. */
#include <stdio.h>
static const char *const test_endings[] = {"win", "deadline"};
static int test_ending(void)
{
    int status = finished(&company);
    return status > 0 ? 0 : status < 0 ? 1 : -1;
}
static void test_dump(void)
{
    printf("day=%u\ncash=%ld\nport=%u\nhold=%u\ndelivered=%u\n", (unsigned)company.day, company.cash, (unsigned)company.port, (unsigned)cargo_used(&company), (unsigned)company.delivered);
}
#endif

int main(void)
{
    int key, before;
    if (!retro_open("Breakwater Ledger")) return 1;
    retro_music(1);
    choose_scenario(0);
    clear_screen();
    draw();
    for (;;) {
        key = retro_poll_key();
        if (!key) { retro_wait_frame(); continue; }
        before = finished(&company);
        acted = 0;
        switch (key) {
        case '1': choose_scenario(0); break;
        case '2': choose_scenario(1); break;
        case '3': case '4':
            if (key - '1' < SCENARIOS_COUNT) choose_scenario((unsigned char)(key - '1'));
            break;
        case 'g': case 'G': good = (good + 1) % GOODS; break;
        case 'd': case 'D':
            do { destination = (destination + 1) % PORTS; } while (destination == company.port);
            break;
        case 'b': case 'B': result_message(buy_cargo(&company, good), "CARGO BOUGHT"); break;
        case 's': case 'S': result_message(sell_cargo(&company, good), "CARGO SOLD"); break;
        case 'f': case 'F': result_message(service_ship(&company, 0), "FUEL BOUGHT"); break;
        case 'm': case 'M': result_message(service_ship(&company, 1), "HULL REPAIRED"); break;
        case 'u': case 'U': result_message(charter_hold(&company), "EXTRA HOLD CHARTERED"); break;
        case 'l': case 'L': result_message(deliver_contract(&company), "CONTRACT CARGO DELIVERED"); break;
        case 'v': case 'V':
            if (destination == company.port) break;
            result_message(sail(&company, destination), "ARRIVED AT PORT");
            if (destination == company.port) destination = (destination + 1) % PORTS;
            break;
        case RETRO_REDRAW: clear_screen(); break;
        case 'q': case 'Q': case RETRO_QUIT: retro_close(); return 0;
        default: continue;
        }
        if (!before && finished(&company) > 0) {
            retro_sfx(SFX_JINGLE_CHARTER_DONE);
#if !RETRO_GRAPHICS
            retro_beep();
#endif
        } else if (acted) {
            if (!acted_ok) retro_sfx(SFX_ALERT);
            else if (key == 'b' || key == 'B' || key == 's' || key == 'S') retro_sfx(SFX_COIN);
            else if (key == 'v' || key == 'V') retro_sfx(SFX_SAIL);
            else retro_sfx(SFX_CONFIRM);
        }
        draw();
    }
}
