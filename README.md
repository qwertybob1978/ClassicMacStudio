
# ClassicStudio (formerly known as ClassicMacStudio)

ClassicStudio is a Windows WPF IDE for writing C programs and games for classic computers, and it is no longer
only for the Macintosh. I decided to merge x86Studio and ClassicMacStudio for a more modular architecture allowing for
even more platforms. **Recently I received my Thea1200, so I wanted to program for Amiga as well - this is the latest addition**

The IDE consists of many (and the list is growing) example mini-games. They are meant to be simple and understandable.
In my repo there is an analysis of all game types that have been made, summarized in a number of **archetypes**.
Each archetype should be represented by at least one sample game, it is used as **Proof of Concept** to demonstrate and teach.

**Why this project ?** Because I am a retro computer collector and having those machines makes me
wonder if I can actually do something useful with them, such as writing a game for them. 
Secondly, I share this to help my fellow collectors to enjoy their systems more too. 
That's also the reason this software is released under GPLv3. It prevents commercial use, as
it would defeat the purpose. 

RetroComputing is about sharing the fun, so feel free to fork and make your 
own version, but even better - create it within the scope of this project by joining.

If you like this project, and want to contribute other than programming:
[support by buying me a coffee ](https://www.paypal.com/donate/?hosted_button_id=JGSPTGV6QTP8W)

The code is C / C++ only (depending on compiler and platform support) - the reason is obvious: I find 
it has the greatest presence in all platforms I like, C is everywhere and it still a worthy platform to learn.
C is supported on every todays microcontroller, and it is an efficient language I think every serious programmer should know.
C++ builds on that foundation, and incorporates most of todays principles of code reuse, OOP, design patterns and more.

Do I use AI/LLMs? Yes, but the architecture is strictly under my supervision. AI is a force accellerator and without
it I could also build it but would take ages longer. The IDE is not the end, it is meant as a creative starting point.
You can use it to build your own games from scratch, or build upon an example. You can even connecting it to AI as
I have implemented a MCP server on every level. Whatever you want. 

Summary:
One workspace format, one set of editors (form/widget designer, sprites, tiles, data, sound
tracker, map and entity editors) and one Build & Run loop serve these platforms: the classic **Macintosh** (Retro68,
68k System 7), **Commodore 64 and 128** (cc65, VICE), **Apple II** (cc65, AppleWin), **Commodore Amiga**
(amiga-gcc, WinUAE), **MS-DOS PCs** from the 8088 to the 386 and later (Open Watcom, DOSBox-X, PCem) and **CP/M**
(Z88DK, Commodore 128 Z80 mode). The design goal is a Delphi/C++Builder-style loop: edit a form, bind events to C
handlers, build, and run in an emulator for the machine. The complete Build & Run path is verified on the monochrome
Mac SE and has generated color QuickDraw smoke apps running in Basilisk II with Color Classic and PowerBook ROMs; the
other platforms are shown further down.

Third-party tools, ROMs and disk images are never shipped: **Tools > Options** holds one directory per tool (Retro68
in WSL, Open Watcom, DOSBox-X, PCem and its ROMs, VICE, cc65, AppleWin/AppleCommander, Z88DK, WinUAE and the Amiga
files, Mini vMac, Basilisk II, Mac ROMs and disk images) with a green/red indicator for each.


The IDE includes:

- Target-aware form designers for the 512 × 342 monochrome Mac SE, 512 × 384
  Macintosh Color Classic, and 640 × 400 PowerBook 165c. Color QuickDraw
  graphics expose editable RGB properties on color targets.
- Adjustable grid and snap, alignment, resize/line-end grips, widget
  properties, and a separate QuickDraw graphics palette.
- Form-level properties for title-bar visibility, resizing, close/zoom boxes,
  launch visibility, centering, initial position, and client dimensions.
- Project persistence, project/file tree, C editor with syntax highlighting,
  component tray, event bindings, and generated C/Rez application sources.
- Classic controls, graphics, Standard File, menu, serial, XMODEM, and ZMODEM
  component definitions and generated runtime support.
- A separate System 7 Serial Agent prototype for remote Mac deployment and
  debug-record testing. See the [Agent build and deployment guide](docs/serial-agent-deployment.md);
  physical Mac operation remains unverified.
- Build & Run workflows using Retro68, WSL, Mini vMac or Basilisk II, and a
  disposable System 7 volume. Build & Test uses Mini vMac and its HFS mailbox.
- Offline in-IDE help with a searchable contents tree built from the manuals
  (user and developer manuals, language reference, every example game). Open
  **Help → IDE Help**, or press **F1** for the topic of the editor or pane you
  are in.
- Light, dark and custom themes (**Window → Theme**) that style the whole IDE,
  docking panes, editors and dialogs; the choice is remembered.

![Dark theme](docs/images/theme-dark.png)

Compatibility is deliberately conservative. The Mac SE / System 7.5.5 profile
has a visible application launch in Mini vMac. Generated color QuickDraw smoke
apps also rendered in Basilisk II with Color Classic and PowerBook 165c ROMs.
Those color profiles remain candidates for exact-hardware compatibility:
Basilisk II was configured with its generic Mac IIci model ID 5, not those
machines' hardware, and the smoke run does not establish general application
compatibility. **Run → Basilisk II** enables Build & Run for the two color
profiles; automated Build & Test remains limited to Mini vMac and Mac SE.
Standard Dialog Manager controls keep the guest system's appearance.
QuickDraw graphics accept `#RRGGBB` color values on color targets; monochrome
projects retain black and dithered rendering.

MAME 0.289 recognizes the exact Color Classic (`maccclas`) and PowerBook 165c
(`macpb165c`) models, and the local main ROM images match MAME's corresponding
ROM definitions. Guest boot is not yet possible with the local files: Color
Classic needs the separate CUDA firmware set, while PowerBook 165c also needs
the PowerBook video and PMU firmware. No ROMs or system disks are included or
distributed by this project. See the [compatibility matrix](docs/compatibility-matrix.md)
for the current verification state.
The installed Mini vMac variation is SE-only, and its official variation
service does not list either color model. Basilisk II provides the working
color-app path, but it does not verify exact Color Classic or PowerBook
hardware emulation.

## Desktop application example: Spreadsheet

New Project > Desktop application > **Spreadsheet** creates a working spreadsheet on every platform, built from one
portable formula engine (cell grid, numbers, text, formulas with `+ - * / ^`, parentheses, cell references and ranges,
`SUM AVERAGE MIN MAX COUNT IF ABS ROUND`, dependency-ordered recalculation, circular reference detection, `#DIV/0!`
style errors, a text save format). Each platform shows its own strengths: a System 7 window with menus, toolbar, scroll
bars and a QuickDraw chart on the Mac; a 640x480 VGA GUI on DOS; a 16-colour Intuition screen on the Amiga; an 80-column
Commodore 128, a 40-column Commodore 64, an 80-column Apple IIe and a CP/M terminal with VisiCalc-style commands.
See [the formula language and file format](docs/spreadsheet-formulas.md) and the screenshots in `docs/images/apps`.

![Spreadsheet on the Macintosh Plus](docs/images/apps/spreadsheet-mac-plus.png)
![Spreadsheet on MS-DOS VGA](docs/images/apps/spreadsheet-dos-vga.png)
![Spreadsheet on the Amiga 1200](docs/images/apps/spreadsheet-amiga-1200.png)
![Spreadsheet on the Commodore 64](docs/images/apps/spreadsheet-c64.png)

## Standalone Project

This directory contains only MacStudio IDE, its core library, tests, and
supporting tools. See the [documentation index](docs/README.md) and
[tutorial projects and guides](tutorial/README.md). RetroLink is maintained
separately and is not required to build or run the IDE.

## Screenshots

The IDE is a docking workspace (AvalonDock): the editors are documents grouped into panels, and Project, Components,
Inspector and Output are tool panes you can move, float, auto-hide and save as named layouts. The guest screenshot
shows a built application running in Mini vMac with the Mac SE / System 7.5.5 setup.

### Docking workspace: application project (form designer)

![An application project: Design panel with the widget designer, Project and Components on the left, Inspector on the right](docs/images/ide-designer.png)

### Docking workspace: game project (code and asset panels)

![A game project: Code, Art, World and Behaviour panels side by side with the Project pane](docs/images/ide-code-editor.png)

### Sound tracker: MIDI and MOD import

![The Sound tab with the built-in C64 test tune loaded](docs/images/sound-import.png)

The Sound tab imports `.mid` and ProTracker `.mod` files onto the voices of the chosen chip and ships an original
test tune for every platform (see the [user manual](docs/userManual.md)).

### Tool directories

![Tools > Options with one folder per third-party tool](docs/images/tool-options.png)

### Mini vMac guest application

![HelloMac application running in the Mac SE System 7.5.5 guest](feasibility/evidence/mac-se-hello-mac.png)

### Basilisk II Color QuickDraw

![Generated Color QuickDraw smoke app running in Basilisk II](feasibility/evidence/basilisk-color-classic-quickdraw.png)

The generated red, dithered blue/cyan, and green shapes were launched from
System 7 Startup Items in Basilisk II using a disposable boot volume. The
PowerBook 165c ROM run is also captured in the
[compatibility evidence](docs/compatibility-matrix.md).

## License

This repository is licensed under GNU GPLv3; see [LICENSE](LICENSE). Projects, templates, examples and tutorial samples
created with the IDE carry a GPLv3 header comment in each source file and a `LICENSE-NOTICE.md` in the project root.

## Requirements

- 64-bit Windows 10/11 with Visual Studio Code or Visual Studio (for editing
  and development).
- .NET 10 SDK (the IDE is a WPF `net10.0-windows` application).
- WSL 2 with an Ubuntu distribution, `git`, CMake, and the packages listed in
  [Retro68 setup](#1-install-wsl-ubuntu-and-build-retro68).
- Retro68's 68k GCC and Rez tools built under the WSL user's home directory.
- For Mac SE runs, a Mini vMac build configured for a Macintosh SE. For color
  profile runs, the Basilisk II Windows build and the corresponding Color
  Classic or PowerBook ROM. A legally usable ROM and System 7 disk image are
  required; none are distributed with the project.
- Deno is needed only for the repository's full `deno task test:all`
  validation; it is not needed to launch the IDE or build a form.

Install .NET 10 from the
[.NET downloads page](https://dotnet.microsoft.com/download/dotnet/10.0).
Install WSL 2 and Ubuntu using Microsoft's
[WSL installation guide](https://learn.microsoft.com/windows/wsl/install).
Install Deno from the [official Deno installation guide](https://docs.deno.com/runtime/getting_started/installation/)
only if you plan to run the full validation task.

## Get the workspace ready

Clone this repository and open its root directory in Windows. Do not copy
copyrighted Macintosh ROMs, operating-system disks, or emulator assets from
another party into Git. The repository ignores `*.ROM`, `*.rom`, `*.dsk`, and
`.local-tools/`; keep all local media and binaries there or in the ignored
`images/` folder.

### 1. Install WSL Ubuntu and build Retro68

If WSL 2 and Ubuntu are not already installed, install them using Microsoft's
Windows instructions. In an elevated PowerShell, install Retro68's Ubuntu build
prerequisites:

```powershell
wsl.exe -d Ubuntu -u root -- apt-get update
wsl.exe -d Ubuntu -u root -- apt-get install -y --no-install-recommends `
  cmake libgmp-dev libmpfr-dev libmpc-dev libboost-all-dev bison flex texinfo ruby git
```

From the repository root, build the toolchain:

```powershell
wsl.exe -d Ubuntu -- bash scripts/wsl/build-retro68.sh
```

The script clones Retro68 into `~/retro68-src` and builds the toolchain in
`~/retro68-build`. It checks for:

- `~/retro68-build/toolchain/bin/m68k-apple-macos-gcc`
- `~/retro68-build/toolchain/bin/powerpc-apple-macos-gcc`
- `~/retro68-build/toolchain/bin/Rez`

The current IDE build workflow uses the 68k GCC and Rez tools. The PowerPC
compiler is installed by the reproducible toolchain script but is not a
verified IDE target.

### 2. Install local emulator assets

Place the assets at these default paths relative to the repository root:

```text
images\
  OS_755_2GB.dsk
  256KB ROMs\
    1987-03 - B2E362A8 - Mac SE.ROM
.local-tools\
  emulators\
    MiniVmac-SE\
      Mini vMac.exe
    BasiliskII\
      BasiliskII.exe
```

For Basilisk II color runs, keep the corresponding 1 MB ROM under
`images\1MB ROMs\` (the default Color Classic and PowerBook ROM names are
listed in the compatibility matrix). The IDE passes the selected ROM
explicitly, uses a disposable copy of the System 7 HFS volume, and launches the
generated application from Startup Items. Basilisk II runs with generic model
ID 5; this is a color-rendering/app-launch test, not exact Color Classic or
PowerBook hardware emulation.

`OS_755_2GB.dsk` is the source System 7.5.5 disk image used by the current
scripts. The IDE picks a disk that is compatible with the selected Mac target
and stops with a message naming the missing file when there is none (the
minimal `System7_0_1.img` only starts on the Mac Plus; other models show a
"Minimal software" dialog). The folder can be set in Tools > Options > Mac ROMs
and disk images. The ROM must be the Mac SE ROM accepted by the boot helper; it checks
the expected ROM hash before launch. The emulator executable must be a Windows
Mini vMac variation configured for a Mac SE and compatible with the ROM. The
Windows variation can be generated with the
[Mini vMac variation service](https://www.gryphel.com/c/minivmac/var_serv.html);
select a Macintosh SE and Windows target when configuring it. The boot helper
copies it to a temporary directory, gives the temporary ROM the name
`MacSE.ROM`, extracts a disposable HFS boot volume, and adds a separate
application disk. It does not modify the source disk or ROM.

If your file names or locations differ, the PowerShell scripts accept explicit
`-DiskImagePath`, `-RomImagePath`, and `-EmulatorPath` arguments. The IDE's
current Build & Run workflow uses the defaults above.

> System software and ROM images are not included. Obtain and use them only if
> you have the right to do so. Never commit them to this repository.

### 3. Build and launch the IDE

```powershell
dotnet build src\ClassicMacIde.App\ClassicMacIde.App.csproj
dotnet run --project src\ClassicMacIde.App\ClassicMacIde.App.csproj
```

The IDE is a Windows desktop WPF application. Open an existing `.cmideproj`
project or use **File → New Project**. Add controls and components, edit
properties and event bindings, then use **Home → Build & Run** or **Build &
Test**.

Generated project sources are stored under the project's `src` directory;
build output is kept in the project `.build` directory. For an unsaved
temporary project, the IDE uses `.local-tools/designer-form/`. The build
workflow invokes PowerShell, copies the source into WSL, invokes Retro68, and
launches the resulting app in the selected emulator. Choose **Run → Mini vMac**
for the Mac SE or **Run → Basilisk II** for the Color Classic and PowerBook
165c profiles. Build & Test is available only for Mini vMac / Mac SE. Build
output appears in the IDE.

## First-run checks

Check the toolchain from PowerShell:

```powershell
.\scripts\windows\verify-toolchain.ps1
```

Build the sample application and start it in the guest:

```powershell
.\scripts\windows\build-and-run-mac-se.ps1
```

You can also boot the supplied System 7 disk without building an application:

```powershell
.\scripts\windows\boot-mac-se.ps1 `
  -DiskImagePath .\images\OS_755_2GB.dsk `
  -RomImagePath ".\images\256KB ROMs\1987-03 - B2E362A8 - Mac SE.ROM"
```

For a Basilisk II PowerBook 165c run, the default local ROM and display
settings can be selected with:

```powershell
.\scripts\windows\build-and-run-mac-se.ps1 `
  -Emulator BasiliskII `
  -TargetProfileId mac-powerbook-165c-68k `
  -GuestScreenWidth 640 `
  -GuestScreenHeight 400
```

The Color Classic profile uses `-TargetProfileId mac-color-classic-68k` and a
512 × 384 display. Both color runs use Basilisk II's generic model ID 5 and are
not exact-model compatibility claims.

For the complete feasibility setup, direct build/boot commands, and toolchain
details, see [feasibility/README.md](docs/toolchain-and-emulators.md).

## Serial and transfer components

The Serial Port component uses the Macintosh Modem or Printer serial driver.
Mini vMac does not provide serial-device passthrough; test transfers with
real serial hardware or an emulator backend that exposes a serial connection.
The IDE's **Window → Serial Terminal** opens a Windows COM port as an ASCII
8-N-1 terminal. It also configures Basilisk II's `--seriala` (Modem) or
`--serialb` (Printer) endpoint for the next run. A virtual null-modem pair is
required to connect the two endpoints; this IDE does not install or create a
virtual COM driver. On Windows, [com0com](https://com0com.sourceforge.net/)
can provide the paired virtual serial ports; configure one endpoint for the IDE
terminal and its partner for Basilisk II. If com0com is unsupported on your
Windows version, [Eterlogic Virtual Serial Ports Emulator
(VSPE)](https://eterlogic.com/Products.VSPE_Download.html) is another option;
check its current Windows support and licensing. The configured VSPE pair
COM30 (IDE) and COM31 (Basilisk II Serial A / Modem) has been verified at
9600 baud, 8-N-1, with successful traffic in both directions. This validates
the Basilisk II emulator path only, not a physical Macintosh connection.

Open [the Serial Terminal demo project](tutorial/samples/serial-terminal/SerialTerminal.cmideproj)
to inspect and build the Color Classic sample. Configure Basilisk's COM port
and its paired IDE COM port in the terminal window, apply the Basilisk
settings, connect the IDE endpoint, then choose **Run → Basilisk II** and
**Build & Run**. The guest application opens its Modem component at 9600 baud,
8-N-1, and sends/receives ASCII lines. The COM30/COM31 pair has been verified
with successful host-to-guest and guest-to-host exchanges.

The generated XMODEM implementation supports checksum, CRC, and 1K variants;
the ZMODEM implementation supports CRC-16/CRC-32 negotiated transfers and
bounded memory-buffer receive. See the in-IDE help and
[developer manual](docs/developerManual.md) for APIs, limits, and protocol notes.

## One IDE, many machines: the same game on every platform

**HCM · Where in the Museum is my Home Computer?** Search three eras for the clues that identify
Qwertybob's mystery media and the computer that can read it. Examining exhibits, interviewing visitors
and travelling between galleries all spend time before closing. HCM is a homage to the HomeComputerMuseum
in Helmond, the source of the exhibit facts and the inspiration for the pixel artwork.
[Play HCM](docs/games/types/adventure/investigation/hcm.md) · [HomeComputerMuseum](https://www.homecomputermuseum.nl/en/#intro)

![HCM's 1970s gallery running in VICE](docs/images/games/hcm-c64-gallery.png)

ClassicStudio started as a classic Macintosh IDE and now builds for several retro platforms from one workspace
format: Macintosh (Retro68), MS-DOS (Open Watcom, FreeRTOS + LVGL), Amiga (amiga-gcc), Commodore 64/128 and Apple II
(cc65) and CP/M (Z88DK). Each platform has its own editors, target profiles, emulator runner and widget set (LVGL on
DOS and Amiga, a PETSCII window toolkit on the C64/C128, System 7 controls on the Mac). The Mac also offers the LVGL
widget set as an extra desktop template, "LVGL form": the same designer, widget ribbon and generated code as DOS and
the Amiga, drawn through QuickDraw (1-bit on the Plus/SE, 256 colours on colour Macs).

![LVGL form on a Mac Plus (Mini vMac)](docs/images/mac-lvgl-form.png)

The Commodore 64 and 128 have two form designers. "Text-mode form (petwin)" builds PETSCII windows; **"Graphical form
(gfxwin)"** builds a GEOS-like pixel-graphics desktop (title-barred windows, buttons, check boxes, radio buttons, text
fields, list boxes, drop-downs, sliders, progress bars, a menu bar with drop-down menus, icons and a pointer driven by
joystick, 1351 mouse or keyboard) in the VIC-II hires bitmap, and on the C128 80-column display in the VDC 640 x 200
bitmap. Text is set in a proportional bitmap font, so every label fits its widget. The template is offered on every C64
and C128 hardware profile; see the [user manual](docs/userManual.md#graphical-form-gfxwin-on-the-c64-and-c128).

| C64 (VICE x64sc) | C128 VDC 80 columns (VICE x128) |
|---|---|
| ![gfxwin form on a C64](docs/images/gfxwin-c64-form.png) | ![gfxwin form on a C128 VDC](docs/images/gfxwin-c128-vdc.png) |

The pictures below are the same game, *Depot Shift* (a Sokoban-style puzzle), created from the same wizard template and
built and run through the IDE's own pipeline in an emulator for each machine. The game logic and the 8x8 art are shared;
only a small graphics backend per machine differs.

| | |
|---|---|
| ![Depot Shift on an Amiga 1200](docs/images/games/depot-amiga-1200.png)<br>Amiga 1200 (WinUAE) | ![Depot Shift on a Commodore 64](docs/images/games/depot-c64.png)<br>Commodore 64 (VICE) |
| ![Depot Shift on an Apple IIe](docs/images/games/depot-apple2.png)<br>Apple IIe (AppleWin) | ![Depot Shift on a Macintosh Plus](docs/images/games/depot-mac-plus.png)<br>Macintosh Plus, 1-bit (Mini vMac) |
| ![Depot Shift on DOS Hercules](docs/images/games/depot-dos-hercules.png)<br>MS-DOS, Hercules (DOSBox-X) |

Colours differ because each machine has its own palette and graphics hardware (the C64 uses multicolour bitmap mode,
the Apple II mixes two Hi-Res colours, the Mac and Hercules dither to black and white).

### Real-time game templates

Besides the puzzle, sports, management and strategy games, the wizard offers five real-time games (graphics only), each a
complete workspace with its own manual: Cellar Chase (maze chase), **Starfall Guard** (fixed-screen shooter), **Ember
Ledges** (single-screen platformer), **Canyon Strike** (horizontal scrolling shooter) and **Torchlight Crypt** (top-down
action adventure). The same four newest games on the Amiga 1200 (WinUAE) and the Commodore 64 (VICE), built through the
IDE pipeline:

| | Amiga 1200 (WinUAE) | Commodore 64 (VICE) |
|---|---|---|
| Starfall Guard | ![Starfall Guard on an Amiga](docs/images/games/starfall-guard-amiga-1200.png) | ![Starfall Guard on a C64](docs/images/games/starfall-guard-c64.png) |
| Ember Ledges | ![Ember Ledges on an Amiga](docs/images/games/ember-ledges-amiga-1200.png) | ![Ember Ledges on a C64](docs/images/games/ember-ledges-c64.png) |
| Canyon Strike | ![Canyon Strike on an Amiga](docs/images/games/canyon-strike-amiga-1200.png) | ![Canyon Strike on a C64](docs/images/games/canyon-strike-c64.png) |
| Torchlight Crypt | ![Torchlight Crypt on an Amiga](docs/images/games/torchlight-crypt-amiga-1200.png) | ![Torchlight Crypt on a C64](docs/images/games/torchlight-crypt-c64.png) |

On the Apple II Canyon Strike and Torchlight Crypt are not offered (they do not fit the memory next to the graphics
backend).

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

![Word processor on a Mac Plus](docs/images/apps/word-processor-mac-plus.png)
![Word processor on an Amiga 1200](docs/images/apps/word-processor-amiga-1200.png)
![Word processor on MS-DOS (Hercules)](docs/images/apps/word-processor-dos-hercules.png)
![Word processor on a Commodore 64](docs/images/apps/word-processor-c64.png)

The toolbar labels are sized from the platform font and checked by a test, so no label is clipped. See the
[user manual](docs/userManual.md#word-processor-examples) and the
[developer manual](docs/developerManual.md#word-processor-examples-portable-core-and-platform-interfaces).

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
[user manual](docs/userManual.md).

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

![The Tests pane after Run all on Cellar Chase](docs/images/game-tests-pane.png)

## Development and validation

```powershell
dotnet test tests\ClassicMacIde.Core.Tests\ClassicMacIde.Core.Tests.csproj
dotnet build src\ClassicMacIde.App\ClassicMacIde.App.csproj
```

To run the repository's broader validation suite, install Deno and run:

```powershell
deno task test:all
```

Unit tests and successful cross-compilation do not establish guest behavior.
Run the app in the configured emulator (or target hardware) to validate guest
rendering and hardware I/O. See the [compatibility matrix](docs/compatibility-matrix.md)
for verified and unverified target behavior.


This project is released under GPLv3.

Commercial licensing options are available from the copyright holder.
The existence of the GPLv3 version does not limit the copyright holder's
right to grant separate commercial licenses under different terms.
