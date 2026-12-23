
# ClassicStudio (formerly known as ClassicMacStudio)

ClassicStudio is a Windows WPF IDE for writing C programs and games for classic computers, and it is no longer
only for the Macintosh. I decided to merge x86Studio and ClassicMacStudio for a more modular architecture allowing for
even more platforms. **Recently I received my Thea1200, so I wanted to program for the Amiga as well. This is the latest addition.**

The IDE consists of many (and the list is growing) example mini-games. They are meant to be simple and understandable.
In my repo there is an analysis of all game types that have been made, summarized in a number of **archetypes**.
Each archetype should be represented by at least one sample game, it is used as **Proof of Concept** to demonstrate and teach.

**Why this project?** Because I am a retro computer collector and having those machines makes me
wonder if I can actually do something useful with them, such as writing a game for them. 
Secondly, I share this to help my fellow collectors to enjoy their systems more too. 
That's also the reason this software is released under GPLv3. It prevents commercial use, as
it would defeat the purpose. 

RetroComputing is about sharing the fun, so feel free to fork and make your 
own version, but even better - create it within the scope of this project by joining.

If you like this project, and want to contribute other than programming:
[support by buying me a coffee ](https://www.paypal.com/donate/?hosted_button_id=JGSPTGV6QTP8W)

The code is C / C++ only (depending on compiler and platform support) - the reason is obvious: I find 
it has the greatest presence in all platforms I like, C is everywhere and it is still a worthy platform to learn.
C is supported on every today's microcontroller, and it is an efficient language I think every serious programmer should know.
C++ builds on that foundation, and incorporates most of today's principles of code reuse, OOP, design patterns and more.

Do I use AI/LLMs? Yes, but the architecture is strictly under my supervision. AI is a force accelerator and without
it I could also build it but would take ages longer. The IDE is not the end, it is meant as a creative starting point.
You can use it to build your own games from scratch, or build upon an example. You can even connect it to AI, as
I have implemented an MCP server on every level. Whatever you want. 

Summary:
One workspace format, one set of editors (form/widget designer, sprites, tiles, data, sound
tracker, map and entity editors) and one Build & Run loop serve these platforms: the classic **Macintosh** (Retro68,
68k System 7), **Commodore 64 and 128** (cc65, VICE), the **Commodore 64 Ultimate** (cc65, VICE with a 16 MB REU, deployment to the
device over its network API), **Apple II** (cc65, AppleWin), **Commodore Amiga**
(amiga-gcc, WinUAE), **MS-DOS PCs** from the 8088 to the 386 and later (Open Watcom, DOSBox-X, PCem) and **CP/M**
(Z88DK, Commodore 128 Z80 mode). The design goal is a Delphi/C++Builder-style loop: edit a form, bind events to C
handlers, build, and run in an emulator for the machine. The complete Build & Run path is verified on the monochrome
Mac SE and has generated color QuickDraw smoke apps running in Basilisk II with Color Classic and PowerBook ROMs; the
other platforms are shown further down.

DOS programs and games use the **mouse** through the standard INT 33h driver interface (DOSBox-X's built-in driver, or a
driver you supply such as CuteMouse/CTMouse or the Microsoft Mouse driver; nothing is bundled) and still run keyboard
only when there is none; see the user manual, "Mouse in DOS programs".

Third-party tools, ROMs and disk images are never shipped: **Tools > Options** holds one directory per tool (Retro68
in WSL, Open Watcom, DOSBox-X, PCem and its ROMs, VICE, cc65, AppleWin/AppleCommander, Z88DK, WinUAE and the Amiga
files, Mini vMac, Basilisk II, Mac ROMs and disk images) with a green/red indicator for each.

## Install

Run the ClassicStudio Windows x64 setup executable. Setup installs for the current user by default and offers an
all-users install, a Start menu shortcut and an optional desktop shortcut. The framework-dependent setup requires
the x64 .NET 10 Desktop Runtime. The self-contained setup includes it, see the 1st release installer!

See [Installing tools](docs/installing-tools.md) to set up Build & Run (or run `scripts/windows/install-tools.ps1` to download the emulators and compilers and set the IDE paths in one step), or [build the installer](docs/developerManual.md#build-the-windows-installer) from a source checkout.

## What you can do with it

- **Start** from a wizard that lists your last 20 projects or creates a new one; menus and target profiles show only what the open platform needs.
- **Design** forms and desktop applications with a widget designer for each platform (System 7 controls, LVGL, PETSCII and
  pixel-graphics windows), then bind events to C handlers.
- **Build games** from complete example workspaces: puzzle, sports, management, strategy, real-time action, adventure and
  more, each with the sprite, tile, palette, data, sound, entity, rules, scene, track and charset editors that fit it.
- **Play four editable examples** covering party RPGs, grid tactics, fighting and stealth in Bellroot Caravan, Floodplain Signals, Kiln Circuit and Glass Archive, each with editable scores and ending tests.
- **Build games** from complete example workspaces: puzzle, sports, management, strategy, real-time action, adventure,
  pseudo-3D racing (Sunset Circuit, using the Track editor) and more, each with the sprite, tile, palette, data, sound, entity, rules, scene, track and charset editors that fit it.
- **Play table games**: Flip Fields (board), Twenty-One Table (cards) and Lucky Reels (casino), see [Flip Fields](docs/games/types/board/reversi/flip-fields.md), [Twenty-One Table](docs/games/types/cards/blackjack/twentyone-table.md) and [Lucky Reels](docs/games/types/casino/slot-machine/lucky-reels.md).
- **Simulate a city** with Metro Planner: zone, build roads and power, set taxes and survive disasters, with rule tables in the Data editor.
- **Model, generate and configure** with Mesh, Generator and Config. Vector Arena uses exported mesh geometry, Crypt
  Delve generates seeded floors, and Pong Duel uses configurable controls and options. Mesh supports Mac, DOS, Amiga,
  C64/C128 and enhanced 128 KB Apple IIe. Generator and Config also support 64 KB Apple II and CP/M, with target limits
  documented in the [user manual](docs/userManual.md#generator).
- **Compose** music in a Music designer with its own ribbon, inspector, instrument and mixer panes, MIDI/MOD import and MIDI keyboard recording. Preview has play/pause/rewind, a selectable output device with an intended-device warning, and bundled MOD/MIDI examples (the MODs are by CityXen, used with credit; licences in `MUSIC-EXAMPLES-LICENSES.md`).
- **Use every voice**: a voice budget per platform (music, effect-reserved and shared voices), a balance model that never clips, an arranger, and 1, 2, 4 or 8 SIDs on the Commodore 64 Ultimate, in the Music designer and in the exports; see the [user manual](docs/userManual.md) and [developer manual](docs/developerManual.md).
- **Games with sound**: the graphical example games play an original tune and genre-suited effects (a portable sound layer over the SID, Paula, PC speaker, Mac Sound Manager and Apple II speaker), mute with M, and keep their music in a `.cmsound` document that opens in the Music designer; its Game sound export rewrites `src/game_sound.h`.
- **Test** every ending of a game with generated control scripts, and **run** the result in an emulator for the machine.
- **Edit game maps and art visually** with the Level editor, tile matrix and seam test. Level imports C maps,
  edits tile, collision and object layers, and exports C headers. Tiles, Sprites and Palette share the game's artwork
  and save with the workspace. Cellar Chase ships with an editable maze. See [Editing a level](docs/userManual.md#editing-a-level).
- **Work your way**: a docking workspace with one big central editor area (all editors as tabs), Project and Components on the left, the Inspector on the right and Output along the bottom; side panes appear only for the editor in front (a form shows its toolbox and inspector, the Music designer its instruments, inspector and mixer) and every pane stays reachable from the Window drop-down; tabs and panes can be dragged, floated, auto-hidden, saved and reset as layouts, light and dark themes, built-in help (F1), an MCP server for AI
  assistants, and one directory setting per third-party tool under **Tools > Options**.

![A game project: all editors as tabs of the central area, Project on the left, Output along the bottom](docs/images/ide-code-editor.png)

![An application project with the widget designer](docs/images/ide-designer.png)

![Mesh editor showing the Vector Arena ship](docs/images/editors/mesh.png)

## Same idea, every machine

The same game built through the IDE's own pipeline on different machines, and desktop applications written for each platform:

| | |
|---|---|
| ![Depot Shift on an Amiga 1200](docs/images/games/depot-amiga-1200.png)<br>Amiga 1200 (WinUAE) | ![Depot Shift on a Commodore 64](docs/images/games/depot-c64.png)<br>Commodore 64 (VICE) |
| ![Depot Shift on an Apple IIe](docs/images/games/depot-apple2.png)<br>Apple IIe (AppleWin) | ![Depot Shift on a Macintosh Plus](docs/images/games/depot-mac-plus.png)<br>Macintosh Plus (Mini vMac) |

**HCM**, a museum mystery with photographs converted for each machine (DOS VGA, 256 colours): seven rooms, five cases.
[Manual](docs/games/types/adventure/investigation/hcm.md)

![HCM, a museum mystery, in 256-colour DOS VGA](docs/images/games/hcm-dos-vga-gallery.png)

| | |
|---|---|
| ![Spreadsheet on the Amiga 1200](docs/images/apps/spreadsheet-amiga-1200.png)<br>A spreadsheet on the Amiga 1200 | ![Word processor on a Mac Plus](docs/images/apps/word-processor-mac-plus.png)<br>A word processor on a Macintosh Plus |
| ![Spreadsheet on the Amiga 1200 in 640 x 512 high resolution](docs/images/apps/spreadsheet-amiga-1200-hires.png)<br>The spreadsheet in 640 x 512 high resolution on an Amiga 1200 | ![Graphical form on a Commodore 64](docs/images/gfxwin-c64-form.png)<br>A graphical form on the Commodore 64 |

## Learn more

- [Game archetype progress](docs/game-progress.md): which game types have examples and manuals, and what is still open.
- [Commodore 64 Ultimate platform](docs/platform-specs/c64-ultimate.md): the `c64u` target (turbo clock, 16 MB REU, large cartridges, network deploy) and the plan for advanced editions of the games. The platform skeleton is implemented (phase 1: wizard entry, build, runtime modules, cartridge writer, VICE with REU, deployment to the device); it was tested in VICE and against a fake server because no device was available: the [hardware checklist](docs/hardware-checklist-c64u.md) is for the first run on a real Ultimate.
- [Game specifications](docs/game-specs/mars-conquest.md): build-ready specs for [Mars Conquest](docs/game-specs/mars-conquest.md) (real-time strategy) and [Ridgefall](docs/game-specs/bump-mapped-fps.md) (bump-mapped first-person shooter), written for an LLM or a developer. Editor specifications: [Level](docs/editor-specs/level-editor.md), [Tech](docs/editor-specs/tech-editor.md), [Terrain](docs/editor-specs/terrain-editor.md) and [Unit](docs/editor-specs/unit-editor.md) editors.
- [Game overview](docs/games-overview.md): one real screenshot of every example game on every target.
- [Improvement manual](docs/improvement-manual.md): where assembler and platform tricks would speed up the games, in general and per platform.
- [ROMs, system disks and licensed media](docs/roms-and-media.md): how to obtain what the tool installer (`scripts/windows/install-tools.ps1`) never downloads.
- [WYSIWYG editing plan](docs/wysiwyg-editing.md): which levels have no visual editor yet, and the plan for a level editor and live game view.
- [Improvement manual](docs/improvement-manual.md) tracks the game rendering changes, optional frame counter, platform switches and pending emulator checks.
- [Installing tools](docs/installing-tools.md) for your target platform after setup.
- [Getting started](docs/getting-started.md): requirements, WSL and Retro68, emulators, building the IDE, first-run checks.
- [User manual](docs/userManual.md): step-by-step tasks for every editor, platform and example.
- **Orbit Pinball**: an original scrolling pinball table with integer physics, bumpers, lanes, drop targets, tilt and three balls, edited in the Data editor, with sound and ending tests (Macintosh, MS-DOS, Amiga); see its [manual](docs/games/types/action/pinball/scrolling-pinball.md).
- [Platforms, examples and tests](docs/platforms-and-examples.md): the example games and applications on every platform,
  workspaces, editor layouts and the game test panel.
- [Developer manual](docs/developerManual.md): architecture, file formats and extension points.
- [Tutorials](tutorial/README.md) and the [documentation index](docs/README.md).
- [Serial and transfer components](docs/serial-and-transfer.md), the [serial agent](docs/serial-agent-deployment.md) and the
  [compatibility matrix](docs/compatibility-matrix.md).
- [Development and validation](docs/development.md).

## License

This repository is licensed under GNU GPLv3; see [LICENSE](LICENSE). Projects, templates, examples and tutorial samples
created with the IDE carry a GPLv3 header comment in each source file and a `LICENSE-NOTICE.md` in the project root.

This project is released under GPLv3.

Commercial licensing options are available from the copyright holder.
The existence of the GPLv3 version does not limit the copyright holder's
right to grant separate commercial licenses under different terms.
