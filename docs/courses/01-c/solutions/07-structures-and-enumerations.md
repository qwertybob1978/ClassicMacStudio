# Solutions for chapter 7

[Back to the chapter](../07-structures-and-enumerations.md)

## 1 and 2. Cheaper guards and stronger scouts

<!-- project: ch07 watershed-strategy+gfx dos-8088-hercules -->
<!-- edit: src/strategy_engine.h -->
```c
    unsigned char price = type == GUARD ? 7 : 4;
```
```c
    unsigned char price = type == GUARD ? 5 : 4;
```
<!-- edit: src/strategy_engine.h -->
```c
    units[i].strength = type == GUARD ? 10 : 8;
```
```c
    units[i].strength = type == GUARD ? 10 : 9;
```

## 3. A new kind

<!-- program: ch07/units.c -->
```c
#include <stdio.h>

typedef enum { UNIT_SCOUT, UNIT_GUARD, UNIT_ARCHER } UnitKind;

typedef struct {
    UnitKind kind;
    int strength;
} Soldier;

static const char *kind_name(UnitKind kind)
{
    switch (kind) {
    case UNIT_SCOUT:
        return "scout";
    case UNIT_GUARD:
        return "guard";
    case UNIT_ARCHER:
        return "archer";
    default:
        return "unknown";
    }
}

int main(void)
{
    Soldier army[3] = { { UNIT_SCOUT, 8 }, { UNIT_GUARD, 10 }, { UNIT_ARCHER, 6 } };
    int i;

    for (i = 0; i < 3; ++i) {
        printf("%s %d\n", kind_name(army[i].kind), army[i].strength);
    }
    return 0;
}
```

<!-- output: ch07 -->
```text
scout 8
guard 10
archer 6
```

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
