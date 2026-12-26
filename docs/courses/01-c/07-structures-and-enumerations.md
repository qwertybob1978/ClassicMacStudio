# 7. Structures and enumerations

## Goal

At the end you can group related values in a structure, give names to choices with an enumeration, and change the units
of a strategy game.

## Words you need

- **Structure** (`struct`): a group of values with names, that travel together.
- **Member**: one value inside a structure.
- **Enumeration** (`enum`): a list of named whole numbers.

## A structure

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/strategy_engine.h -->
```c
typedef struct {
    unsigned char cell, side, type, strength, moves;
} Unit;
```

A `Unit` is one soldier or scout on the map: where it is, which side it belongs to, its kind, its strength and how many
moves it has left. `typedef` gives the structure the short name `Unit`. The game keeps an array of them:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/strategy_engine.h -->
```c
static Unit units[UNIT_LIMIT];
```

Use a dot to reach a member: `units[0].strength`. With a pointer to a structure, use `->` (chapter 8).

A structure can be copied with `=`. It cannot be compared with `==`; compare the members you care about.

## An enumeration

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/strategy_engine.h -->
```c
enum MoveResult { MOVED, CANNOT_ENTER, NEED_MOVES, UNIT_BLOCKED, DEFEATED };
```

`MOVED` is 0, `CANNOT_ENTER` is 1 and so on. A function that returns a `MoveResult` says in words what happened. A
reader does not have to remember what 2 means.

## A program

<!-- program: units/units.c -->
```c
#include <stdio.h>

typedef enum { UNIT_SCOUT, UNIT_GUARD } UnitKind;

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
    default:
        return "unknown";
    }
}

int main(void)
{
    Soldier army[2] = { { UNIT_SCOUT, 8 }, { UNIT_GUARD, 10 } };
    int i;

    for (i = 0; i < 2; ++i) {
        printf("%s %d\n", kind_name(army[i].kind), army[i].strength);
    }
    return 0;
}
```

<!-- output: units -->
```text
scout 8
guard 10
```

`switch` picks one `case` by value. `return` leaves the function, so no `break` is needed here.

## Follow along

1. Create a **Watershed Councils (graphics)** project (Hercules profile). Build and play a few turns.
2. In `src/strategy_engine.h`, find `recruit`. It sets the price and the strength of a new unit:

   <!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/strategy_engine.h -->
   ```c
       unsigned char price = type == GUARD ? 7 : 4;
   ```

## Exercises

1. **Cheaper guards.** Make a guard cost 5 instead of 7.
   *Check:* after recruiting a guard, your gold falls by 5.
2. **Stronger scouts.** A new scout has strength 8. Make it 9. Look for `units[i].strength` in `recruit`.
   *Check:* the build succeeds and a new scout shows strength 9.
3. **A new kind.** In the small program above, add `UNIT_ARCHER` with strength 6.
   *Check:* a third line `archer 6` is printed.

[Solutions](solutions/07-structures-and-enumerations.md)

## Common mistakes

- Forgetting the `;` after the closing brace of a `struct` or `enum`.
- A `case` without `break` or `return`: the code continues into the next case.
- Making a member `char` and expecting it to hold 300.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
