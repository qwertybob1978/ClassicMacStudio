# Platforms, examples and tests

The New Project wizard creates editable games and applications. Pick a platform and profile first to see the
templates that fit the target. For a game manual or capture, use the [game gallery](./games-overview.md).

| Platform | Toolchain and run target |
|---|---|
| [Macintosh](platforms/macintosh.md) | Retro68, Mini vMac or Basilisk II for 68k, PowerPC candidate |
| [MS-DOS / PC](platforms/dos-pc.md) | Open Watcom, DOSBox-X or PCem, FreeRTOS/LVGL forms |
| [Amiga](platforms/amiga.md) | amiga-gcc, WinUAE |
| [Commodore 64 / 128](platforms/commodore-64.md) | cc65, VICE |
| [Commodore 64 Ultimate](platforms/commodore-64.md#commodore-64-ultimate) | cc65, VICE or Ultimate hardware |
| [Apple II](platforms/apple-ii.md) | cc65, AppleCommander, AppleWin |
| [CP/M on the C128](platforms/commodore-64.md#commodore-128-z80-console) | Z88DK, VICE in C128 Z80 mode |
| [Atari 8-bit](platforms/atari-8bit.md) | cc65, Altirra (games, text programs, spreadsheet, word processor, form designer) |
| [ZX Spectrum](platforms/zx-spectrum.md) | Z88DK, Fuse (games, text programs, spreadsheet, word processor, form designer) |
| [Commodore VIC-20](platforms/vic-20.md) | cc65, VICE xvic (two puzzle games and text programs; word processor and form designer with 32 KB) |
| [Atari ST and STE](platforms/atari-st.md) | m68k-atari-mintelf GCC, Hatari with EmuTOS |
| [Acorn Archimedes](platforms/archimedes.md) | GCCSDK APCS-26, ArcEm |
| [Acorn Risc PC / A7000](platforms/archimedes.md) | GCCSDK (32-bit), RPCEmu |
| [MSX1 / MSX2](platforms/msx.md) | Z88DK, openMSX |
| [Nintendo NES](platforms/nes.md) | cc65, Mesen |
| [Sega Master System and Game Gear](platforms/sega.md) | Z88DK, Mesen |
| [Atari Lynx](platforms/lynx.md) | cc65, Handy (RetroArch) |
| [Sega Mega Drive](platforms/megadrive.md) | SGDK (m68k GCC), BlastEm |
| [Commodore PET](platforms/commodore-pet.md) | cc65, VICE xpet (text programs and games) |
| [Commodore Plus/4 and C16](platforms/commodore-plus4.md) | cc65, VICE xplus4 (text programs and games) |
| [Oric Atmos and Telestrat](platforms/oric.md) | cc65, Oricutron (text programs and games; not run) |
| [BBC Micro and Master 128](platforms/bbc-micro.md) | cc65, B-em (MODE 7 text programs and games on a bootable DFS disk) |
| [Amstrad CPC](platforms/amstrad-cpc.md) | Z88DK, Caprice32 (mode 1 text programs, games and spreadsheet on an AMSDOS disk) |
| [TRS-80 Model 4 and 4P](platforms/trs-80.md) | Z88DK, trs80gp (80 x 24 text and block graphics, games and spreadsheet on a self-booting disk, /CMD file) |
| [Exidy Sorcerer](platforms/exidy-sorcerer.md) | Z88DK, MAME (64 x 30 character programs, games and spreadsheet on cassette; your own ROMs) |
| [Osborne 1](platforms/osborne-1.md) | Z88DK, MAME (CP/M text programs, games, spreadsheet and word processor on an Osborne floppy image; not yet booted on an Osborne) |
| [Game Boy and Game Boy Color](platforms/gameboy.md) | GBDK-2020, SameBoy (cartridge ROMs; text program and six games) |

## Desktop application example: Spreadsheet

Choose **Desktop application > Spreadsheet** on a supported profile. Every version uses a portable formula
engine for cell references and ranges, dependency-ordered recalculation and circular reference detection.
The [spreadsheet reference](spreadsheet-formulas.md) describes the formula language, errors and text file format.
See the platform guides for the frontend, capacity, controls and observed results.

### Save and open are tested

The spreadsheet and word processor share portable file I/O tests. To check a generated application on
your target, uncomment `#define SS_SELFTEST` in `src/ss_config.h` or `#define WP_SELFTEST` in
`src/wp_config.h`. Build & Run saves, clears, reloads and compares a test file and reports SELFTEST PASS or FAIL.
Run a second time with the same writable media to check that the file survives restart. Put the comment
back before returning to normal use. The platform guides describe which runs use disposable media.

## Flight examples: Lantern Reach and Thistle Raid

[Lantern Reach](games/types/simulation/space/lantern-reach.md) and
[Thistle Raid](games/types/shooter/shoot-em-up/thistle-raid.md) are offered for MS-DOS (VGA and Hercules), Amiga and
Macintosh, with native 1-bit editions for Hercules and the Macintosh Plus and SE.

## First person example: Ridgefall

[Ridgefall](games/types/shooter/first-person/ridgefall.md) is offered for the MS-DOS VGA profile (386 or better). Other
platforms get it only after their edition has been built and measured; the 8-bit machines without an accelerator
(C64, C128, Apple II, CP/M) are not planned as real-time editions (memory and speed).

## Game screenshots across platforms

**HCM · Where in the Museum is my Home Computer?** Walk seven rooms of the HomeComputerMuseum in Helmond (three
era galleries, the shop, the library, the repair area and the café), collect clues from people and exhibits,
look at nine computers and attach the right medium to the right machine before closing time. The editions convert museum photographs for the selected display or use text illustrations.
[Play HCM](games/types/adventure/investigation/hcm.md) · [HomeComputerMuseum](https://www.homecomputermuseum.nl/en/)

![HCM's 1970s gallery in VGA 256 colours](images/games/hcm-dos-vga-gallery.png)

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
The gallery shows recorded graphical runs. Check the platform guide for the templates offered on the selected profile.

| | |
|---|---|
| ![Flip Fields on an Amiga 1200](images/games/flip-fields-amiga.png)<br>Flip Fields, Amiga 1200 | ![Twenty-One Table on a Commodore 64](images/games/twentyone-table-c64.png)<br>Twenty-One Table, Commodore 64 |
| ![Lucky Reels on a Macintosh Plus](images/games/lucky-reels-mac-plus.png)<br>Lucky Reels, Macintosh Plus | ![Lucky Reels on an Apple IIe](images/games/lucky-reels-apple2.png)<br>Lucky Reels, Apple IIe |

### Real-time game templates

| Game | Target profiles | Workspace |
|---|---|---|
| [Mars Conquest](games/types/strategy/rts/mars-conquest.md) | Macintosh mono and colour, DOS Hercules/CGA/VGA, Amiga, C64, C128 native 40-column, C64 Ultimate and enhanced Apple IIe 128 KB | Two missions with target-specific routes, artwork, controls and HUDs. Level, Tech tree, Units and Tests open directly from the workspace. |

Besides the puzzle, sports, management and strategy games, the wizard offers real-time games (graphics only), each a
complete workspace with its own manual: Cellar Chase (maze chase), **Starfall Guard** (fixed-screen shooter), **Ember
Ledges** (single-screen platformer), **Comet Courier** (side-scrolling platformer with springs, keycard and blaster), **Canyon Strike** (horizontal scrolling shooter), **Sunset Circuit** (pseudo-3D racing, see its table below) and **Torchlight Crypt** (top-down
action adventure). The gallery shows examples on the Amiga 1200 and Commodore 64.

| | Amiga 1200 (WinUAE) | Commodore 64 (VICE) |
|---|---|---|
| Starfall Guard | ![Starfall Guard on an Amiga](images/games/starfall-guard-amiga-1200.png) | ![Starfall Guard on a C64](images/games/starfall-guard-c64.png) |
| Ember Ledges | ![Ember Ledges on an Amiga](images/games/ember-ledges-amiga-1200.png) | ![Ember Ledges on a C64](images/games/ember-ledges-c64.png) |
| Comet Courier | ![Comet Courier on an Amiga](images/games/comet-courier-amiga-1200.png) | ![Comet Courier on a C64](images/games/comet-courier-c64.png) |
| Canyon Strike | ![Canyon Strike on an Amiga](images/games/canyon-strike-amiga-1200.png) | ![Canyon Strike on a C64](images/games/canyon-strike-c64.png) |
| Torchlight Crypt | ![Torchlight Crypt on an Amiga](images/games/torchlight-crypt-amiga-1200.png) | ![Torchlight Crypt on a C64](images/games/torchlight-crypt-c64.png) |

Sunset Circuit (`sunset-circuit+gfx`) uses the Track editor. These captures show the road on four platforms.

| Amiga 1200 (WinUAE) | Commodore 64 (VICE) |
|---|---|
| ![Sunset Circuit on an Amiga](images/games/sunset-circuit-amiga-1200.png) | ![Sunset Circuit on a C64](images/games/sunset-circuit-c64.png) |
| **DOS VGA (DOSBox-X)** | **Macintosh Plus (Mini vMac)** |
| ![Sunset Circuit in DOS VGA](images/games/sunset-circuit-dos-vga.png) | ![Sunset Circuit on a Macintosh Plus](images/games/sunset-circuit-mac-plus.png) |


[Orbit Pinball](games/types/action/pinball/scrolling-pinball.md) uses a scrolling table with editable bumpers,
lanes and targets. These captures show the graphical edition.

| Amiga 1200 (WinUAE) | MS-DOS VGA (DOSBox-X) | Macintosh Plus (Mini vMac) |
|---|---|---|
| ![Orbit Pinball on an Amiga](images/games/orbit-pinball-amiga-1200.png) | ![Orbit Pinball on DOS VGA](images/games/orbit-pinball-dos-vga.png) | ![Orbit Pinball on a Mac Plus](images/games/orbit-pinball-mac-plus.png) |

### Editing more example games

- [Vector Arena](games/types/action/arena/vector-arena.md) uses mesh geometry and scene poses.
- [Crypt Delve](games/types/role-playing/dungeon/crypt-delve.md) uses seeded generation recipes.
- [Pong Duel](games/types/sports/local-multiplayer/pong-duel.md) provides configurable controls and options.
- [Metro Planner](games/types/simulation/city-builder/metro-planner.md) uses rule tables, tile art and a sound sheet.
- [Bellroot Caravan](games/types/role-playing/party/bellroot-caravan.md), [Floodplain Signals](games/types/strategy/tactics/floodplain-signals.md), [Kiln Circuit](games/types/action/fighting/kiln-circuit.md) and [Glass Archive](games/types/action/stealth/glass-archive.md) provide party RPG, tactics, fighting and stealth examples.

### Desktop application example: Word processor

The word processor combines a portable C editing core with the target's user interface. Choose the template
from **Desktop application** and use the [word processor instructions](userManual.md#word-processor-examples)
for the common workflow. The platform guides cover controls and file limits.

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
