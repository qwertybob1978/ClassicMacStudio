# Commodore 64, Commodore 128 and CP/M

Use this guide for C64 compatibility mode and native C128 projects. For the C128's Z80 mode, choose the
separate CP/M platform in the wizard. The [Commodore 64 Ultimate](#commodore-64-ultimate) is also a separate
wizard platform and shares the C64 templates and asset formats.

## Install the toolchain and emulator

Start with [Installing tools](../installing-tools.md) for the shared installer and tool-directory lookup.
See [ROMs, system disks and licensed media](../roms-and-media.md#commodore-64-and-128) for the media this target uses.

- Install [cc65](https://cc65.github.io/) and set `CC65_HOME` to the folder containing `bin\cl65.exe`, or use
  `.local-tools/cc65`.
- Install [VICE](https://vice-emu.sourceforge.io/) and set `VICE_HOME` to its install folder, or use
  `.local-tools/vice`. The IDE uses `x64sc.exe` for the C64 and `x128.exe` for the C128.

## Project kinds and templates

For a desktop project, start with a text program, **Text-mode form (petwin)** or **Graphical form (gfxwin)**.
The petwin text designer uses PETSCII and the native C128 VDC profile can show 80 columns. gfxwin provides
pixel graphics and draws in the VIC-II hi-res bitmap or the C128 VDC bitmap. See the walkthrough below.

**Word processor** uses the petwin toolbar and menus. F1 opens the menu bar, F3 enters the toolbar row,
F2 marks a block and Commodore+B/I/U apply styles. In 40 columns the Edit and Tools menus contain
Replace and Count. Documents use sequential files. The default capacity is 6,000 characters on the C64
and 2,600 on native C128 because the cc65 native program uses one roughly 35 KB bank. On the 80 column profile the
program switches to the VDC screen itself and runs the processor at 2 MHz (the 40 column screen is blank meanwhile).

**C128D and C128DCR dual screen** and **Split screen** projects are described in the
[user manual](../userManual.md#dual-screen-c128d-and-c128dcr) ([split screen](../userManual.md#split-screen-c64-and-c128)).

**Spreadsheet** uses cursor keys, `=` for formulas and `/` for the command menu. For example, `/S` saves,
`/L` loads, `/W` sets column width and `/V` opens the chart. The C64 shows 40 columns. Choose the
native VDC profile for 80 display columns: the program then switches to that screen itself, also when the C128
started in 40 columns, and runs at 2 MHz. The sheet has 10 × 30 cells on C64/Ultimate and
20 × 26 on native C128. These are grid sizes. The number of cells visible at once depends on column widths.

## Build and run

1. Choose the C64 or native C128 profile and confirm the cc65 and VICE paths in **Tools > Options**.
2. Use **Build & Run** to compile a PRG in the project's build directory and start VICE. The C64 profiles
   use x64sc. Native C128 uses x128 with the display settings for the selected profile.
3. Check the target display and input. For programs that save files, use persistent media for restart tests
   because the emulator's autostart disk is temporary.

The C64 word processor and spreadsheet passed the recorded live self-tests. The wizard offers the native VIC-IIe
edition of Mars Conquest on the C128 40-column profile. Select a C64 profile for the other VIC-II graphics games.
The native C128 self-test
builds exceeded the available bank in the recorded checks. See the
[shared save and open procedure](../platforms-and-examples.md#save-and-open-are-tested).

## Graphics, sound, input and game limits

VIC-II hi-res uses 320 × 200 with a colour pair per 8 × 8 cell. Multicolour uses wider pixels and
additional colours per cell. The C128's VDC form is a 640 × 200 monochrome bitmap. SID provides game
music and effects. Forms support keyboard input, and gfxwin supports joystick and 1351 mouse input.
For game controls and device bindings, see the game's manual.

Depot Shift, HCM, Starfall Guard, Comet Courier, Sunset Circuit, Vector Arena and table games are examples
in the C64 wizard. Sunset Circuit uses the tile-based renderer and runs at a few frames per second in the
recorded C64 run. Native C128 HCM is text-only. Orbit Pinball and Metro Planner exceed the C64 game layout's
`$8800` program limit, including on the Ultimate's shared C64 templates.

See the [captured game runs](../overview-parts/c64.md) and the [game manuals and screenshots](../games-overview.md).

![Spreadsheet on the Commodore 64](../images/apps/spreadsheet-c64.png)
![Word processor on a Commodore 64](../images/apps/word-processor-c64.png)

## Graphical form (gfxwin) on the C64 and C128

The **Graphical form (gfxwin)** template (New project > Commodore 64 > any hardware profile > Desktop application) creates a
GEOS-like pixel-graphics form. It is available on every C64 and C128 profile; the generated programme always uses the
VIC-II hires bitmap (320 x 200, one colour pair per 8 x 8 cell) except on **Commodore 128 (native) VDC 80 columns**, where
it draws into the VDC 640 x 200 monochrome bitmap. The text-mode template (petwin) stays available on the text profiles.

1. Create the project. It contains a working sample: menu bar, status line, two desktop icons and a *Settings* window with
   a text field, panel, check box, radio buttons, drop-down, list box, slider, progress bar and two buttons.
2. Open the **Designer**. The *Widgets* ribbon shows the graphical widgets; positions snap to the 8-pixel cell grid.
   Widgets inside a window belong to that window. The Inspector edits text, items and values; the Events tab binds
   handlers such as `OnClick`, `OnChange`, `OnSelect`.
3. **Text always fits.** Labels are measured with the real bitmap font. A widget that is narrower than its text is widened
   to fit when the sources are generated (a button needs the text width plus 12 pixels, a check box 14 pixels, and so on).
4. **Build and run** compiles with cc65 and starts VICE (x64sc for the C64 profiles, x128 for the C128 profiles). The
   handlers live in `src/user_events.c`; the generated `src/gfxwin_form.c` is rewritten on every build.

Using the form: cursor keys move the focus, RETURN or SPACE operates a widget, **F1** opens the menu bar (cursor keys and
RETURN choose, STOP closes). A joystick in port 2 or a 1351 mouse in port 1 moves the pointer; the fire or left button
clicks. In a text field type to append, DEL deletes. On the C128 VDC profile *Quit* returns to the start-up screen
(the bitmap replaces the VDC character set, so the machine re-initialises its screens).

| Menu bar | Dialog | C128 VIC-II 40 columns |
|---|---|---|
| ![Menu](../images/gfxwin-c64-menu.png) | ![Dialog](../images/gfxwin-c64-dialog.png) | ![C128 VIC](../images/gfxwin-c128-vic.png) |

Limits: the C64 colour attributes are per 8 x 8 cell, so widgets are cell aligned; the VDC bitmap has one ink and one paper
colour. Multicolour and text *profiles* still run the form in hires mode. For the Z80 console workflow, see [CP/M](#commodore-128-z80-console).

![gfxwin form on a C64](../images/gfxwin-c64-form.png)
![gfxwin form on a C128 VDC](../images/gfxwin-c128-vdc.png)

## gfxwin: graphical forms on the C64 and C128

`platforms/c64/gfxwin` is the C runtime (embedded in `ClassicMacIde.Core` as `gfxwin/*`; one source). The Core side is in
`Platforms/Source/Gfxwin`:

| File | Role |
|---|---|
| `GfxWinWidgetCatalog.cs` | the `gw-*` widgets as a `DesignerWidgetRegistry` (ribbon kinds set explicitly, events `OnClick/OnChange/OnSelect`) |
| `GfxWinAssets.cs` | parses `gfxwin_font.h` and `gfxwin_icons.h` (the same files cc65 compiles), `TextWidth`, runtime file reader |
| `GfxWinLayout.cs` | `RequiredWidth` / `Fits` / `FittedWidth`: text-fits-widget rules used by the generator and the tests |
| `GfxWinCodeGenerator.cs` | `gfxwin_cfg.h`, `gfxwin_form.c/.h`, `user_events.h`, handler stubs; widens narrow widgets |
| `GfxWinRenderer.cs` | one-bit pictures of widgets for the WPF preview (`MainWindow.GfxWinPreview.cs`) and the tests |
| `GfxWinFormSupport.cs` | `GfxWinForm` (template id `gfxwin-form`, form type name `GfxWinForm`), `GfxWinFormSupport`, `C64FormSupport` |

The C64 platform registers `C64FormSupport`, which routes petwin and gfxwin by template id and by the project's form type
name; `ISourceFormSupport.OffersTemplate` hides the petwin template on bitmap profiles. As on the Mac LVGL form, the
form type name decides the widget registry when a project is opened (`GfxWinForm.IsGfxWinProjectJson`,
`MacLvglForm.RegistryForProjectJson` for the CLI and MCP server). The Designer and Flow editors appear through the usual
`EditorLayouts` rule (the C64 platform has a widget registry).

Runtime layering: `gfxwin.c` (clipped primitives, text, widgets, window stack, event loop) calls the hardware layer
`gfxwin_hw.c`, which implements `gwb_span`, `gwb_bits`, `gwb_attr`, `gwb_pointer` for the VIC-II (bitmap `$A000`, colour
RAM `$8C00`, sprite pointer data `$8800`) or the VDC (`GW_VDC 1`, 80 bytes per scan line, R25 bitmap bit). `gfxwin_cfg.h`
is generated per profile and selects the backend. Damage repair is a repaint of a clip rectangle from the window stack.
Strings are PETSCII as cc65 compiles them; `glyph_of` maps them to the ASCII font. On the C128 the KERNAL interrupt
rewrites the VIC-II registers unless `GRAPHM ($D8)` is `$20` and `VM2 ($0A2D)` holds the screen/bitmap base; the backend
sets both. VICE x128 runs: `-80col` for the VDC profile, `-40col` for the VIC-II profile; screenshots of the VIC-II
screen use `-exitscreenshotvicii`.

Tests: `tests/ClassicMacIde.Core.Tests/Gfxwin/GfxWinTests.cs` (registry, generator, template on every profile, fit rules,
cc65 builds for C64/C128 VIC/C128 VDC, and `LiveBuildThroughTheIdePipeline`, which builds a sample into
`GFXWIN_LIVE_DIR` for a VICE run). Not done: a form designer for the `cpm-z80` platform (C128 Z80 mode) and Apple II.

## Commodore 128 Z80 console

Start with [Installing tools](../installing-tools.md) for the shared installer and tool-directory lookup.
See [ROMs, system disks and licensed media](../roms-and-media.md#cpm-3-on-the-commodore-128) for the media this target uses.

- Install [Z88DK](https://github.com/z88dk/z88dk/releases) and set `Z88DK_HOME` to the folder containing `bin` and
  `lib\config`, or use `.local-tools/z88dk/z88dk`.
- Use [VICE](https://vice-emu.sourceforge.io/) with `x128.exe`. Select the folder containing your CP/M 3 `.d71`
  system disk in Options, set `CPM128_SYSTEM_DISK` to the image itself, or keep it in `.local-tools/cpm128`.

Pick **CP/M** in the wizard and a C128 Z80 console profile. Available desktop templates include
**Hello, CP/M**, **Word processor** and **Spreadsheet**. These applications use the terminal.
The CP/M target has no form designer or game graphics backend.

1. Choose **Build & Run** to compile a `.com` with Z88DK. With system media configured, VICE starts
   CP/M 3 in x128 with the IDE-generated 1581 data disk in drive B:.
2. At the CP/M prompt, switch to `B:` and type the program name. At the spreadsheet's terminal prompt, select ADM-31 on the C128
   console, or ANSI/VT100 for a compatible terminal. The word processor template defaults to ADM-31.
   To build it for ANSI/VT100, remove `WP_TERM_ADM31` from `src/wp_config.h`.
3. Try a short input and file round trip before working on a larger project. The integrated path boots
   the guest, and the program launch at the prompt is manual.

The word processor has WordStar-style keyboard commands and a default capacity of 10,000 characters.
Use Ctrl+J for help and Ctrl+K S to save. The spreadsheet uses the terminal's cursor controls and
the `/` menu and holds 16 × 50 cells. The main examples are text editions such as Switchboard, Depot Shift, Breakwater Ledger,
Watershed Councils, Bellroot Caravan, Floodplain Signals, HCM and the table games.
The CP/M app self-tests have host coverage. Recorded guest save and restart results are still open.

## Debugging

Use the build log to check code size and compiler errors. VICE's monitor can inspect guest state
for C64 and C128 runs. For CP/M, confirm the console mode, drive and executable name before tracing a
program. For shared game logic, the host Tests pane can replay endings independently of the emulator.

## Commodore 64 Ultimate

The Commodore 64 Ultimate (the Ultimate 64 family) is a C64 in an FPGA with a CPU clock of up to 48 MHz (64 MHz on the Elite-II), a RAM expansion of up to 16 MB and cartridge images that run from the device. In ClassicStudio it is its own platform, **Commodore 64 Ultimate**, because programs that use these features are not original C64 programs. Its graphics are the VIC-II graphics and its sound is the SID, so the editors, the fixed 16-colour palette, the sprite and tile formats and the sound chips are exactly those of the C64. Nothing is bundled: install cc65 and VICE as for the C64 (see [the cc65 and VICE setup](#install-the-toolchain-and-emulator)).

**Create a project.** File > New > Platform **Commodore 64 Ultimate**, then one of the three hardware profiles:

| Profile | Meaning |
|---|---|
| Commodore 64 Ultimate / Ultimate 64 (`c64u-u64`) | speed table of the U64 (1 to 48 MHz), REU up to 16 MB |
| Ultimate 64 Elite-II (`c64u-elite2`) | speed table of the Elite-II (1 to 64 MHz); the build adds `-DU64_BOARD_ELITE2=1` |
| Commodore 64 Ultimate at 1 MHz, no REU (`c64u-stock`) | behaves as a PAL C64 with the Ultimate's deployment: the compatible build of a game |

The wizard offers everything it offers for the C64: the same desktop applications (text screen, petwin and gfxwin forms, word processor, spreadsheet) and the same games, graphical or text. They build for the Ultimate exactly as for the C64 (the build adds `-DC64U=1` and defines the Elite-II board when selected); the advanced editions that use the extra clock and memory come later ([platform specification](../platform-specs/c64-ultimate.md)).

**Runtime modules.** Every Commodore 64 Ultimate project gets the headers and sources `u64_detect`, `u64_turbo`, `u64_reu`, `u64_bank`, `u64_overlay` and `u64_frame` in its `src` folder. Only the modules your sources include (`#include "u64_turbo.h"`) are compiled and linked, so a program that does not use them does not grow.

* `u64_present()` finds out whether the turbo registers are writable (the firmware's turbo mode must be "U64 Turbo Registers" or "TurboEnable Bit" in the Ultimate menu).
* `u64_turbo_set(index)`, `u64_turbo_for_mhz(board, mhz)`, `u64_turbo_restore()`: set the CPU speed; the same index means a different clock on the two boards, so use `U64_DEFAULT_BOARD` (set by the profile) and call restore before leaving the program. `u64_measure_mhz()` measures the real clock over one video frame.
* `reu_present()`, `reu_banks()`, `reu_stash()`, `reu_fetch()`, `reu_swap()`, `reu_verify()`: the REU by DMA.
* `bank_select(n)` (EasyFlash) and `bank_select_md(n)` (Magic Desk), `overlay_load(id)` and the `U64_OVERLAY_CALL` macros: the interface of the large-program models; the tooling that builds overlays and asset directories follows in phase 2.
* `wait_frame()`, `work_budget(mhz)`, `work_units(...)`: pace the game from the VIC raster, never from counted CPU cycles, and scale the work per frame to the measured clock.

**Emulator.** Build & Run starts VICE (x64sc) with a 16 MB REU (`-reu -reusize 16384`; the 1 MHz profile has none) so logic, memory use and the REU can be tested on the PC. When the project has a cartridge, VICE starts it with `-cartcrt` (put a prebuilt `cartridge.bin` in `src` and the build writes an EasyFlash image `build/<name>.crt` with sub type 1). **VICE does not emulate the Ultimate's turbo registers**: the turbo calls are accepted and ignored and the program runs at 1 MHz. Test speed on the device (or in VICE warp mode).

**Run on hardware.** *Run > Commodore 64 Ultimate Settings...* asks for the device address (name or IP), the board model (`u64` or `elite2`), the requested speed index (shown in MHz for the chosen board; it is only sent to the device when you tick "Send the speed to the device before running") and the network password. The password is stored in the Windows Credential Manager, never in the project, the settings file or the Output pane. **Test connection** calls `GET /v1/info` and shows the product and firmware version (firmware older than 3.12 cannot use a network password). Then:

* **Run on Hardware** builds, then sends the program (`POST /v1/runners:run_prg`) and starts it. If the device does not accept an upload, the IDE uses the file route (`PUT /v1/runners:run_prg?file=...`) with the optional "file on the device" path from the settings (a copy on the device's USB stick or in `/flash`).
* **Run Cartridge on Hardware** sends the project's `.crt` (`POST /v1/runners:run_crt`).
* **Reset Hardware** calls `PUT /v1/machine:reset`.

Messages are explicit: a 403 means the password is missing or wrong, a timeout or refused connection names the address, and an error reported by the device is shown as it comes. These commands are only shown for Commodore 64 Ultimate projects. **The deployment was written from the vendor documentation and tested against a fake server; no real device was available.** The first run on a device should follow the [hardware checklist](../hardware-checklist-c64u.md), which also lists what could not be verified (the upload form of the POST body, the cartridge size limit, the behaviour of the raster under turbo).

**Cartridges.** The IDE contains a cartridge writer for the VICE `.crt` format (EasyFlash, Magic Desk, normal 8 KB) used by the build above; large programs that run from a cartridge are part of phase 2.

**Worked example: 8 SIDs.** The Music designer can arrange a song over 8 SIDs (18 music voices plus 6 effect voices). Create a
Commodore 64 Ultimate game from the Depot Shift template, open `assets/sound/depot.cmsound`, set **SIDs** to 8, tick **Reserve
effect voices** and import the bundled *Prelude No. 1 in C (BWV 846) by J. S. Bach* from *Example*. The step-by-step description is in the
[user manual](../userManual.md); the SID addresses and the device and VICE setup are in the
[platform specification](../platform-specs/c64-ultimate.md).

## Ultimate build and runtime internals

The specification is [platform-specs/c64-ultimate.md](../platform-specs/c64-ultimate.md); this section is how phase 1 is built. Items about memory models are marked **planned** (phase 2).

**Platform definition.** `c64u` is a normal platform in `RetroPlatformCatalog` (a `SourceRetroPlatform` over `DescribedRetroPlatform.CreateCommodore64Ultimate()`), with the hardware profiles `c64u-u64`, `c64u-elite2` and `c64u-stock` (ids in `PlatformFamily`). `PlatformFamily.Base(id)` maps `c64u` to `c64`: every code path that is decided by the VIC-II, the SID or the asset formats asks for the base platform (`PlatformEditors`, `PaletteCapabilities`, `EditorAssetExport`, the Charset, Mesh, Hex, Animation, Entity, Config and Sound availability tables, `PortableGameTemplate.GraphicsBackend` and `Fits`, the petwin and gfxwin support, the word processor and spreadsheet sources). The main window reads the same through `AssetPlatformId`. New C64-keyed code must use `PlatformFamily.Base`; the c64u hardware ids are listed in `EditorLayoutTests` (`Platforms`) so the layouts are compared with the C64. The wizard templates are shared with the C64 (`CommodoreTemplates()`), so everything offered on the C64 is offered on `c64u` and builds to the same bytes (a test compares the PRGs).

**Build.** `SourceBuildPlan` reuses the C64 cc65 path for `c64u` and adds `-DC64U=1` (`-DU64_BOARD_ELITE2=1` for the Elite-II profile) through `Cc65Toolchain.CreateBuild(..., defines)`. A project's `src/cartridge.bin`, when present, gets an EasyFlash image (`CrtWriter.EasyFlash`, sub type 1) as a post step and `SourceBuildPlan.CartridgePath`; the runner passes it to VICE. `UltimateRuntime.SelectSources` compiles the `u64_*.c` modules only when a compiled source includes their header (a module's dependencies are followed).

**Runtime modules** (`Platforms/Source/Ultimate/*.c|h`, embedded as `ClassicMacIde.Ultimate.*`, copied into every c64u project by `SourceRetroPlatform.CreateProject`). cc65 C89 with a little inline assembler only in `u64_measure_mhz`. `u64_detect`: writability test of `$D031`. `u64_turbo`: the two speed tables, `u64_turbo_for_mhz` (next lower speed), set/get/restore (the first set remembers the old register value), and the measuring loop (a fixed-cycle block counted until the raster crosses line 248 again: one PAL frame). `u64_reu`: `$DF00` registers, commands `$90` stash, `$91` fetch, `$92` swap, `$93` verify, 64 KB chunking, a wrap-around capacity probe that restores what it touches. `u64_bank`: `$DE00` for EasyFlash and Magic Desk (the EasyFlash mode register `$DE02` is only named: the values are **verify on hardware**). `u64_overlay`: an overlay table registered at run time, `overlay_load`, the trampoline macros (**planned**: the generated table and the linker configurations). `u64_frame`: `wait_frame()` on raster line `$F8`, `work_budget`, `work_units`. The pure logic (speed tables, index mapping, the 24-bit address helper, the frame budget, the bank register value) is tested in the sim65 simulator that ships with cc65 (`UltimateRuntimeTests`), and the tables are compared with `UltimateBoards` in C#. Every module is also compiled and all modules are linked for the c64 target. The measuring loop was checked in VICE (1 MHz reads 1; VICE steals badline cycles, so it reads a few percent low); turbo speeds are on the hardware checklist.

**CRT format** (`CrtWriter`). VICE `.crt`: 64-byte header (`C64 CARTRIDGE   `, header length `0x40`, version `0x0100`, hardware type, EXROM, GAME, sub type, 32-byte name; all big endian), then CHIP packets (`CHIP`, packet length, chip type, bank, load address, size, data). EasyFlash (type 32) is written as one ROML (`$8000`) and one ROMH (`$A000`) 8 KB packet per bank (chip type 2, flash), up to 64 banks, EXROM 1 and GAME 0 (Ultimax start), sub type 0 or 1 (sub type 1 keeps `$DF00-$DF1F` free for the REU). Magic Desk (type 19) is one 8 KB packet per bank at `$8000`, EXROM 0 and GAME 1. `CrtWriter.Read` decodes an image; `SampleEasyFlash` is a tiny Ultimax cartridge that cycles the border (used by the tests, also in VICE).

**Runners.** `ViceRunner("c64u")` starts x64sc with `-reu -reusize 16384` (not for `c64u-stock`) and `-cartcrt` when `EmulatorRunRequest.CartridgePath` exists, else `-autostart`; VICE has no turbo emulation. `UltimateRunner` (Core, `Platforms/Ultimate`) is the REST client (HTTP, `X-Password`, timeouts 15 s): `GetInfoAsync`, `RunPrgAsync` (POST body, fallback to `PUT ...?file=`), `RunCrtAsync`, `RunPrgFileAsync`, `ResetAsync`, `SetConfigAsync`; failures are `UltimateDeviceException` with a kind (403 is `Unauthorized`, timeouts `Timeout`). The password is passed in by the caller, put only in the request header, and never appears in the log callback or in a message. The App keeps it in `CredentialStore` (`ClassicStudio/ultimate-password`); the other values are `ClassicMacIdeSettings.Ultimate*`. `PlatformCommand.RunOnHardware` is shown only for `c64u`. `FakeUltimate` in `UltimateRunnerTests` is a local HTTP listener that records method, path, query, header and body.

**Memory models (planned, phase 2).** `flat` (the existing PRG), `reu` (resident core plus overlays and assets in the REU), `crt` and `crt+reu` (EasyFlash, assets streamed to the REU) as in the specification. Phase 1 ships only the module interfaces and the CRT writer; the asset directory exporter, the overlay table generator, the linker configurations, the decompressor and the `c64u` output formats of the exporters are not built yet.
