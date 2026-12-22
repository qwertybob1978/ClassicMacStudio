# ClassicMacStudio User Manual

This manual explains how to do things in the IDE. For architecture, file formats and extension points see the
[developer manual](developerManual.md). The [README](../README.md) shows the same game running on every platform.

## 1. Create a project

1. **File > New**. Pick a **platform** (Macintosh, MS-DOS, Amiga, Commodore 64/128, Apple II, CP/M).
2. Pick the OS **version** and the **hardware** (target profile). For DOS the card decides the graphics mode:
   VGA, CGA 320 or 640, Hercules. Steps with a single choice are skipped.
3. Pick the **software type**: *Desktop* (an application with forms and widgets) or *Game*.
4. Pick a **template**. Games come as a text version and as a graphical version ("(graphics)"). The example games
   (Depot Shift, Touchline Cup, Breakwater Ledger, Watershed Councils, Cellar Chase, the portable puzzle) are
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

### The docking workspace

The main window is a docking workspace (AvalonDock). Editors are documents; they are grouped into panels by purpose:

| Panel | Editors |
|---|---|
| Code | the source file you opened from the Project pane |
| Design | Widget designer, Flow (share the Code pane, as the place you author in) |
| Art | Sprites, Tiles, Palette |
| World | Entities |
| Behaviour | Animation, Sound, Data tables, Map strategy |

Code and Design share the main pane; Art, World and Behaviour each get a pane of their own next to it, so a game shows
for example Code, Art and Behaviour side by side. Only the editors that fit the platform and project (see the table
above) appear. The tool panes are **Project** (target profile, component tree, project files), **Components** and
**Inspector** (both only with the widget designer) and **Output** (build output, memory, problems, assistant; it opens
by itself on a build). A **Tests** pane will join them later.

Drag a tab or a pane header to rearrange, drop it on another pane to tab it, drag it out to float it on another monitor,
or use the pin icon to auto-hide a tool pane. **Window > Project / Components / Inspector / Output** and
**Window > Editors** show and hide panes.

**Window > Layout**

- **Reset to default** rebuilds the arrangement for the project's kind (an application opens the designer with
  Components and Inspector; a game opens Code and its asset panels) and forgets the remembered layout of the project.
- **Save layout as...** stores the current arrangement under a name in your settings folder
  (`%LOCALAPPDATA%\ClassicMacStudio\layouts\<name>.cmlayout`).
- **Load layout** applies a saved arrangement; **Delete saved layout** removes one.

Each project also remembers the layout you left it with (`docking.cmlayout` next to `editors.cmprefs`) and comes back
to it; a project you never rearranged writes no file. Editors your project does not use stay hidden whatever a loaded
layout says.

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
