# ClassicMacStudio User Manual

This manual explains how to do things in the IDE. For architecture, file formats and extension points see the
[developer manual](developerManual.md). The [README](../README.md) shows the same game running on every platform.

## 1. Create a project

1. **File > New**. Pick a **platform** (Macintosh, MS-DOS, Amiga, Commodore 64/128, Apple II, CP/M).
2. Pick the OS **version** and the **hardware** (target profile). For DOS the card decides the graphics mode:
   VGA, CGA 320 or 640, Hercules. Steps with a single choice are skipped.
3. Pick the **software type**: *Desktop* (an application with forms and widgets) or *Game*.
4. Pick a **template**. Games come as a text version and as a graphical version ("(graphics)"). The example games
   (Depot Shift, Touchline Cup, Breakwater Ledger, Watershed Councils, the portable puzzle) come as text and graphics; the
   real-time games (Cellar Chase maze chase, Starfall Guard fixed shooter, Ember Ledges platformer, Canyon Strike scrolling
   shooter, Torchlight Crypt top-down adventure) only as graphics, because they need the frame loop. The Apple II does not
   offer Watershed Councils, Canyon Strike or Torchlight Crypt (they do not fit its program memory). All of them are
   templates: the whole example workspace is copied into your project, including its assets, so you can change it.
5. Choose the project file name. The IDE creates the workspace folders described below.

## 2. The workspace

```
MyGame/
  MyGame.cmideproj     project file
  src/                 your code and generated headers (main.c, engine, backend)
  assets/data/         tables (.cmdata) and strategy maps (.cmhex)
  assets/sprites/      sprite datasets (.cmsprites)
  assets/tiles/ charsets/ palettes/ animations/ entities/ sound/ maps/   (only the kinds the game can use)
  docs/  build/  README.md  .gitignore
```

Editors save into their own `assets/` folder. Projects made by older versions keep their flat `assets/` folder and
still open.

## 3. Which editors you see

The IDE only shows editors that make sense. Two things decide it: what the platform can do (a CP/M text game has no
sprite editor; only C64, Amiga and Apple II have a charset editor) and what the project is.

| Project | Editors shown by default |
|---|---|
| Application | Widget designer, Flow |
| Grid puzzle game | Sprites, Tiles, Palette, Data, Sound |
| Turn-based sports, management game | Sprites, Palette, Data, Sound |
| Map strategy game | Sprites, Palette, Data, Sound, Map strategy |
| Real-time action game | Sprites, Tiles, Palette, Data, Animation, Entities, Sound |

Palette appears only on machines with programmable colours. **Window > Editors** turns any editor the platform supports
on or off for the open project; your choice is saved in `editors.cmprefs` next to the project file. Use it to
- add the **Widget designer** to a game that has menus, a title screen or dialogs, and
- add **Sprites**, **Data** or **Sound** to an application that wants icons, tables or sound effects.

## 4. Build and run

**Run** selects the emulator for the platform (WinUAE, VICE, AppleWin, DOSBox-X or PCem, Mini vMac or Basilisk II).
**Build & Run** compiles with the platform's toolchain and starts the emulator. The toolchains and emulators are not
included; see [toolchain and emulator setup](toolchain-and-emulators.md). Game manuals are under `docs/games/`.

## 5. Editing assets

- **Sprites**: pick a format for the machine, draw, then *Save dataset* / *Load dataset*; *Export* writes C data for the
  platform's hardware format. Games from the wizard already contain their art in `assets/sprites`.
- **Data**: edit tables (levels, teams, goods) in a grid; *Validate* checks them (the Depot Shift level pack is solved
  by a search). The game's headers are generated from the table.
- **Sound**: a tracker for the platform's sound chip (SID, Paula, OPL, speaker, Mac snd).
- **Map strategy**: hex or province maps for the strategy game.

## Real-time game templates and their editors

Each real-time game opens the editors that fit it (Window > Editors changes that):

| Template | Sprites | Tiles | Data | Entities | What you can change |
|---|---|---|---|---|---|
| Cellar Chase (maze) | yes | yes | yes | yes | art; the cellar is `maze_rows` in `src/maze_engine.h` |
| Starfall Guard (fixed shooter) | yes | no | yes | yes | art; tuning table (lives, speeds, bombs) in Data |
| Ember Ledges (platformer) | yes | yes | yes | no | art; tuning table (jump, gravity, speed) in Data; levels in `src/ledge_engine.h` |
| Canyon Strike (scrolling shooter) | yes | yes | yes | yes | art; tuning, `terrain` and `spawns` tables in Data |
| Torchlight Crypt (top-down adventure) | yes | yes | yes | yes | art; tuning table in Data; rooms in `src/crypt_engine.h` |

Edit a table in the Data editor, save, and **Build and Run**: the table is exported to `<game>_data.h` and the game reads
it. The Entities editor opens a starter file (`assets/entities/*.cments`) with the game's monster or enemy types and
waves, which you can extend as a design aid. Each game has a manual under `docs/games/types/` with its controls.
