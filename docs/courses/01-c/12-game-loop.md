# 12. Input, timing and the game loop

## Goal

At the end you can describe the loop at the heart of a game, read the keyboard without waiting, and tune how a
character jumps.

## Words you need

- **Frame**: one picture of a moving game.
- **Game loop**: the loop that reads input, updates the game and draws, again and again.
- **Tick**: one step of time, for example one frame.
- **Fixed point**: a way to store fractions in whole numbers, here as eighths.

## The loop

This is the heart of Ember Ledges, a platform game:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/ledge_main.c -->
```c
    while (running) {
        key = retro_poll_key();
        switch (key) {
        case 'a': case 'A': ledge_move = -1; break;
        case 'd': case 'D': ledge_move = 1; break;
```

After the `switch` it calls `ledge_tick()` when the game is not paused, and then `draw_frame(paused)`. So each turn of
the loop does three things:

1. **input**: what did the player do?
2. **update**: what happens in the world in one tick?
3. **draw**: show the result.

`retro_poll_key` **does not wait**. It returns 0 when no key was pressed. If it waited, the enemies would stop between
key presses.

The keys only set a wish (`ledge_move`, `ledge_jump`). The update decides what really happens: a wall may stop the
move. This is the difference between **input** and **rules**.

## Where the time comes from

The DOS drawing code waits for the screen's vertical retrace before it shows a frame. **Vertical retrace** is the short
pause in which the screen moves back to the top. So the loop runs at most once for each screen refresh, and the game
runs at about the same speed on a fast and a slow PC, as long as the PC is fast enough to draw in time.

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/retro_gfx_dos.c -->
```c
    unsigned long guard = 0;
    while ((inp(port) & 8) && ++guard < 200000UL) { }
    guard = 0;
    while (!(inp(port) & 8) && ++guard < 200000UL) { }
```

`inp` reads a **port**: a numbered connection to hardware. The `guard` counter stops the loop if the hardware never
answers. A loop that waits for hardware should always have a way out.

## A jump in whole numbers

The processor of an old PC is slow with fractions. The game stores the vertical speed in eighths of a dot per tick:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/ledge_engine.h -->
```c
    ledge_vy += tuning[0].gravity;
    if (ledge_vy > 40) ledge_vy = 40;
    total = ledge_vy + ledge_vsub;
    dy = total / 8;
    ledge_vsub = (short)(total % 8);
```

`dy` is the number of whole dots to move now. `ledge_vsub` keeps the rest for the next tick. A jump sets the speed to
`-jump_speed`; gravity then adds to it each tick, so the hero slows, stops and falls. The numbers are in the table
`tuning` of `assets/data/ledge.cmdata`.

The same idea in a small program:

<!-- program: jump/jump.c -->
```c
#include <stdio.h>

#define GRAVITY 3
#define JUMP_SPEED 38

int main(void)
{
    int speed = -JUMP_SPEED;
    int part = 0;
    int y = 0;
    int highest = 0;
    int total;

    while (speed < 0) {
        speed += GRAVITY;
        total = speed + part;
        y += total / 8;
        part = total % 8;
        if (y < highest) {
            highest = y;
        }
    }
    printf("height %d\n", -highest);
    return 0;
}
```

<!-- output: jump -->
```text
height 27
```

## Follow along

1. Create an **Ember Ledges (graphics)** project (Hercules profile). Build, play and jump with `W` or the space bar.
2. Open `assets/data/ledge.cmdata` in the **Data** editor. Change `jump_speed` to 45. Build and jump again.

## Exercises

1. **A heavier world.** Set `gravity` to 5. Play. Then use the small program to find the new jump height.
   *Check:* the height is lower than 27.
2. **Pause with help.** The game pauses with `P`. Add the key `M` that also pauses, by changing `src/main.c`.
   *Check:* `M` stops and starts the game.
3. **Fixed steps.** In the small program, count how many ticks pass before the hero starts to fall.
   *Check:* 13 ticks with the numbers above.

[Solutions](solutions/12-game-loop.md)

## Common mistakes

- Waiting for a key inside the loop.
- Counting time by the number of loop turns when the loop has no brake.
- Moving more than one cell in a tick and passing through a wall. The game moves one dot at a time for this reason.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
