# 16. Data in assets, not in code

## Goal

At the end you can change levels and numbers without touching code, and explain how a data file becomes a C header.

## Words you need

- **Asset**: a file with content for the program: a picture, a level, a table, a sound.
- **Editor**: a tool that shows the content so you can change it directly.
- **Generated file**: a file that a tool writes. You do not edit it by hand.
- **Data-driven design**: the program's behaviour comes from data.

## The flow

```
assets/data/ledge.cmdata  --editor-->  you change values
          |
          +--build-->  src/ledge_data.h  --compiler-->  the program
```

In a project of the IDE:

| Folder | Contents | Editor |
|---|---|---|
| `assets/data` | tables (`.cmdata`) | Data |
| `assets/levels` | maps (`.cmlevel`) | Level |
| `assets/sprites` | pictures (`.cmsprites`) | Sprites |
| `assets/rules` | rules of card and board games (`.cmrules`) | Rules |
| `assets/sound` | effects and music (`.cmsound`) | Sound |

The build writes C headers into `src/`. **Do not edit these headers.** The next build overwrites them.

The engine then includes the header and checks that the data is sensible:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/ledge_engine.h -->
```c
#if SCREENS_COUNT < LEDGE_H || SCREENS_COUNT % LEDGE_H != 0
#error The screens table needs 21 rows for each level
#endif
#define LEDGE_LEVELS (SCREENS_COUNT / LEDGE_H)
```

`#error` stops the build with your own message. A mistake in the data is found when you build, not when a player
reaches level 3.

## Why this is better than code

- A designer can change the game without knowing C.
- A table has limits (a `Min` and a `Max`), and the editor keeps them.
- One change in one place affects every machine that the game is built for.

## Follow along

1. Create an **Ember Ledges (graphics)** project. Open `assets/data/ledge.cmdata` in the **Data** editor. Look at the
   two tables: `tuning` (numbers) and `screens` (21 rows of 32 characters for each level).
2. Create a **Cellar Chase (graphics)** project. Open `assets/levels/maze.cmlevel` in the **Level** editor. Paint a
   wall, **Validate**, save, build.
3. Open the generated file `src/maze_level.h` and find your wall. Do not change it.

## Exercises

1. **A new platform.** In Ember Ledges, add a short ledge (`=`) to the first screen.
   *Check:* the hero can stand on it.
2. **A new level.** Add 21 more rows to the `screens` table.
   *Check:* finishing level 1 leads to your level. If the number of rows is wrong, the build stops with the message
   above.
3. **A broken level.** Remove the `P` (the hero's start) from a level and test it. What happens? Which check would you
   add to the engine, and where?

[Solutions](solutions/16-data-in-assets.md)

## Common mistakes

- Editing `*_data.h` or `*_level.h` by hand.
- A row with the wrong length.
- Forgetting to save before building.

## Further reading

- [Editor specifications](../../editor-specs.md) describe the common rules of the editors.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
