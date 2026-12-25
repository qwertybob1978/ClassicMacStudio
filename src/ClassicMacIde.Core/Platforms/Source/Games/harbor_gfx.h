/* Breakwater Ledger on the graphics layer: icons beside the figures, progress bars for cash and days, and a ship
 * that sails along the quay as the deadline approaches. */
#define RETRO_ART_HARBOR
#include "retro_art.h"
#include "retro_gfx_game.h"
#ifdef RETRO_GFX_MONO_ART
#include "mono_art.h"
#endif

#define SHIP_TILES 16

#if defined(__DOS__)
/* With a mouse the three command lines at the bottom are clickable: each hotspot stands for the key printed there. */
static const RetroGfxHotspot harbor_hotspots[] = {
    RETRO_GFX_HOT(0, 21, 7, 'g'), RETRO_GFX_HOT(8, 21, 5, 'b'), RETRO_GFX_HOT(14, 21, 6, 's'), RETRO_GFX_HOT(21, 21, 9, 'l'),
    RETRO_GFX_HOT(0, 22, 7, 'd'), RETRO_GFX_HOT(8, 22, 6, 'v'), RETRO_GFX_HOT(15, 22, 6, 'f'), RETRO_GFX_HOT(22, 22, 8, 'm'),
    RETRO_GFX_HOT(0, 23, 11, 'u'), RETRO_GFX_HOT(12, 23, 2, '1'), RETRO_GFX_HOT(14, 23, 1, '2'),
    RETRO_GFX_HOT(16, 23, 8, '1'), RETRO_GFX_HOT(25, 23, 6, 'q') };
#endif

static int retro_open(const char *title)
{
    unsigned char i;
    if (retro_gfx_open(title)) return 0;
#if defined(__DOS__)
    retro_gfx_mouse_hotspots(harbor_hotspots, (unsigned char)(sizeof harbor_hotspots / sizeof harbor_hotspots[0]));
#endif
    for (i = 1; i < HARBOR_ART_COUNT; ++i) art_define(i, art_harbor[i]);
    art_define2x(SHIP_TILES, art_harbor[HARBOR_SHIP]);
#ifdef RETRO_GFX_MONO_ART
    mono_art_register(); /* Hercules and compact Macintosh: the whole native screen with its own pictures */
#endif
    return 1;
}

static void clear_screen(void)
{
    unsigned char column;
    retro_gfx_clear(RETRO_BLACK);
    for (column = 0; column < 32; ++column) retro_gfx_tile(column, 19, HARBOR_WAVE);
    retro_gfx_frame(0, 120, 256, 10, RETRO_GREY);
    retro_gfx_frame(0, 132, 256, 10, RETRO_GREY);
}

static void bar(short y, unsigned long value, unsigned long limit, unsigned char color)
{
    short width = limit ? (short)(value >= limit ? 252 : (value * 252ul) / limit) : 0;
    retro_gfx_fill(2, (short)(y + 2), 252, 6, RETRO_BLACK);
    if (width > 0) retro_gfx_fill(2, (short)(y + 2), width, 6, color);
}

static void icon_line(unsigned char row, unsigned char icon, unsigned char color, const char *text)
{
    retro_gfx_tile(0, row, icon);
    gfx_line(2, row, 30, color, text);
}

static void draw(void)
{
    char text[60];
    Voyage trip;
    int status = finished(&company);
    forecast(&company, destination, &trip);
    gfx_line(0, 0, 32, RETRO_YELLOW, "BREAKWATER LEDGER");
    sprintf(text, "%s  DAY %u/%u", company.scenario->name, (unsigned)company.day, (unsigned)company.scenario->deadline);
    gfx_line(0, 1, 32, RETRO_LIGHT_GREEN, text);
    sprintf(text, "%s", ports[company.port].name);
    icon_line(3, HARBOR_ANCHOR, RETRO_WHITE, text);
    sprintf(text, "CASH %ld/%lu", company.cash, company.scenario->cash_goal);
    icon_line(4, HARBOR_COIN, RETRO_YELLOW, text);
    sprintf(text, "FUEL %u/%u  $%u PER UNIT", (unsigned)company.fuel, (unsigned)TANK, (unsigned)ports[company.port].fuel_price);
    icon_line(5, HARBOR_FUEL, RETRO_WHITE, text);
    sprintf(text, "HULL %u  HOLD %u/%u", (unsigned)company.hull, (unsigned)cargo_used(&company), (unsigned)company.capacity);
    icon_line(6, HARBOR_HULL, RETRO_WHITE, text);
    sprintf(text, "%s: BUY %u SELL %u OWN %u", goods[good].name, buy_price(&company, good), sell_price(&company, good),
            (unsigned)company.cargo[good]);
    icon_line(8, (unsigned char)(HARBOR_GRAIN + good), RETRO_WHITE, text);
    sprintf(text, "TO %s: %uD %uF %uH $%u", ports[destination].name, (unsigned)trip.days, (unsigned)trip.fuel, (unsigned)trip.wear, trip.fees);
    icon_line(10, HARBOR_ANCHOR, RETRO_LIGHT_BLUE, text);
    sprintf(text, "%s %s %u/%u +$%u", ports[company.scenario->contract_port].name, goods[company.scenario->contract_good].name,
            (unsigned)company.delivered, (unsigned)company.scenario->contract_tons, company.scenario->contract_bonus);
    icon_line(12, HARBOR_SCROLL, RETRO_WHITE, text);
    sprintf(text, "ARRIVAL %s SALE: %u", goods[good].name,
            (unsigned)(market[destination * GOODS + good].sell + (company.day + trip.days + good) % 4));
    icon_line(13, HARBOR_DAY, RETRO_LIGHT_GREY, text);
    bar(120, company.cash > 0 ? (unsigned long)company.cash : 0ul, company.scenario->cash_goal, RETRO_LIGHT_GREEN);
    bar(132, company.day, company.scenario->deadline, RETRO_YELLOW);
    retro_gfx_sprite_ex(0, (short)((unsigned long)(company.day < company.scenario->deadline ? company.day : company.scenario->deadline) * 232ul /
                                   company.scenario->deadline), 144, SHIP_TILES, 2, 2);
    gfx_line(0, 20, 32, RETRO_YELLOW, status > 0 ? "CHARTER COMPLETE!" : status < 0 ? "DEADLINE MISSED. 1/2 NEW GAME" : notice);
    gfx_line(0, 21, 32, RETRO_LIGHT_GREY, "G GOODS B BUY S SELL L DELIVER");
    gfx_line(0, 22, 32, RETRO_LIGHT_GREY, "D ROUTE V SAIL F FUEL M REPAIR");
    gfx_line(0, 23, 32, RETRO_LIGHT_GREY, "U HOLD $180 1/2 NEW GAME Q QUIT");
    retro_gfx_present();
}
