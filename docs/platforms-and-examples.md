# Platforms, example games and applications, workspaces and tests

The same IDE builds for the Macintosh, MS-DOS, Amiga, Commodore 64/128, the Commodore 64 Ultimate, Apple II and CP/M. This page shows the example games and desktop applications created from the **File > New** wizard, the project workspace layout, the editors per project kind and the game test panel. Back to the [README](../README.md).

| Example | Authoring asset | Targets |
|---|---|---|
| [Vector Arena](games/types/action/arena/vector-arena.md) | Mesh and scene poses | Mac, DOS, Amiga, C64/C128, enhanced 128 KB Apple IIe |
| [Metro Planner](games/types/simulation/city-builder/metro-planner.md) | Rule tables, tile art, sound sheet | Mac, DOS, Amiga |
| [Crypt Delve](games/types/role-playing/dungeon/crypt-delve.md) | Seeded generator recipes | All six platforms. Graphics available on compatible display profiles. |
| [Pong Duel](games/types/sports/local-multiplayer/pong-duel.md) | Input bindings and settings | All six platforms. Device support follows the selected platform. |

### Party RPG, tactics, fighting and stealth

| Example | Mac | DOS | Amiga | C64 | Enhanced 128 KB IIe | Other Apple II | CP/M |
|---|---|---|---|---|---|---|---|
| [Bellroot Caravan](games/types/role-playing/party/bellroot-caravan.md) | Graphics or text | Graphics or text | Graphics or text | Compact graphics or text | Compact graphics or text | Text | Text |
| [Floodplain Signals](games/types/strategy/tactics/floodplain-signals.md) | Graphics or text | Graphics or text | Graphics or text | Compact graphics or text | Compact graphics or text | Text | Text |
| [Kiln Circuit](games/types/action/fighting/kiln-circuit.md) | Graphics | Graphics | Graphics | Graphics | Graphics | ? | ? |
| [Glass Archive](games/types/action/stealth/glass-archive.md) | Graphics | Graphics | Graphics | Compact graphics | Compact graphics | ? | ? |

The keyboard is the default on every target. Config exposes joystick or paddle bindings where the platform supports
them. Graphical editions use the shared sound layer, with effects only on Apple II. The graphics columns describe
template availability. All four DOS VGA editions and both DOS text editions passed the Open Watcom build. The
screenshots in the linked manuals are host captures.

## Commodore 64 Ultimate

The Commodore 64 Ultimate (`c64u`) is its own platform with three hardware profiles (Ultimate 64 and Commodore 64 Ultimate, Elite-II, 1 MHz without REU). In this first step every example and desktop application of the Commodore 64 column is offered on it and builds to the same program (the C64 editions; the same games are excluded for size as on the C64). The advanced editions that use the turbo clock, the 16 MB REU and cartridges (Orbit Pinball and Metro Planner included, Mars Conquest and Ridgefall) are planned in the [platform specification](platform-specs/c64-ultimate.md). Run on the device with *Run > Run on Hardware*; the first run on a real device follows the [hardware checklist](./hardware-checklist-c64u.md).

## Desktop application example: Spreadsheet

New Project > Desktop application > **Spreadsheet** creates a working spreadsheet on every platform, built from one
portable formula engine (cell grid, numbers, text, formulas with `+ - * / ^`, parentheses, cell references and ranges,
`SUM AVERAGE MIN MAX COUNT IF ABS ROUND`, dependency-ordered recalculation, circular reference detection, `#DIV/0!`
style errors, a text save format). Each platform shows its own strengths: a System 7 window with menus, toolbar, scroll
bars and a QuickDraw chart on the Mac; a 640x480 VGA GUI on DOS; a 16-colour Intuition screen on the Amiga; an 80-column
Commodore 128, a 40-column Commodore 64, an 80-column Apple IIe and a CP/M terminal with VisiCalc-style commands.
See [the formula language and file format](spreadsheet-formulas.md) and the screenshots in `docs/images/apps`.

![Spreadsheet on the Macintosh Plus](images/apps/spreadsheet-mac-plus.png)
![Spreadsheet on MS-DOS VGA](images/apps/spreadsheet-dos-vga.png)
![Spreadsheet on the Amiga 1200](images/apps/spreadsheet-amiga-1200.png)
![Spreadsheet on the Commodore 64](images/apps/spreadsheet-c64.png)

### Amiga high-resolution variant (A1200 and other 640 x 480+ profiles)

The Amiga spreadsheet and word processor come in two sizes, chosen from the profile when the project is created:

* **Compact** (Amiga 500, 500 Plus, 600, 2000, the plain "Amiga 1200 - 320 x 256" profile and every Kickstart 1.3
  machine): a 640 x 256 spreadsheet screen with 16 colours, the 320 x 256 LVGL word processor.
* **High resolution** (profiles whose screen is 640 wide and at least 480 high, for example
  *Amiga 1200 (AGA) - 640 x 512, Hires interlaced 256 colors*, the A4000 and the interlaced and productivity profiles of
  the ECS machines): a 640 x 512 interlaced screen. The spreadsheet has taller cells and a taller toolbar and shows
  28 rows at a time instead of 18; the word processor uses Montserrat 16 / 18, a single-row toolbar, 64 columns by 17
  rows and, on an AGA machine, a true 256-colour screen. The low end never limits the high end: the choice is a
  compile-time define (`SS_HIRES_LACE` in `ss_config.h`, `WP_HIRES` in `wp_config.h` and `GUI_WIDTH/GUI_HEIGHT` in
  `gui_config.h`) written by the New Project wizard for the profile.

![Spreadsheet on an Amiga 1200, 640 x 512 interlaced](images/apps/spreadsheet-amiga-1200-hires.png)
![Word processor on an Amiga 1200, 640 x 512 interlaced](images/apps/word-processor-amiga-1200-hires.png)

### Save and open are tested

Every spreadsheet and word processor saves and opens real files (`ss_save` / `ss_load` in `sheet.c`, `wp_save` /
`wp_load` in `wp_core.c`). The portable cores are unit-tested on the host (a whole 26 x 100 sheet and a filled
document are written, read back and compared cell by cell, in the double, fixed point and cc65 low-level file builds).
Each program also has a **self-test** build define (`SS_SELFTEST` in `ss_config.h`, `WP_SELFTEST` in `wp_config.h`): at
start-up it saves, clears, reloads and compares, then shows SELFTEST PASS or FAIL; if the file is already there from an
earlier run it loads that one instead, which proves the data outlives the program ("restart").

| Program | Host unit test | Live self-test (emulator) | Restart check |
|---|---|---|---|
| Amiga spreadsheet, A1200 640 x 512 | yes | PASS (WinUAE) | PASS |
| Amiga word processor, A1200 640 x 512 | yes | PASS (WinUAE) | PASS |
| Amiga word processor, compact (A1200 320 x 256 profile) | yes | PASS (WinUAE) | not run |
| Amiga spreadsheet, compact 640 x 256 (A500+, Kickstart 2.04) | yes | PASS (WinUAE) | PASS |
| Amiga spreadsheet, A500 (Kickstart 1.3) | yes | not run: needs the IEEE math library, which Kickstart 1.3 lacks | |
| Commodore 64 spreadsheet | yes (cc65 file code) | PASS (VICE) | not possible: the autostart disk is temporary |
| Commodore 64 word processor | yes | PASS (VICE) | not possible: the autostart disk is temporary |
| Commodore 128 (native 80 column) | yes | not run: the self-test build does not fit the 35 KB bank | |
| Apple IIe spreadsheet | yes | PASS (AppleWin) | PASS |
| Apple IIe word processor | yes | PASS (AppleWin) | PASS |
| MS-DOS spreadsheet, VGA | yes | PASS (DOSBox-X) | PASS |
| MS-DOS word processor, text mode | yes | PASS (DOSBox-X) | not run |
| MS-DOS word processor, LVGL Hercules | yes | PASS (DOSBox-X) | not run |
| Macintosh Plus spreadsheet | yes | PASS (Mini vMac) | not possible: the run volume is disposable |
| Macintosh word processor | yes (document format) | not run (Standard File dialogs) | |
| CP/M spreadsheet and word processor | yes | not run (the C128 CP/M session needs typed commands after the boot) | |
| Color Classic, PowerBook | - | skipped (needs BasiliskII) | |

Self-test results, restarted programs where the table says PASS:

![Spreadsheet on the Amiga 1200 after a restart](images/apps/selftest/spreadsheet-amiga-1200-hires-restart.png)
![Word processor on the Amiga 1200 after a restart](images/apps/selftest/word-processor-amiga-1200-hires-restart.png)
![Spreadsheet on the Apple IIe after a restart](images/apps/selftest/spreadsheet-apple2-restart.png)
![Spreadsheet on MS-DOS after a restart](images/apps/selftest/spreadsheet-dos-restart.png)
![Spreadsheet on a Macintosh Plus](images/apps/selftest/spreadsheet-mac-plus.png)
![Word processor on a Commodore 64](images/apps/selftest/word-processor-c64.png)

The self-test found two real faults that are fixed: on the Apple II the ProDOS `open()` of cc65 needs a 1 KB buffer from
the heap and the spreadsheet (and the 8000 byte word processor) left none, so Save and Open failed with ENOMEM (the grid
is now 8 x 16 with a 512 byte text pool, the document 6000 bytes); and on the cc65 machines the shared file buffer kept
bytes left over from a previous Open and wrote them into the next saved file.

## One IDE, many machines: the same game on every platform

**HCM · Where in the Museum is my Home Computer?** Walk seven rooms of the HomeComputerMuseum in Helmond (three
era galleries, the shop, the library, the repair area and the café), collect clues from people and exhibits,
look at nine computers and attach the right medium to the right machine before closing time. Photographs from
the museum site are converted to each target: 256 colours on DOS VGA, 32 pens with a Paula theme on the Amiga,
multicolour with SID on the C64, ordered dither on the Mac and ASCII art in the text editions.
[Play HCM](games/types/adventure/investigation/hcm.md) · [HomeComputerMuseum](https://www.homecomputermuseum.nl/en/)

![HCM's 1970s gallery in VGA 256 colours](images/games/hcm-dos-vga-gallery.png)

ClassicStudio started as a classic Macintosh IDE and now builds for several retro platforms from one workspace
format: Macintosh (Retro68), MS-DOS (Open Watcom, FreeRTOS + LVGL), Amiga (amiga-gcc), Commodore 64/128 and Apple II
(cc65) and CP/M (Z88DK). Each platform has its own editors, target profiles, emulator runner and widget set (LVGL on
DOS and Amiga, a PETSCII window toolkit on the C64/C128, System 7 controls on the Mac). The Mac also offers the LVGL
widget set as an extra desktop template, "LVGL form": the same designer, widget ribbon and generated code as DOS and
the Amiga, drawn through QuickDraw (1-bit on the Plus/SE, 256 colours on colour Macs).

![LVGL form on a Mac Plus (Mini vMac)](images/mac-lvgl-form.png)

The Commodore 64 and 128 have two form designers. "Text-mode form (petwin)" builds PETSCII windows; **"Graphical form
(gfxwin)"** builds a GEOS-like pixel-graphics desktop (title-barred windows, buttons, check boxes, radio buttons, text
fields, list boxes, drop-downs, sliders, progress bars, a menu bar with drop-down menus, icons and a pointer driven by
joystick, 1351 mouse or keyboard) in the VIC-II hires bitmap, and on the C128 80-column display in the VDC 640 x 200
bitmap. Text is set in a proportional bitmap font, so every label fits its widget. The template is offered on every C64
and C128 hardware profile; see the [user manual](userManual.md#graphical-form-gfxwin-on-the-c64-and-c128).

| C64 (VICE x64sc) | C128 VDC 80 columns (VICE x128) |
|---|---|
| ![gfxwin form on a C64](images/gfxwin-c64-form.png) | ![gfxwin form on a C128 VDC](images/gfxwin-c128-vdc.png) |

The pictures below are the same game, *Depot Shift* (a Sokoban-style puzzle), created from the same wizard template and
built and run through the IDE's own pipeline in an emulator for each machine. The game logic and the 8x8 art are shared;
only a small graphics backend per machine differs.

| | |
|---|---|
| ![Depot Shift on an Amiga 1200](images/games/depot-amiga-1200.png)<br>Amiga 1200 (WinUAE) | ![Depot Shift on a Commodore 64](images/games/depot-c64.png)<br>Commodore 64 (VICE) |
| ![Depot Shift on an Apple IIe](images/games/depot-apple2.png)<br>Apple IIe (AppleWin) | ![Depot Shift on a Macintosh Plus](images/games/depot-mac-plus.png)<br>Macintosh Plus, 1-bit (Mini vMac) |
| ![Depot Shift on DOS Hercules](images/games/depot-dos-hercules.png)<br>MS-DOS, Hercules (DOSBox-X) |

Three table games run on the Rules and Data editors: **Flip Fields** (board, a Reversi-style game with a computer player),
**Twenty-One Table** (cards, blackjack-style with a bankroll) and **Lucky Reels** (casino, a three-reel slot machine). Each
has a text and a graphics template and a manual: [Flip Fields](games/types/board/reversi/flip-fields.md),
[Twenty-One Table](games/types/cards/blackjack/twentyone-table.md), [Lucky Reels](games/types/casino/slot-machine/lucky-reels.md).
They were built through the IDE pipeline and run on the C64, Amiga 1200, Apple IIe, Macintosh Plus and DOS VGA; the CP/M
text variants are covered by the host tests only. The graphics templates are not offered where the machine cannot hold the
board art, and the Apple II uses the Hi-Res backend.

| | |
|---|---|
| ![Flip Fields on an Amiga 1200](images/games/flip-fields-amiga.png)<br>Flip Fields, Amiga 1200 | ![Twenty-One Table on a Commodore 64](images/games/twentyone-table-c64.png)<br>Twenty-One Table, Commodore 64 |
| ![Lucky Reels on a Macintosh Plus](images/games/lucky-reels-mac-plus.png)<br>Lucky Reels, Macintosh Plus | ![Lucky Reels on an Apple IIe](images/games/lucky-reels-apple2.png)<br>Lucky Reels, Apple IIe |

Colours differ because each machine has its own palette and graphics hardware (the C64 uses multicolour bitmap mode,
the Apple II mixes two Hi-Res colours, the Mac and Hercules dither to black and white).

### Real-time game templates

Besides the puzzle, sports, management and strategy games, the wizard offers five real-time games (graphics only), each a
complete workspace with its own manual: Cellar Chase (maze chase), **Starfall Guard** (fixed-screen shooter), **Ember
Ledges** (single-screen platformer), **Comet Courier** (side-scrolling platformer with springs, keycard and blaster), **Canyon Strike** (horizontal scrolling shooter), **Sunset Circuit** (pseudo-3D racing, see its table below) and **Torchlight Crypt** (top-down
action adventure). The same four newest games on the Amiga 1200 (WinUAE) and the Commodore 64 (VICE), built through the
IDE pipeline:

| | Amiga 1200 (WinUAE) | Commodore 64 (VICE) |
|---|---|---|
| Starfall Guard | ![Starfall Guard on an Amiga](images/games/starfall-guard-amiga-1200.png) | ![Starfall Guard on a C64](images/games/starfall-guard-c64.png) |
| Ember Ledges | ![Ember Ledges on an Amiga](images/games/ember-ledges-amiga-1200.png) | ![Ember Ledges on a C64](images/games/ember-ledges-c64.png) |
| Comet Courier | ![Comet Courier on an Amiga](images/games/comet-courier-amiga-1200.png) | ![Comet Courier on a C64](images/games/comet-courier-c64.png) |
| Canyon Strike | ![Canyon Strike on an Amiga](images/games/canyon-strike-amiga-1200.png) | ![Canyon Strike on a C64](images/games/canyon-strike-c64.png) |
| Torchlight Crypt | ![Torchlight Crypt on an Amiga](images/games/torchlight-crypt-amiga-1200.png) | ![Torchlight Crypt on a C64](images/games/torchlight-crypt-c64.png) |

Sunset Circuit (`sunset-circuit+gfx`, uses the Track editor) is offered on the Macintosh, DOS, the Amiga and the Commodore 64:

| Amiga 1200 (WinUAE) | Commodore 64 (VICE) |
|---|---|
| ![Sunset Circuit on an Amiga](images/games/sunset-circuit-amiga-1200.png) | ![Sunset Circuit on a C64](images/games/sunset-circuit-c64.png) |
| **DOS VGA (DOSBox-X)** | **Macintosh Plus (Mini vMac)** |
| ![Sunset Circuit in DOS VGA](images/games/sunset-circuit-dos-vga.png) | ![Sunset Circuit on a Macintosh Plus](images/games/sunset-circuit-mac-plus.png) |

The Amiga, Macintosh and C64 builds draw the road from tiles (reduced edition); the C64 runs at a few pictures per second.
It is not offered on the Apple II or CP/M. Its manual is `docs/games/types/racing/pseudo-3d/pseudo-3d-racing.md`.

Comet Courier also runs on Mac, DOS, Amiga and C64, and on the Apple IIe 128K profile. On the Apple II Canyon Strike and Torchlight Crypt are not offered (they do not fit the memory next to the graphics
backend).

**Orbit Pinball** (scrolling pinball, [manual](games/types/action/pinball/scrolling-pinball.md)) is built for the Macintosh, MS-DOS
and the Amiga. It is not offered on the Commodore 64 (code and tables overflow the `$8800` limit), the Apple II (overflows
the 128 KB layout too) or CP/M (no graphics backend):

| Amiga 1200 (WinUAE) | MS-DOS VGA (DOSBox-X) | Macintosh Plus (Mini vMac) |
|---|---|---|
| ![Orbit Pinball on an Amiga](images/games/orbit-pinball-amiga-1200.png) | ![Orbit Pinball on DOS VGA](images/games/orbit-pinball-dos-vga.png) | ![Orbit Pinball on a Mac Plus](images/games/orbit-pinball-mac-plus.png) |

### Desktop application examples: a word processor on every platform

**File > New > Desktop application > Word processor** creates a complete word processor for the platform you picked. All
platforms share one small portable C core (`wp_core.c`: insert and delete, cursor and selection, word wrap, find and
replace, character styles, alignment, word count, load and save) and each platform gets the interface that suits it best,
so the example shows what the machine is good at instead of what the weakest machine can do:

| Platform | Interface |
|---|---|
| Macintosh (System 7, Retro68) | menu bar, icon toolbar (open, save, bold, italic, underline, alignment, font size), scroll bar, proportional fonts and real styles through TextEdit, Standard File open and save |
| MS-DOS (FreeRTOS + LVGL, Open Watcom) | LVGL toolbar and status bar on Hercules and CGA; a text-mode variant with menu bar, mouse and attribute styles for every PC display |
| Amiga (LVGL on Intuition) | two toolbar rows, proportional fonts in two sizes, colour for italic, underline and selection |
| Commodore 64 and 128 (cc65, petwin) | PETSCII menu bar and toolbar row; the C128 80-column mode adds replace and word count |
| Apple II (cc65, `apple2enh`) | 80-column text with a MouseText menu bar and Open-Apple shortcuts |
| CP/M (Z88DK) | ANSI / VT100 terminal with WordStar-style commands (the C128 CP/M console uses its ADM-31 codes) |

![Word processor on a Mac Plus](images/apps/word-processor-mac-plus.png)
![Word processor on an Amiga 1200](images/apps/word-processor-amiga-1200.png)
![Word processor on MS-DOS (Hercules)](images/apps/word-processor-dos-hercules.png)
![Word processor on a Commodore 64](images/apps/word-processor-c64.png)

The toolbar labels are sized from the platform font and checked by a test, so no label is clipped. See the
[user manual](userManual.md#word-processor-examples) and the
[developer manual](developerManual.md#word-processor-examples-portable-core-and-platform-interfaces).

### Projects are complete workspaces

**File > New** walks through platform, version, hardware, software type and template. The example games are templates in
the last step: choosing one copies a complete, working workspace into the folder you picked:

```
MyGame/
  MyGame.cmideproj     project file (platform, target profile)
  src/                 code and generated headers
  assets/              data/ sprites/ tiles/ palettes/ animations/ entities/ sound/ maps/ tests/  (only what the game uses)
  docs/  build/  README.md  .gitignore
```

The editors only show what applies: an application shows the widget designer, a game shows the asset editors that fit its
kind (a Sokoban shows sprites, tiles, data and sound; the real-time games add the entity editor where they use waves or
monsters) and
never an editor the platform cannot use. The **Window** drop-down in the Home ribbon opens any editor or pane, hidden or not.
**Window > Editors** lets you add the widget designer to a game (menus, dialogs)
or sprite, data and sound editors to an application. The editors sit in docking panels (Code, Design, Art, World,
Behaviour) and **Window > Layout** resets, saves and loads the arrangement; each project remembers its own. See the
[user manual](userManual.md).

Puzzle, board, adventure, racing and character-graphics games have their own editors: **Rules** (level packs checked by
a solver), **Scenes** (rooms, hotspots, inventory and a playthrough check), **Track** (pseudo-3D road segments with a live
road view) and **Charset** (8x8 character sets for C64, Apple II and Amiga).

### Game tests: one control script per ending

Every game project has a **Tests** pane (bottom pane, **Window > Editors > Tests**). **Generate all** derives control
scripts that play the game to each of its endings, whatever the game type: the win, the loss, a draw, running out of
time and every story or strategy branch the engine knows (Watershed Councils alone has four endings: conquest,
prosperity, capital lost, out of years). The scripts are `.cmtest` files (versioned JSON in `assets/tests`) with input steps
(keys, joystick, mouse, waits, repeats) and assertions on the game state (score, lives, level, scene, text on screen,
"ended with *win*"). **Run all** compiles the game with gcc against the host backend and plays every script headless,
listing pass or fail per ending and the step a failed assertion was checked after. The win script of a puzzle comes from
the level solver, scene adventures get one script per room without an exit, and all nine portable games ship their
endings table, so the generated tests check a game after you change its art, data or code.

![The Tests pane after Run all on Cellar Chase](images/game-tests-pane.png)
