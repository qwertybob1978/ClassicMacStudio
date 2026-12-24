# ClassicStudio

ClassicStudio is a Windows WPF IDE for writing C programs and games for classic computers. It provides
one workspace format, visual editors for applications and games, and a Build & Run workflow for each supported target.

The project grew out of the author's interest in programming the machines in their retro collection.
The example games illustrate game archetypes with small, editable projects that you can use to learn or
start a new game. Contributions and forks are welcome. [Support the project](https://www.paypal.com/donate/?hosted_button_id=JGSPTGV6QTP8W)
Note: scroll all the way down to see part of my collection 😉

## Platforms

| Platform | Toolchain and run target |
|---|---|
| [Macintosh](docs/platforms/macintosh.md) | Retro68, Mini vMac or Basilisk II for 68k, PowerPC candidate |
| [MS-DOS / PC](docs/platforms/dos-pc.md) | Open Watcom, DOSBox-X or PCem, FreeRTOS/LVGL forms |
| [Amiga](docs/platforms/amiga.md) | amiga-gcc, WinUAE |
| [Commodore 64 / 128](docs/platforms/commodore-64.md) | cc65, VICE |
| [Commodore 64 Ultimate](docs/platforms/commodore-64.md#commodore-64-ultimate) | cc65, VICE or Ultimate hardware |
| [Apple II](docs/platforms/apple-ii.md) | cc65, AppleCommander, AppleWin |
| [CP/M on the C128](docs/platforms/commodore-64.md#commodore-128-z80-console) | Z88DK, VICE in C128 Z80 mode |
| [Atari 8-bit](docs/platforms/atari-8bit.md) | cc65, Altirra (games, text programs, spreadsheet, word processor, form designer) |
| [ZX Spectrum](docs/platforms/zx-spectrum.md) | Z88DK, Fuse (games, text programs, spreadsheet, word processor, form designer) |
| [Commodore VIC-20](docs/platforms/vic-20.md) | cc65, VICE xvic (two puzzle games and text programs; word processor and form designer with 32 KB) |
| [Atari ST and STE](docs/platforms/atari-st.md) | m68k-atari-mintelf GCC, Hatari with EmuTOS |
| [Acorn Archimedes](docs/platforms/archimedes.md) | GCCSDK APCS-26, ArcEm |
| [Acorn Risc PC / A7000](docs/platforms/archimedes.md) | GCCSDK (32-bit), RPCEmu |
| [MSX1 / MSX2](docs/platforms/msx.md) | Z88DK, openMSX |
| [Commodore PET](docs/platforms/commodore-pet.md) | cc65, VICE xpet (text programs and games) |
| [Commodore Plus/4 and C16](docs/platforms/commodore-plus4.md) | cc65, VICE xplus4 (text programs and games) |
| [Oric Atmos and Telestrat](docs/platforms/oric.md) | cc65, Oricutron (text programs and games; not run) |
| [BBC Micro and Master 128](docs/platforms/bbc-micro.md) | cc65, B-em (MODE 7 text programs and games on a bootable DFS disk) |
| [Amstrad CPC](docs/platforms/amstrad-cpc.md) | Z88DK, Caprice32 (mode 1 text programs, games and spreadsheet on an AMSDOS disk) |

![Mars Conquest on an Atari ST with a monochrome monitor, in Hatari](docs/images/platforms/atari-st-mars-mono.png)

DOS projects can also run on an emulated XT, 386 or Pentium with the graphics card of your choice: **Run > PCem** boots
the build from a floppy made with your own DOS disk ([how](docs/platforms/dos-pc.md#run-in-pcem)).

The platform guides list project templates, compilers, emulator options, media requirements and compatibility.
Use **Tools > Options** to configure your local installs.
After a build, save a floppy image from **Home > Disk image**, or choose **Write to floppy** to use Greaseweazle or
OpenCBM on supported Commodore drives. **Tools > Floppy Setup Wizard** guides detection and a drive test; **Tools > Floppy Hardware** holds all settings.
The XUM1541 route checks the detected IEC drive and can format a 1541 disk after confirmation.
Greaseweazle setup lists Windows COM ports and checks the configured drive type against the disk format.
Macintosh exports support 400 KB, 800 KB and 1.44 MB HFS floppies. DOS exports support 360 KB, 720 KB, 1.2 MB and
1.44 MB FAT12 floppies. Commodore exports support D64, D71 and D81. Atari 8-bit builds make a bootable ATR, ZX Spectrum builds a +3
DSK and VIC-20 builds a D64. Atari ST builds save ST and MSA images. Acorn builds make a bootable 800 KB ADFS disc. MSX disk builds make a 720 KB (or 360 KB) FAT12 DSK.


![Spreadsheet on RISC OS 5](docs/images/platforms/riscpc-spreadsheet.png)
![Depot Shift on an Archimedes](docs/images/platforms/archimedes-depot-shift.png)
[Floppy hardware guide](docs/floppy-hardware.md)

## Install

Run the ClassicStudio Windows x64 setup executable. Setup installs for the current user by default and offers an
all-users install, a Start menu shortcut and an optional desktop shortcut. The framework-dependent setup requires
the x64 .NET 10 Desktop Runtime. The self-contained setup includes it.

See [Installing tools](docs/installing-tools.md) to set up Build & Run (or run `scripts/windows/install-tools.ps1` or **Help > Install tools** in the IDE, to download the emulators and compilers and set the IDE paths in one step), or [build the installer](docs/developerManual.md#build-the-windows-installer) from a source checkout.
The tool installer includes Basilisk II and Greaseweazle. Select the optional `xum1541` component for OpenCBM.
Windows COM port lists can be refreshed from Greaseweazle setup and the serial windows.

## What you can do with it 

The IDE supports C, the language closest to machine language available on every platform, also in the 'old' days. To get an idea, start here:

- Build and play **Mars Conquest**, a two-mission real-time strategy campaign with dedicated Macintosh, DOS, Amiga, VIC-II, Commodore 64 Ultimate and enhanced Apple IIe editions (the Hercules and Macintosh 1-bit editions run full screen with native 1-bit art), a context sensitive command panel, mouse support and save and load. Edit the maps, tech tree, units, story, controls and audio in the game workspace. [Mars Conquest manual](docs/games/types/strategy/rts/mars-conquest.md)

  <img src="docs/images/overview/mars-conquest-hercules.png" width="480" alt="Mars Conquest on the Hercules graphics page: a selected unit with its health and its order panel">

  <img src="docs/images/overview/mars-conquest-mac-plus.png" width="480" alt="Mars Conquest on the Macintosh Plus in full-screen 1-bit graphics: a selected Fornax with its health and the Fossor it trains">

  <img src="docs/images/overview/mars-conquest-dos-vga-preview.png" width="384" alt="The DOS VGA command post in the ClassicStudio host preview">

- **Start** from a wizard that lists your last 20 projects or creates a build-ready sample workspace. Form templates open in the designer, and source-based samples open their C entry file.
- **Reuse projects** with **File > Save Project as Template** and **New from Template**. A `.cmspkg` template carries editable source and assets into a new workspace.
- **Build incrementally** on Macintosh with a CMake cache in each workspace. The build directory contains the application disk, MacBinary and linked program for deployment and memory reporting.
- **Design** forms and desktop applications with the widget designer on supported platforms, then bind events to C handlers. The word processor and spreadsheet use target-specific interfaces.
- **Play four editable examples** covering party RPGs, grid tactics, fighting and stealth in Bellroot Caravan, Floodplain Signals, Kiln Circuit and Glass Archive, each with editable scores and ending tests.
- **Build games** from complete example workspaces: puzzle, sports, management, strategy, real-time action, adventure,
  pseudo-3D racing (Sunset Circuit, using the Track editor) and more, each with the sprite, tile, palette, data, sound, entity, rules, scene, track and charset editors that fit it.
- **Play table games**: Flip Fields (board), Twenty-One Table (cards) and Lucky Reels (casino), see [Flip Fields](docs/games/types/board/reversi/flip-fields.md), [Twenty-One Table](docs/games/types/cards/blackjack/twentyone-table.md) and [Lucky Reels](docs/games/types/casino/slot-machine/lucky-reels.md).
- **Processor and coprocessor choice for DOS**: compile for the 8088, NEC V20/V30 or 80286, with automatic, no or required 8087/80287/80387 floating point.
- **Extended PC support for DOS**: one menu item adds a C API (`xpc.h`) to a DOS project for expanded memory (LIM EMS, 4 MB with a [PicoMEM](https://github.com/FreddyVRetro/ISA-PicoMEM) card) and the card's command interface, USB devices, Wi-Fi status, clock and floppy images. Programs keep running without the hardware. See [Extended PC support](docs/userManual.md#extended-pc-support-picomem-and-ems).
- **Simulate a city** with Metro Planner: zone, build roads and power, set taxes and survive disasters, with rule tables in the Data editor.
- **Model, generate and configure** with Mesh, Generator and Config. Vector Arena uses exported mesh geometry, Crypt
  Delve generates seeded floors, and Pong Duel uses configurable controls and options. Mesh supports Mac, DOS, Amiga,
  C64/C128 and enhanced 128 KB Apple IIe. Generator and Config also support 64 KB Apple II and CP/M, with target limits
  documented in the [user manual](docs/userManual.md#generator).
- **Compose** music in a Music designer with its own ribbon, inspector, instrument and mixer panes, MIDI/MOD import and MIDI keyboard recording. Preview has play/pause/rewind, a selectable output device with an intended-device warning, and bundled MOD/MIDI examples (the MODs are by CityXen, used with credit; licences in `MUSIC-EXAMPLES-LICENSES.md`).
- **Game audio** uses scores and effects from editable `.cmsound` documents. The Music designer exports them to `src/game_sound.h` for editions that support audio.
- **Use every voice**: a voice budget per platform (music, effect-reserved and shared voices), a balance model that never clips, an arranger, and 1, 2, 4 or 8 SIDs on the Commodore 64 Ultimate, in the Music designer and in the exports; see the [user manual](docs/userManual.md) and [developer manual](docs/developerManual.md). The [sound tutorial](docs/sound-tutorial.md) arranges a song over eight SIDs, with a ready project (Grieg, Bach or the original *Neon Horizon*) under *Help > Create SID music tutorial project*.
- **Ridgefall**: a first person shooter in a bump-mapped landscape for MS-DOS VGA (386 or better), with maps (in a Terrain editor with a 3D view), art, colours and rules as editable assets ([manual](docs/games/types/shooter/first-person/ridgefall.md)).

  ![Ridgefall on MS-DOS VGA](docs/images/ridgefall-dos-vga.png)
- **SID tracker player**: a sound-project template for the C64, the C128 (40 or 80 columns) and the C64 Ultimate that plays your song and shows it as a tracker on the machine's own screen.
- **MOD tracker player**: the same for the Amiga 500 and 1200, a ProTracker player on a hires screen with a waveform per Paula channel; `.mod` files import with their patterns and effects.

- **DOS tracker player**: the same for MS-DOS PCs, on its own 720 x 348 graphics screen with a Hercules card, a 640 x 480 sixteen colour screen on VGA and an 80 x 25 text screen elsewhere, with drivers for the PC speaker, Tandy and PS/1 sound, Game Blaster, AdLib and OPL3, Covox and Disney Sound Source, Sound Blaster, Windows Sound System, ES1371, Gravis UltraSound, General MIDI and more; the card is chosen or detected. Which drivers have been run is listed in the [user manual](docs/userManual.md#dos-tracker-player-ms-dos-sound-project).

  ![DOS tracker on a Hercules card](docs/images/dos-tracker-hercules.png)

  ![DOS tracker on VGA](docs/images/dos-tracker-vga.png)

  ![MOD tracker on an Amiga 500](docs/images/mod-tracker-amiga.png)

  ![SID tracker on a Commodore 128 in 80 columns](docs/images/sid-tracker-c128-80.png)
- **Ask the assistant**: a chat pane with three connection kinds (Claude, OpenAI/Codex, any OpenAI-compatible service including local Ollama or LM Studio), six combinable personality levels, streamed Markdown answers, project tools that need your approval for every edit, system prompts written for the classic platforms and toolchains, and an optional animated pet, Codifractic. Keys stay in the Windows Credential Manager. See the [user manual](docs/userManual.md#the-assistant).
- **Code assistance in the C editor**: completion for project symbols (indexed in the background), the libraries of the platform (retro_gfx, gfxwin, petwin, cc65 conio, Toolbox, Amiga, DOS, CP/M), generated form names, struct members, `#include` paths and snippets; parameter tooltips and hover info; IntelliCode-style ranking from local usage statistics (never sent anywhere, resettable); and AI helpers on your assistant connection: Explain, Fix, Fix build error, Refactor, Generate from comment, Document, Review and Optimize for this platform, each shown as a diff you accept hunk by hunk, plus opt-in ghost-text suggestions. Secrets are removed before anything is sent and every part can be switched off in **Tools > Options > Code assistance**. See [Code assistance](docs/userManual.md#code-assistance).
- **Send feedback** from Help, and get a **crash dialog** with a scrubbed, editable report that you can copy, save or mail through your own mail program; nothing is sent automatically, and the feedback address (**Tools > Options**) is empty until you set it. See [Feedback and crash reports](docs/userManual.md#feedback-and-crash-reports).
- **Test** every ending of a game with generated control scripts, and **run** the result in an emulator for the machine.
- **Edit game maps and art visually** with the Level editor, tile matrix and seam test. Level imports C maps,
  edits tile, collision and object layers, and exports C headers. Tiles, Sprites and Palette share the game's artwork
  and save with the workspace. Cellar Chase ships with an editable maze. See [Editing a level](docs/userManual.md#editing-a-level).
- **Work your way**: a docking workspace with one big central editor area (all editors as tabs), Project and Components on the left, the Inspector on the right and Output along the bottom; side panes appear only for the editor in front (a form shows its toolbox and inspector, the Music designer its instruments, inspector and mixer) and every pane stays reachable from the Window drop-down; tabs and panes can be dragged, floated, auto-hidden, saved and reset as layouts, light and dark themes, built-in help (F1), an MCP server for AI
  assistants, and one directory setting per third-party tool under **Tools > Options**.

![An application project with the widget designer in the light theme](docs/images/ide-designer.png)

![The Macintosh Spreadsheet sample open in Code in the dark theme, with its editable sources in Project Explorer](docs/images/apps/spreadsheet-mac-ide.png)

![Mesh editor in the dark theme showing the Vector Arena ship](docs/images/editors/mesh.png)

![Music designer in the dark theme with an original song arranged over eight SIDs on a Commodore 64 Ultimate: 18 music voices, 6 effect voices, a SID number on every channel](docs/images/music-designer-8sid.png)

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
- [Commodore 64 Ultimate specification](docs/platform-specs/c64-ultimate.md) covers the planned advanced editions and implementation phases.
- [Game specifications](docs/game-specs/mars-conquest.md): build-ready specs for [Mars Conquest](docs/game-specs/mars-conquest.md) (real-time strategy) and [Ridgefall](docs/game-specs/bump-mapped-fps.md) (bump-mapped first-person shooter), written for an LLM or a developer. Editor specifications: [Level](docs/editor-specs/level-editor.md), [Tech](docs/editor-specs/tech-editor.md), [Terrain](docs/editor-specs/terrain-editor.md) and [Unit](docs/editor-specs/unit-editor.md) editors.
- [Game overview](docs/games-overview.md): captured example games across five emulator profiles.
- [Improvement manual](docs/improvement-manual.md): where assembler and platform tricks would speed up the games, in general and per platform.
- [ROMs, system disks and licensed media](docs/roms-and-media.md): how to obtain what the tool installer (`scripts/windows/install-tools.ps1`) never downloads.
- [WYSIWYG editing plan](docs/wysiwyg-editing.md): current level editing, remaining game conversions and the proposed live game view.
- [Installing tools](docs/installing-tools.md) for your target platform after setup.
- [Getting started](docs/getting-started.md): installation, target setup, building the IDE and first-run checks.
- [User manual](docs/userManual.md): step-by-step tasks for every editor, platform and example.
- **Orbit Pinball**: an original scrolling pinball table with integer physics, bumpers, lanes, drop targets, tilt and three balls, edited in the Data editor, with sound and ending tests (Macintosh, MS-DOS, Amiga); see its [manual](docs/games/types/action/pinball/scrolling-pinball.md).
- [Platforms, examples and tests](docs/platforms-and-examples.md): the example games and applications across the target platforms, with workspace and test workflows.
- [Developer manual](docs/developerManual.md): architecture, file formats and extension points.
- [Tutorials](tutorial/README.md) and the [documentation index](docs/README.md).
- [Serial and transfer components](docs/serial-and-transfer.md), the [serial agent](docs/serial-agent-deployment.md) and the
  [compatibility matrix](docs/compatibility-matrix.md).
- [Development and validation](docs/development.md).

## CICD Setup

I always prefer hardware-in-the-loop testing on projects next to simulator tests. For this project, which is all about fun, I am building this setup, see picture. The C128D's are equipped with Gideons Ultimate 64 cartdridges, and as much as possible equipment is connected over a serial cable. (Mac has RS422, Ultimate 64 (Cartridge) has Ethernet, PC has RS-232) Not on the picture yet are my Apple II/e machines, Compaq 386 Luggable and TRS-80 Model 4P. 

![Continuous integration and delivery for retro platforms](docs/images/CICDRetro.jpeg)


## License

This repository is licensed under GNU GPLv3; see [LICENSE](LICENSE). Projects, templates, examples and tutorial samples
created with the IDE carry a GPLv3 header comment in each source file and a `LICENSE-NOTICE.md` in the project root.

This project is released under GPLv3.

Commercial licensing options are available from the copyright holder.
The existence of the GPLv3 version does not limit the copyright holder's
right to grant separate commercial licenses under different terms.


