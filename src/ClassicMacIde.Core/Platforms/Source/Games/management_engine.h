#ifndef CMS_MANAGEMENT_ENGINE_H
#define CMS_MANAGEMENT_ENGINE_H

#define PORTS 4
#define GOODS 3
#define MAX_HULL 100
#define TANK 40

#include "harbor_data.h"

#if GOODS_COUNT != GOODS || PORTS_COUNT != PORTS || MARKET_COUNT != PORTS * GOODS || ROUTES_COUNT != PORTS * PORTS || SCENARIOS_COUNT < 2
#error Breakwater Ledger requires 3 goods, 4 ports, 12 market rows, 16 routes and at least 2 scenarios
#endif

typedef scenarios_row Scenario;

typedef struct {
    const Scenario *scenario;
    long cash;
    unsigned short day;
    unsigned char port, fuel, hull, capacity, delivered;
    unsigned char cargo[GOODS];
} Company;

typedef struct {
    unsigned char days, fuel, wear;
    unsigned short fees;
} Voyage;

enum Result { OK, NO_MONEY, NO_ROOM, NO_STOCK, NO_FUEL, NO_HULL, SAME_PORT, FINISHED };

static int finished(const Company *company)
{
    if (company->cash >= (long)company->scenario->cash_goal &&
        company->delivered == company->scenario->contract_tons &&
        company->day <= company->scenario->deadline) return 1;
    if (company->day > company->scenario->deadline || company->cash < 0) return -1;
    return 0;
}

static void start_company(Company *company, const Scenario *scenario)
{
    unsigned char i;
    company->scenario = scenario;
    company->cash = (long)scenario->opening_cash;
    company->day = 1;
    company->port = 0;
    company->fuel = 18;
    company->hull = MAX_HULL;
    company->capacity = 12;
    company->delivered = 0;
    for (i = 0; i < GOODS; ++i) company->cargo[i] = 0;
}

static unsigned char cargo_used(const Company *company)
{
    unsigned char i, used = 0;
    for (i = 0; i < GOODS; ++i) used += company->cargo[i];
    return used;
}

static unsigned short buy_price(const Company *company, unsigned char good)
{
    return market[company->port * GOODS + good].buy + (company->day + good) % 4;
}

static unsigned short sell_price(const Company *company, unsigned char good)
{
    return market[company->port * GOODS + good].sell + (company->day + good) % 4;
}

static enum Result buy_cargo(Company *company, unsigned char good)
{
    unsigned short price = buy_price(company, good);
    if (finished(company)) return FINISHED;
    if (cargo_used(company) >= company->capacity) return NO_ROOM;
    if (company->cash < price) return NO_MONEY;
    company->cash -= price;
    ++company->cargo[good];
    return OK;
}

static enum Result sell_cargo(Company *company, unsigned char good)
{
    if (finished(company)) return FINISHED;
    if (!company->cargo[good]) return NO_STOCK;
    --company->cargo[good];
    company->cash += sell_price(company, good);
    return OK;
}

static enum Result service_ship(Company *company, int repair)
{
    unsigned char *level = repair ? &company->hull : &company->fuel;
    unsigned char limit = repair ? MAX_HULL : TANK;
    unsigned char amount = repair ? 12 : 5;
    unsigned short unit_price = repair ? 3 : ports[company->port].fuel_price;
    unsigned short price;
    if (finished(company)) return FINISHED;
    if (*level == limit) return NO_ROOM;
    if (amount > limit - *level) amount = limit - *level;
    price = amount * unit_price;
    if (company->cash < price) return NO_MONEY;
    company->cash -= price;
    *level += amount;
    return OK;
}

static enum Result charter_hold(Company *company)
{
    if (finished(company)) return FINISHED;
    if (company->capacity == 20) return NO_ROOM;
    if (company->cash < 180) return NO_MONEY;
    company->cash -= 180;
    company->capacity = 20;
    return OK;
}

static enum Result deliver_contract(Company *company)
{
    unsigned char good = company->scenario->contract_good;
    if (finished(company)) return FINISHED;
    if (company->port != company->scenario->contract_port ||
        company->delivered == company->scenario->contract_tons) return SAME_PORT;
    if (!company->cargo[good]) return NO_STOCK;
    --company->cargo[good];
    ++company->delivered;
    company->cash += sell_price(company, good) + company->scenario->contract_bonus;
    return OK;
}

static void forecast(const Company *company, unsigned char destination, Voyage *trip)
{
    unsigned char distance = routes[company->port * PORTS + destination].days;
    unsigned char swell = (company->day + destination * 2) % 5 == 0;
    trip->days = distance + swell;
    trip->fuel = distance * 3 + swell * 2;
    trip->wear = distance * 4 + swell * 7;
    trip->fees = 8 + 5 * trip->days;
}

static enum Result sail(Company *company, unsigned char destination)
{
    Voyage trip;
    if (finished(company)) return FINISHED;
    if (destination == company->port) return SAME_PORT;
    forecast(company, destination, &trip);
    if (company->fuel < trip.fuel) return NO_FUEL;
    if (company->hull <= trip.wear) return NO_HULL;
    if (company->cash < trip.fees) return NO_MONEY;
    company->day += trip.days;
    company->fuel -= trip.fuel;
    company->hull -= trip.wear;
    company->cash -= trip.fees;
    company->port = destination;
    return OK;
}

#endif
