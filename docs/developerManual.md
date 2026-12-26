# ClassicStudio Developer Manual

## Build the Windows installer

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and
[Inno Setup 6](https://jrsoftware.org/inno-setup/downloads#innosetup6) (6.3 or later in the 6.x series).
The script finds `ISCC.exe` in `INNOSETUP_HOME`, on `PATH`, and, when no path is set, in `C:\Program Files (x86)\Inno Setup 6` (then the other standard installation folders).
Run these commands from the repository root in PowerShell.

```powershell
.\build-installer.ps1
.\build-installer.ps1 -Configuration Release -Version 0.3.0 -OutputDir .\dist -SelfContained
.\installer\Test-InstallerPayload.ps1
```

The default is a Release, framework-dependent `win-x64` build using the version in the app project. Setup and the
app use the same version. The self-contained variant includes the x64 .NET runtime and adds `-self-contained` to
the output name. The setup executable and its `.exe.sha256` file are written to `dist/` by default. To verify the
download, compare the digest in that file to `Get-FileHash -Algorithm SHA256` on the executable.

The script publishes into a fresh `build/installer/stage/` directory and adds the license, notices and first-run
guide. The allow-list admits the known application files and NuGet dependencies, approved documentation, and the
Microsoft runtime pack files and their satellites for self-contained builds. The deny-list takes precedence and
checks names throughout the stage, including hidden and empty directories. ROMs, disk images, vendor folders,
`images/`, `.local-tools/`, scraped museum data, debug symbols and other unapproved files fail the build.

`installer/ClassicStudio.iss` compiles explicit, ordinally sorted file entries generated from the validated stage.
Deterministic .NET compilation, CI build mode, disabled debug symbols and fixed UTC Inno payload timestamps keep
builds repeatable. For a byte-for-byte comparison, use the same checkout contents, .NET SDK, runtime and NuGet
package versions, Inno Setup version and script parameters. The checksum describes the unsigned output of that build.

## Scope and compatibility

ClassicStudio is a Windows WPF IDE with shared project and asset formats and target-specific C
backends. A platform supplies wizard profiles, templates, editors, a toolchain and a run workflow.
See the [compatibility matrix](compatibility-matrix.md) for the scope of the recorded evidence.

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

## Architecture

`RetroPlatformCatalog` registers the platform modules. `IRetroPlatform` supplies hardware profiles,
software types and templates, and `IDesignerPlatform` supplies form capabilities. The WPF shell applies the
selected platform and profile to the workspace. `PlatformRelevance` controls command visibility,
`PlatformEditors` supplies editor capabilities and `EditorLayout` chooses the defaults for a project.

`ClassicMacProject` stores the shared project model. The selected backend writes a workspace and produces
the inputs for its compiler. `SourceBuildPlan` serves the cc65, Z88DK and Amiga targets, while Macintosh and
DOS have their own integration paths. Platform guides document the generator and runtime details. The
[portable LVGL and FreeRTOS workflow](platforms/dos-pc.md#portable-lvgl-and-freertos-workflow) describes
the shared widget generator and links to the Macintosh and Amiga drivers.

## Projects, files, and code

The top ribbon groups frequent actions into **Home**, **Components**, and
**Design** tabs: target/designer selection and Build & Run/Test/Stop; component
type selection and tray actions; then grid snapping and alignment. The sidebar
continues to expose the full visual and nonvisual palettes. Ribbon commands
reuse the same handlers as the existing workflows, and the ribbon/sidebar
component selectors stay synchronized. Its small vector icons are embedded as
WPF path geometry from [Pictogrammers Material Design Icons](https://github.com/Templarian/MaterialDesign);
see [third-party notices](../THIRD-PARTY-NOTICES.md) and the included
[Apache 2.0 license](../LICENSES/Apache-2.0.txt). No icon-font or UI-theme
package is required.

A project is stored as a versioned `.cmideproj` JSON file. Schema version 1
stores its name, target profile ID, visible form title, C form type name, stable
control IDs, widget types, target-pixel bounds, widget properties, and optional
event bindings. Its optional `components` collection stores nonvisual component
instances; older version-1 projects without it load with an empty collection.
Event mappings absent from older version-1 controls default to empty. The
optional form type field defaults to `MainForm` when loading older version-1
files. The optional `formProperties` object stores classic window behavior;
older version-1 files use the default centered, visible, titled, fixed-size
dialog. New names must be non-keyword C identifiers of at most 31 characters.
Loading validates the target, widget schema, unique IDs, event bindings,
component properties and references, and form bounds before changing the
designer.

The Project Explorer shows the project folder and expands directories on
demand. It omits build output and VCS internals. Double-click a text file to
open it in the AvalonEdit editor; C and Rez files use C++ syntax highlighting,
and common JSON, XML, C#, Markdown, PowerShell, and shell extensions have
matching definitions when available. Generated `designer_form.c`,
`designer_form.h`, `designer_form.r`, and `CMakeLists.txt` are read-only in the
editor.

### Nonvisual components

Components and event bindings are part of the shared project model. The
[Macintosh runtime guide](platforms/macintosh.md#native-form-components) documents the implementation
and the native component catalog.

## Editing, settings, and startup

**Start wizard and recent projects.** `StartWindow` (App) is shown by `MainWindow.ShowStartWizard` from
`App.OnStartup` (at application-idle priority) when there is no project argument, `ShowStartWizard` is true in
settings and `CLASSICSTUDIO_NO_START_WIZARD` is unset; `--smoke-test` returns before it. The most recently used
list lives in `settings.json`: `RecentProjects` (full paths, newest first, case-insensitively de-duplicated, capped at
`ClassicMacIdeSettings.MaxRecentProjects` = 20), `RecentProjectOpened` (path to UTC time), `ShowStartWizard` and
`LastProjectLocation`. `RecentProjectCatalog.Entries` (Core) turns them into rows (name, platform read with
`ClassicMacProjectSerializer.PeekPlatformId`, last opened, `Exists`); missing files stay visible as *(missing)* until
removed. *Create* reuses `NewProjectWindow`, whose last page collects name and location
(`location\name\name.cmideproj`) and then `MainWindow.RunNewProjectWizard` writes the project and scaffolds
the `GameWorkspace`. Tests: `StartWizardTests`.

**Platform relevance.** `PlatformRelevance` (Core, `Platforms/PlatformRelevance.cs`) is the capability table: for a
platform id (or null when no project is open) and a `PlatformCommand` it says whether the shell shows, disables or
hides it. The platform guides list the commands specific to each target. `MainWindow.ApplyPlatformRelevance` applies it (called from `UpdateBuildRunAvailability` and
`UpdateWindowTitle`). A new platform-specific command adds an enum value and a row in the table, plus a case in
`PlatformMenuTests`.

**Application icon.** The master art is `src/ClassicMacIde.App/Assets/ClassicStudio.ico` (16, 24, 32, 48, 64, 128 and
256 px, transparent background) with `ClassicStudio.png` (256 px). The csproj uses it as `ApplicationIcon` (exe and
taskbar) and embeds both as WPF resources. `AppIcon.Install` (called first in `App.OnStartup`) gives every `Window`
the icon on load, so windows created later need no code; `AboutWindow` and `StartWindow` show the picture.

**Edit menu.** Undo and Redo (`Ctrl+Z`, `Ctrl+Y`) cover designer edits: adding,
deleting, moving, resizing, property changes, event bindings, nonvisual
components, and form properties. Drags and typing in one field merge into a
single step. The history keeps 200 steps and starts fresh when a project is
opened. It does not undo target-profile changes or edits in the code editor
(which has its own undo), and renaming the form type clears it because that
rewrites `user_events.c`.

Cut, Copy, Paste, Duplicate, Delete, and Select All work on visual components
(`Ctrl+X`, `Ctrl+C`, `Ctrl+V`, `Ctrl+D`, `Del`, `Ctrl+A`). Pasted components get
new unique IDs (`button-1` becomes `button-2`), are offset by 8 pixels and kept
inside the form, and keep their event handler names, so they share the original
handlers. **Edit → Order** changes stacking order; the order is also the item
order in the generated resources. The **Tree** tab in the toolbox lists the
components topmost first and stays in sync with the selection.

**Designer view.** Choose **Fit** or 100–300% zoom above the designer. Rulers
show form-content pixels (zero at the form's top-left, matching control
coordinates), with a marker that follows the mouse.

**Settings.** Per-user settings are stored in
`%LOCALAPPDATA%\ClassicStudio\settings.json` (override the directory with the
`CLASSICSTUDIO_DATA_DIR` environment variable). They hold recent projects
(**File → Recent Projects**), the selected emulator, the Basilisk II COM
endpoints, pane visibility, grid, zoom, rulers, and window placement. A corrupt
file is kept as `settings.json.bad` and defaults are used. The `toolPaths`
entry holds the tool directories (see below).

**Tool directories.** `ToolDirectories.cs` in Core defines `ToolDirectoryCatalog` (one `ToolDirectoryDefinition` per
tool: id, label, group, environment variable, validation, default candidates), `ToolDirectoryResolver` (setting, then
environment variable, then auto-detected default; `ToolDirectoryResolution.Source` says which) and the static
`ToolDirectories` (the settings, loaded lazily from `settings.json` `toolPaths` or pushed with `Configure`). The
toolchain and emulator locators (`Cc65Toolchain`, `Z88dkToolchain`, `AppleCommanderTool`, `AmigaGccToolchain`,
`DosToolchain`, the `IEmulatorRunner.Locate` implementations, `SourceBuildPlan.LocateCpmSystemDisk`, `LocateCc65`,
`HfsImageDeployer`, `Retro68Tools`) take an optional `Func<string,string?> environment`; the default is
`ToolDirectories.Environment`, which answers a tool's variable from its configured folder first (shaped as the locator
expects: a folder for `CC65_HOME`, an executable for `DOSBOX_X`) and from the real environment otherwise. An invalid
setting is skipped, so it never hides a working variable. New tools add a catalogue entry and use the variable name in
their locator; tests pass `resolver.Environment` explicitly (`ToolDirectoryTests`). The Macintosh PowerShell scripts get
`MINIVMAC_DIR`, `BASILISK_DIR` and `MAC_IMAGES_DIR` from `ToolDirectories.MacScriptEnvironment()`. The IDE passes
`-WslDistribution` and `-Retro68Toolchain` from the tool-directory entries. The UI is `ToolOptionsWindow`
(Tools > Options). For PCem see below.

**Running in PCem.** `PcemRunner` (in `EmulatorRunners.cs`) uses `PcemInstall` and `DosBootDisk` in `Platforms/Dos`.
`PcemInstall.SelectMachine` picks a machine from the profile (CPU, card bus) whose ROM files exist, and checks the card's
video BIOS (`CardRoms`, names as in PCem's `vid_*.c`). `DosBootDisk` reads a user's bootable FAT12 floppy (boot sector,
kernel files, `COMMAND.COM`) and writes a new one with `Fat12Floppy`, rewriting only the BPB so the geometry suits the
machine; system files come first in the root directory. PCem derives every writable path from the folder of its
executable, and writes `flash.bin` into the first ROM path holding the board's folder. `PrepareHome` therefore copies the
program and DLLs to a private home, writes `pcem.cfg` there with `roms_paths` = `<home>/roms` (empty board folders) then
the user's ROM folder, and seeds `nvr/default` with the factory CMOS images minus their hard disk. Memory sizes in the
machine table match those images, and XT machines get two floppy drives (the IBM XT BIOS reports error 601 otherwise).
The run writes `build/pcem/boot.img` and `classicstudio-<machine>.cfg`. The IDE's DOS build calls `build-and-run.ps1
-NoLaunch` when **Run > PCem** is selected (`ClassicMacIdeSettings.DosEmulator`). Tests: `PcemRunTests` (made-up ROMs and DOS
files).

**Atari and Spectrum disks.** `AtariDisk` builds a bootable ATR from an XEX with the loader in `atari_boot.s` (its
assembled bytes are embedded and checked against the source when cc65 is present). `Plus3Disk` takes the CODE blocks of
Z88DK's TAP file, writes a +3DOS file system with a `DISK` BASIC loader and wraps it in a `.dsk`. A `FloppyMedium` with
`RawSize` set is written to a physical disk from `ToFlux`, its bare sector data.

**DOS processor and coprocessor.** `DosCompilerOptions` writes `dos-compiler.cfg`; `build.bat` turns it into
`CPU_ARGS` and `FPU_ARGS` for every `wcc` and `wcl` line. Open Watcom needs no patch: the V20 is an 80186 target, and
its own opcodes are inline assembly in `platforms/dos/runtime/v20/nec_v20.h`.

Without a `dos-compiler.cfg` a Hercules build is compiled for a V20 with an 8087, any other build for an 8088 with an
automatic coprocessor. The rule is in two places that must agree: `DosCompilerOptions.DefaultsFor` (menu, DOSBox-X and
PCem configuration) and the `HERCULES` variable of `build.bat` (with `build-and-run.ps1` for DOSBox-X `cputype`).
PCem has no NEC processor and its 8088 executes the 80186 opcodes as jumps and returns, so `PcemInstall.CandidatesFor`
gives V20 programs the `ami286` machine, and `SetCmosDisplay` sets the display type in its CMOS image.

**Floppy export and writing.** `ProjectDiskImage` resolves the compiled artifact in the workspace's `build/` folder,
validates its media shape, and produces the image for both Home commands. It reuses the FAT12, Amiga OFS and C128 CP/M
image writers and packages Commodore PRGs into D64, D71 or D81 with the selected PETSCII disk label.
`FloppyHardware` builds argument lists for Greaseweazle and
OpenCBM based on the selected medium. The DOS format picker uses the geometry-specific FAT12 images from
`Fat12Floppy`, which also backs the DOS mouse-driver disk.
The Macintosh 400 KB export adjusts the HFS allocation map and alternate volume header of the 800 KB build image
after checking that all allocated blocks fit. The 1.44 MB export uses Retro68's HFS tools to copy the compiled
MacBinary into a temporary volume, preserving both forks.
The process runner streams output with a cancellation token and deadline and parses track progress, spindle speed
and completed transfers. `FloppyWriteWindow` confirms the destination before writing, compares IEC read-back bytes,
and saves tool commands, versions and output in the IDE data folder under `floppy-logs/`.
The IEC preflight uses `cbmctrl detect` and `dir`, checks reported drive types against the image, and plans any requested
reset and 1541 format. The formatter's drive status must report success before image transfer.
Greaseweazle options store a drive type for each select line and an optional density-pin level. The write dialog uses
`CheckFluxDrive` to validate the declared drive against the medium and show geometry warnings before confirmation.
`ToolOptionsWindow` has independent interface tabs and stores drive and verification preferences in
`settings.json` under `floppyHardware`. [Floppy hardware guide](floppy-hardware.md)

`FloppySetupWindow` is the guided setup. `FloppySetup` (Core) turns tool output into pass or fail results with advice
and builds the one-track scratch test; `gw info` is judged by its output because it exits 0 without a board. The window
takes the tool runner and confirmation as parameters, so the smoke test walks it without hardware.

`SerialPortChoices` shares Windows COM enumeration between Greaseweazle setup, Serial Terminal and the Serial
Agent connection window. Editable selectors retain their text when the port list is refreshed.

The tool installer verifies the release archives for Greaseweazle, Basilisk II and OpenCBM before extracting
their runtime files to the tools folder. The optional XUM1541 configuration step checks OpenCBM's registered
plugin and can invoke the vendor WinUSB setup for a connected adapter. [Installing tools](installing-tools.md)

The Macintosh build translates the workspace's `src/` and `build/` paths for WSL and passes them directly to CMake.
Unchanged generated sources retain their timestamps, so CMake reuses each project's object files on the next build.
The same build directory holds the HFS disk, MacBinary and linked ELF for deploy and memory reporting.
`MacBuildCleaner` removes the workspace cache as part of Clean Build Output.

**Music designer.** The Sound editor (id `sound`, document `MainWindow.SoundDesigner.cs`) is integrated like the Form and
Flow designers. Core: `DockIds.MusicInspector`, `DockIds.Instruments` and `DockIds.Mixer` (`DockIds.MusicPanes`) are tool panes
in `DockLayouts.DefaultPlan` (right, left and bottom, hidden by default); the editor still belongs to
`PanelGroup.Behaviour`. App: `ApplyMusicDesignerState` (run on every document selection change and from
`EnforceToolRules`) shows the contextual `Music` ribbon tab and the three panes while the Sound document is the active one,
hides them otherwise, gives the document's pane most of the width (`DockWorkspace.SetDocumentEmphasis`) and opens or closes the
MIDI device. The Window menu has an entry per pane; Window > Layout and the remembered project layout include the panes. The
panes are registered with `RegisterTool` in `BuildMusicDesigner`; the old controls (`_soundChipBox`, `_soundTempoBox`, ...)
keep their names and are only re-parented, so the playback, file and export code did not change. Views: pattern grid
(`MainWindow.SoundTracker.cs`), piano roll and waveform (canvas drawings in `SoundDesigner.cs`). Mixer state lives in the
song: `SoundMixer` (`Sound/SoundMixer.cs`: mute, solo, `ChannelVolumes` 0-15, `Gain`, applied by `SoundSequencer`).
Pattern edits that are independent of WPF are in `SoundPatternOps` (transpose, volume interpolation, insert/delete row, resize).
Tests: `MusicDesignerTests`, `DockLayoutTests`; `SelfTestMusicDesigner` runs in the smoke test.

**Game sound.** The example games share a small sound layer in `Platforms/Source/Games`: `retro_sound.h` (a frame-driven
sequencer: `retro_sfx(id)`, `retro_music(on)`, `retro_sound_tick()`, `retro_sound_key()`), the backend call
`retro_gfx_tone(voice, note, noise)` declared in `retro_gfx.h` and implemented by every `retro_gfx_<platform>.c`, and the
generated `game_sound.h`. Data are byte pairs `{ note, frames }` (0 rest, 1..127 MIDI note, +128 noise, 255 end of list; the
tune loops, an effect stops); `GameSoundExporter` (`Sound/GameSoundExporter.cs`, export format `SoundExportFormat.GameSound`
of the Music designer, which writes `src/game_sound.h`) builds them from a `.cmsound`: the tune is channel 1 of the order list,
the effects are `SoundProject.Effects` (stepped pitch sweeps, two frames per step) plus the patterns named `Jingle ...` outside
the order list; `SFX_<NAME>` constants are generated from their names. `retro_sound.h` itself redefines `retro_gfx_present()` (so every
presented frame calls the tick) and `retro_gfx_poll_key()` (so the mute key, `M` or `RETRO_SOUND_MUTE_KEY`, is swallowed), which
makes games on `retro_gfx_game.h` and games that call `retro_gfx_*` directly (Vector Arena, Crypt Delve, Pong Duel) behave alike.
A game that reads keys in another translation unit (`retro_input.c`, Pong Duel) passes the key through `retro_sound_key()` itself. Builds with
`RETRO_NO_SOUND` or `RETRO_TEST_HOOKS` (the Game Test host driver) and text editions get empty `retro_sfx`/`retro_music` macros, so
nothing is linked and the engines stay deterministic. `GameSoundLibrary` (`Platforms/Source/GameSoundLibrary.cs`) holds the
original compositions as note strings (`E4:2 r:2 ...`, C4 = middle C, a note of two rows or more is released on its last row)
and creates each game's document with the chip of the platform; `PortableGameTemplate.ReadSourceFiles` adds `<stem>.cmsound` and
`game_sound.h` to every graphical edition, `GameSoundLibrary.SilentBecause` writes a silent header where the program has no room
(Watershed on the Apple II and C64, Breakwater Ledger, Ember Ledges, Flip Fields, Twenty-One Table, Lucky Reels and Comet Courier on the Apple II, HCM on the C64: measured with
the cc65 link map, the sound layer costs 600 to 1000 bytes on the 6502 and these programs end within a few hundred bytes of the
limit), and prefixes the backend with `#define RETRO_NO_SOUND 1` so the tone code is left out too. The Amiga run configuration turns WinUAE sound output on when `src/game_sound.h` exists.

| Platform | `retro_gfx_tone` | Voices (`RETRO_GFX_VOICES`) | Notes |
|---|---|---|---|
| C64 | SID voice 1 (tune and effects; voice 2 is used when `RETRO_GFX_VOICES` is set to 2), pulse or noise, PAL frequency table of one octave shifted | 1 | the effect takes over the voice and the tune goes on after it (one voice costs less code) |
| Amiga | audio.device, one channel per voice, an 8 byte square or 32 byte noise wave looped by DMA, Paula period table | 2 | a voice that cannot be allocated stays silent |
| DOS | PC speaker through `sound()`/`nosound()`, noise is a rattling pitch | 1 | the effect replaces the tune while it plays; no AdLib or Sound Blaster driver |
| Mac | Sound Manager note synthesiser channel, `freqCmd` with MIDI numbers, noise sounds as a tone | 1 | needs the Sound Manager (Gestalt checked); silent without |
| Apple II | speaker toggling at `$C030` | 0 | blocking effects of about one frame per step, no tune; pitch is approximate |
| CP/M, text editions | none | - | no sound code |

**Recipe for a new game (the follow-up pass).** Done for all existing examples, including Vector Arena, Crypt Delve, Pong Duel, Metro Planner and Orbit Pinball.
1. `GameSoundLibrary.cs`: add the base id to `Games` and `Stem`, and a `Create` case (notation `E4:2 r:2`, notes MIDI 36..83, tune 8 to 45 s, a "Jingle ..." pattern per ending, 4 to 12 effects, jingles at most 250 frames, other effects at most 60). A game that already has a `.cmsound` starter (Pinball, Metro) returns that document from `Create` and stops writing its own copy and its own sound header. Use `Phrase`/`Jingle` with the document's channel count.
2. The template already ships `retro_sound.h`, `<stem>.cmsound` and `game_sound.h` to every graphical edition of a game in `Games`.
3. In the main file include `game_sound.h` before the `*_gfx.h` (under `#if RETRO_GRAPHICS` with no-op `retro_sfx`/`retro_music` macros if the game has a text edition), call `retro_music(1)` after opening and `retro_sfx(SFX_...)` from before/after state diffs. Define `RETRO_SOUND_MUTE_KEY` before the include when M is a game key.
4. Add nothing to `GameSoundTests` by hand: it takes `GameSoundLibrary.Games`. Check the C64 and Apple II fit with the cc65 link map (the program must end below $8800 on the C64); when it does not fit, add the game and backend to `GameSoundLibrary.SilentBecause`.
5. Add a "## Sound" section to the game manual and a note to `docs/game-progress.md`.

To give a new game sound: create its `GameSoundLibrary` entry (or any `.cmsound` with a tune and effects), add `game_sound.h`
to its template files, include it before the game's `*_gfx.h`, call `retro_music(1)` after opening and `retro_sfx(SFX_...)` at the
game's events (compare the state before and after the engine tick, as the real-time games do), and add the game to `GameSoundTests`
(`Games` theory data). `GameSoundTests` check each document (valid, within every chip's note range, lengths, size budget),
render the tune and effects with `SoundSynth` and the chip synthesisers (audible, not clipped, the length of the data), compile the
sequencer with `gcc -std=c89 -pedantic` against a recording `retro_gfx_tone` for one and two voices (note order, timing, effect
priority, mute) and check that test-hook builds stay silent. No test can listen: a listening pass on real machines is manual.

**MIDI input.** `Sound/MidiInput.cs`: `MidiMessage` (status/data bytes, `FromPacked` for the winmm callback word, a note-on
with velocity 0 is a note-off), `IMidiInput` (devices, open, close, `MessageReceived`) and `MidiInputSettings`
(`midi-input.json` beside the IDE settings: device name, channel filter, step entry, velocity, quantise, overdub, count-in,
metronome, program change, mod wheel, controller mixer, latency). `Sound/MidiRecorder.cs`: `MidiRecorder` turns a timed
message stream into pattern cells (sustain pedal, program change, mod wheel vibrato when `SoundFx.ForChip` has it, quantise to
1/2/4 rows, `SoundVoiceAllocator` for the voice reduction, overdub or replace, patterns of the range in order and wrapping),
`MidiStepEntry` (cursor entry with chords and note-off) and `MidiMetronome` (count-in and clicks mixed into the PCM; the
preview player is a single `SoundPlayer`, so the click is part of the rendered audio). The Windows implementation is
`WinmmMidiInput.cs` in the App (`midiInOpen` with a callback delegate, messages stamped on a steady clock and marshalled to the
UI thread by `HandleMidiMessage`); a 2 s timer rescans for hot-plugged devices. Tests: `MidiRecorderTests` use synthetic
message streams; the smoke test feeds `HandleMidiMessage` with a step entry and a recorded take and checks the undo.
Not covered by automatic tests: the winmm device itself (it needs hardware or a virtual port).

**Sound import.** `Sound/SoundImport.cs`: `SoundImporter.FromMidi` / `FromMod` reduce both formats to `NoteEvent`s
(start/end row, pitch, volume, instrument, source), `SoundVoiceAllocator.Allocate` spreads them over the chip's voices
(octave transposition into the chip range; preferred voice = source channel; a new note takes a free voice, steals the
lowest-priority sounding note if its own priority is higher, otherwise it is dropped; priority = volume + pitch/4 +
min(length, 16)), and `Fill` writes 64-row patterns and a `SoundImportResult` with human-readable notes. SMF: format 0/1,
running status, meta/sysex skipping, tempo map converted to seconds then rows at the first tempo (4 rows per beat), no
SMPTE division. MOD: `M.K.`, `4CHN`, `6CHN`, `8CHN`, `FLT4/8`, `nnCH`; the order list is walked once, `Dxx` is honoured,
`Bxx` and effects other than the first `Fxx` are not imported; period 428 maps to MIDI 48 (the Paula `BaseNote`).
`SoundDefaultTunes.Create(chipId)` builds the original eight-bar test tune through the same pipeline, so every chip
shows the same voice reduction. Tests: `SoundImportTests` build MIDI and MOD byte arrays.

**Sound preview transport and device (`Sound/SoundPlayback.cs`, `App/WaveOutPlayer.cs`).** One player serves the Sound tab:
`WaveOutPlayer` (winmm waveOut P/Invoke, no package) plays 16-bit mono PCM on a chosen device from an offset and reports the
device position; pause stores the position and stops, resume restarts at that offset. `SoundTransport` is the device-free
state machine (Stopped/Playing/Paused, Rewind, Loop, `Update(position)` returns `Looped`/`Finished`, time formatting); the
playhead row comes from `SoundSequencer` frames at `position * FrameHz`. One-shot previews (instrument, note, effect) use the
same player through `PlaySound`. `AudioOutputDevice` and `SoundOutputSelection.Resolve` map the saved name
(`ClassicMacIdeSettings.SoundOutputDevice`, empty = default) to a device. `SoundPlaybackAdvisor.Assess(platform, card, chip,
engine, output, available)` returns the intended device name and the warnings behind the banner (generic synth, no chip model,
chip not on the card, platform without sound, missing output). MIDI output is not implemented. Tests: `SoundPlaybackTests`.

**Sound projects (`Sound/SidTrackerProject.cs`).** Template `sound-tracker` of the c64 and c64u platforms: `src/main.c`
(`Sound/Players/tracker.c`) and `src/sid_player.s`. The presence of `sid_player.s` makes the project `ProjectKind.Sound`
(Code and Sound editors only, `assets/sound` as the only asset folder) and makes `SourceBuildPlan` link it.
`SourceRetroPlatform.WriteGeneratedSources` calls `SidTrackerProject.Refresh`, which writes `src/song.inc` and
`src/song_info.h` from the song at every build. Data format: `song_patterns[pattern]` points to one column pointer per voice; a
column is a list of 5-byte entries (row, note, instrument, effect, parameter) ended by row `$FF`; equal columns are stored once
(an eight-SID song would not fit in memory as full rows). The player is a cc65 `.interruptor`: on the C64 CIA 1 timer A is set
to the song rate, on the C128 it divides the raster interrupt; it does a hard restart two ticks before a note and copies the
NTSC frequency table on NTSC machines. It uses zero page `$FB-$FE` (the cc65 segment is full). `tracker.c` draws outside the
interrupt: it scrolls the pattern view (memory copy on the VIC-II, VDC block copy in 80 columns) and draws only the new row.

**Amiga MOD sound projects (`Sound/ModTrackerProject.cs`).** Template `mod-tracker` of the amiga platform (A500 and A1200):
`src/main.c` (`Sound/Players/modtracker.c`), `src/modplayer.c` and `modplayer.h`; `modplayer.c` marks the project as
`ProjectKind.Sound` and makes `WinUaeRunner` enable sound. `WriteGeneratedSources` writes `src/song_data.h`: the song exported by
`SoundTrackerExporters.BuildTrackerMod` as a byte array. `ModTrackerProject.Arrange` turns a bundled example into four channels
with synthesised samples (envelope plus loop, one-shot drums). The replayer is original code: CIA-B timer for the tempo,
`audio.device` channel allocation, DMA restart with raster-line waits; it uses no Kickstart 2.0 calls. `SoundImporter.FromMod`
copies a module of up to four channels unchanged for the `paula` chip (pattern-break rows are decimal in the file, binary in
the song).

**DOS tracker projects (`Sound/DosTrackerProject.cs`).** Template `dos-tracker` of the dos-x86 platform. Sources, all in
`Sound/Players/`: `dostracker.c` (copied as `src/main.c`, text screen and card selection), `dosherc.c` (the 720 x 348
Hercules screen), `dosvga.c` (the 640 x 480 sixteen colour VGA screen; write mode 3 draws a glyph into all four planes with
one write, write mode 1 scrolls the pattern through the latches), `dossongs.c` (song files), `dosaudio.h` (which declares the `GraphicScreen` table
both screens fill, so `dostracker.c` treats them alike), `dosplayer.c` (sequencer,
mirrors `SoundSequencer`; its presence makes the project `ProjectKind.Sound`), `dossynth.c` (cards that make their own sound,
ticked from the timer interrupt at the song rate) and `dospcm.c` (mixer, DMA ring, LPT and speaker output, GUS).
`WriteGeneratedSources` calls `DosTrackerProject.Refresh`, which writes `src/song_data.h`, `src/song_data.c` (patterns of 5-byte
cells, instruments with OPL, SID and MIDI settings and a sample; large arrays are `__far`) and `build/tracker-sound.conf`
(the DOSBox-X sound sections for the song's card), plus `src/screen_font.h` from `assets/charsets/tracker.cmchars` (the
bundled `tracker.cmchars` is written there when the project has none). The charset platform `dos-x86` exists for this: the
Charset editor is shown by default in DOS sound projects only, not in DOS games. `platforms/dos/runtime/build.bat` builds `TRACKER.EXE` (16-bit, large model,
8086 code) and `build-and-run.ps1` starts it, on a Hercules, CGA or SVGA machine
to match the profile. The graphics screens draw in small pieces and call
`screen_service` between them so that the card stays fed; wave panels are drawn one per song tick and skipped while
`sound_late` is set. To add a card, add a `Driver` entry, its id to `SoundCardCatalog` and, when the IDE uses another id, an alias in
`dostracker.c`; `DosTrackerProjectTests` checks that every DOS card of the IDE has a driver.

**Original synthesizer songs (`Sound/Songs/`).** `SynthSongs` holds the songs (nine originals and one traditional melody) as composition data (`SynthScore.cs`:
chords, melody strings such as `d5:6 f5:2 | ...`, drum grooves, bass and arpeggio figures, sections and form).
`SynthArranger.Arrange(song, variant)` composes the parts and maps them onto the voices of a `SynthVariant` (1, 2, 4 or 8
SIDs, Paula, DOS) as an ordinary `SoundProject`; small machines merge parts (`Interleave`, `Gaps`) rather than dropping
tracks. They are `SoundExampleKind.Song` entries of `SoundExamples`, so `Import(example, chipId, sidCount)` arranges
instead of parsing a file, and the tracker projects' `Arrange` methods use the same path. Filter sweeps are effect `$14`
cells, which `sid_player.s` writes to `$D416` of every SID. The builds write the library beside the program:
`ModTrackerProject` as `build/songs/*.mod`, `DosTrackerProject` as `build/*.CTS` (layout in the header comment of
`Sound/Players/dossongs.c`, which loads them; `song_data.h` therefore declares the song as a `SongInfo` struct with the
`SONG_*` names as macros). `ProjectDiskImage` and `PcemRunner` add the files that fit on a floppy. Because the songs are
code, a change to a song shows only in documents arranged afterwards. `SynthSongTests` checks length, loop, every variant
and the player data limits.

**Bundled examples (`Sound/SoundExamples.cs`).** `Sound/Examples/*.mod|*.mid` are embedded as
`ClassicMacIde.MusicExamples.<file>` and listed in `SoundExamples.All` (title, author, licence, source). `SoundTutorialProject.CreateAt` (the New Project wizard, for a tracker template and the song chosen there) creates a sound project (below) for the chosen machine and writes the three songs (Grieg, Bach and the original Neon Horizon, which `scripts/music/make-neon-horizon.py` generates as MIDI); the chosen one becomes `assets/sound/song.cmsound`. A test imports each
one through `SoundImporter` and checks that every entry is documented in `MUSIC-EXAMPLES-LICENSES.md`. Add a file only after
reading its licence on the source page, and add it to both places.

**Project schema.** Projects are schema version 2, which adds an `ide` stamp
recording the saving version. Version 1 files open unchanged and are migrated in
memory. The first save over an older file keeps a one-time copy as
`<project>.cmideproj.v1.bak`. Files from a newer IDE are rejected with a message.
Add one migration step in `ClassicMacProjectSerializer` for each future schema
change.

**Target profiles.** Add hardware profiles and capabilities in the platform module.
`ApplyTargetProfile()` applies the selected profile to the UI.

**Command line.** `ClassicStudio.exe [project.cmideproj]` opens a project at
startup. `ClassicStudio.exe --smoke-test [project.cmideproj]` builds every
window off-screen against a throwaway data directory, runs self-checks (undo and
redo, copy/delete/reorder, profile and emulator availability, zoom), and exits 0
or 1. On failure the reason is written to `smoke-test.log` in the newest
`%TEMP%\cms-smoke-*` directory. Setting `CLASSICSTUDIO_SMOKE_SHOT=<file.png>`
also saves a screenshot of the main window.

**Source layout.** The main window is a partial class split by topic:
`MainWindow.xaml.cs` (state, constructor, window title), `.Project`, `.Editor`,
`.Surface` (placing, selecting, moving, resizing), `.Preview` (widget rendering),
`.Inspector`, `.Events`, `.Components`, `.FormProperties`, `.Targets`, `.Build`,
`.Serial`, `.Panes`, `.Edit`, `.History`, `.Settings`, `.Zoom`, and `.Startup`.
Do not name a file `*.Designer.cs`; the compiler treats it as generated code.

## MCP server for AI assistants

`ClassicStudio.Mcp` (project `src/ClassicMacIde.Mcp`) is a small Model Context
Protocol server that speaks JSON-RPC over stdio (one message per line). The
catalog and analysis tools are read-only. The editing tools (below) change the
project file or write generated sources; they are marked `readOnlyHint: false`
in `tools/list`, and setting `CMS_MCP_READONLY=1` in the server's environment
hides them.

| Tool | What it returns |
|---|---|
| `list_widgets`, `list_components`, `list_target_profiles` | The catalogs the designer uses |
| `read_project` | A summary of a `.cmideproj`: controls, bounds, handlers, components |
| `validate_project` | Runs the real generator in memory and reports the first error |
| `check_code` | The Check Code advice for the project's C files |
| `toolbox_lookup` | Toolbox signatures and trap numbers (uses the index saved by code completion) |
| `get_guidelines` | Rules for writing C for generated projects |
| `add_control`, `update_control`, `remove_control` | Edit the form: widget type, position and size, text, widget properties, event handlers |
| `add_component`, `update_component`, `remove_component` | Edit nonvisual components and their handlers |
| `set_form_title` | Change the window title |
| `generate_sources` | Write `designer_form.c/.h/.r` and `CMakeLists.txt` into `src` (user files only when missing) |

Edits go through `ClassicMacProjectEditor`, which runs the loader's own validation on the result, so an
invalid edit (control outside the form, unknown property or event, bad handler name) is refused and the file
stays as it was. A project file at an older schema is backed up once as `<file>.v<n>.bak` by the serializer.
The IDE watches the open project file: after an outside edit it reloads when there are no unsaved changes,
and otherwise tells you in the status bar and keeps your edits.

Build it with `dotnet build src/ClassicMacIde.Mcp -c Release` and register
`dotnet <repo>\src\ClassicMacIde.Mcp\bin\Release\net10.0\ClassicStudio.Mcp.dll`
as a stdio server in your client. For Claude Code:
`claude mcp add classicstudio -- dotnet <path-to-dll>`. For VS Code, add a
server with `"type": "stdio"`, `"command": "dotnet"` and the DLL as its argument
to `.vscode/mcp.json`. The protocol is covered by tests that drive the server in
process and through a real `dotnet` process; it has not been tried with a
specific client product.

## Assistant pane (AI)

Window > Assistant opens a chat tab at the bottom. It works on the open project: the model reads it and
edits it through the same tools as the MCP server (`McpTools`), and **every tool that changes a file asks
you first** (Yes/No with the tool name and arguments). After an edit the IDE reloads the project file. An
unsaved project is saved before the model reads it.

**Code map.**

| Part | File | Role |
|---|---|---|
| Message types, `IAiProvider`, `AiAgent` | `Core/Ai/AiTypes.cs`, `AiAgent.cs` | the bounded tool-calling loop (12 steps) with an approval callback; `SendAsync(..., onTextDelta)` streams when the provider can |
| Providers | `AnthropicProvider`, `OpenAiResponsesProvider`, `OpenAiProvider` | one class per wire format; all three implement `IStreamingAiProvider` |
| Streaming | `AiStreaming.cs` | `SseReader` (server-sent events) and one accumulator per wire format that rebuilds the same `AiResponse` a non-streamed call gives; unit-tested with canned event sequences |
| Connections | `AiProviderCatalog` | the three kinds, endpoint validation, key targets, `Create(...)` that returns the provider or the reason it cannot be built |
| Personalities | `AiPersonalityCatalog` | six levels (id, name, description, rest pose, hidden instruction) |
| System prompts | `AssistantPrompts.Build` | identity and boundaries, project and platform, tool rules, personalities, local or hosted model behaviour |
| Chat Markdown | `ChatMarkdown` | headings, lists, quotes, fenced code, rules, tables, bold/italic/code/links; tolerant of a half-streamed answer; only http(s) links open |
| UI | `App/AssistantPanel.cs`, `AssistantSettingsWindow.cs`, `AiPersonalityPicker.cs`, `ChatMarkdownView.cs`, `CodifracticPet.cs` | the pane, the connection dialog, the personality dropdown, the Markdown view, the pet |
| Main window glue | `MainWindow.Assistant.cs` | `AssistantHost`: settings, project path and platform, the tools, the approval dialog |

**Connections** (the pane's drop-down, Settings... for model, base URL and key). Each connection remembers its own
model and base URL (`AiConnections` in the settings; the selected one is mirrored in `AiProvider`, `AiModel` and
`AiBaseUrl`):

| Id | Kind | Wire format | Notes |
|---|---|---|---|
| `anthropic` | Claude | Anthropic Messages API | default model `claude-sonnet-5-5`; needs a key |
| `openai-responses` | OpenAI (Codex) | OpenAI Responses API (`/v1/responses`, `store: false`) | default model `gpt-5.5`; needs a key (none on this machine's own network) |
| `openai` | OpenAI-compatible | chat completions | OpenAI, OpenRouter, or a local server (Ollama, LM Studio, LiteLLM); a model name is required; HTTP is accepted for loopback, private ranges, `.local` and single-label hosts, HTTPS anywhere |

API keys are stored in the Windows Credential Manager only: `ClassicStudio/ai-key` for Claude and
`ClassicStudio/ai/<kind>/<hash of the endpoint>` for the others, so each endpoint has its own key and a key is never
sent to an endpoint it was not saved for. Settings.json and the logs never contain a key. `Create` refuses an HTTP
address outside the user's own network.

**Personalities.** `helpful`, `descriptive`, `strict`, `cooperative`, `retro` and `concise`; one or more can be selected
(at least one stays on) and their instructions go into the system prompt as hidden metadata. Selecting or removing
one starts a new chat, as do changing the connection or the project tools switch.

**Pet.** Codifractic is drawn in `CodifracticPet.cs` from WPF shapes (no image files): a small robot with a
Sierpinski-triangle antenna, seven poses (idle, thinking, reading, coding, running, celebrate, error) with bobbing,
tilting and blinking animations. The first selected personality decides the rest pose; the chat drives the pose from the
request state (thinking while it waits, coding while text streams, reading while a tool runs, celebrate when done, error
on a failure or a denied change). The artwork is original; there is nothing to license.

Extension points: a new connection kind is one `IAiProvider` (plus `IStreamingAiProvider`), one entry in
`AiProviderCatalog.All` and a branch in `AiProviderCatalog.Create`; a new personality is one entry in
`AiPersonalityCatalog.All` (give it a rest pose that exists in `CodifracticPet.States`).

Tests: `AssistantAndFeedbackTests` (prompts, personalities, provider selection and validation, key targets, SSE and the
three accumulators, the Responses request, Markdown, settings defaults) and `AiTests` (fake HTTP handlers, scripted
provider). `ClassicStudio.exe --smoke-test` builds the pane and its pet, renders a Markdown answer and opens the
feedback and crash windows (`MainWindow.SelfTestAssistantAndFeedback`). The providers have not been exercised against
the live services; the wire formats follow their public documentation and are covered by canned replies.

## Code assistance (completion, IntelliCode, AI helpers)

Pure logic is in `ClassicMacIde.Core/CodeAssist` (no UI types, unit-tested); the editor glue is in `App/MainWindow.Completion.cs`,
`MainWindow.CodeAssist.cs` and `CodeAssistUi.cs`.

| Piece | Where | Notes |
| --- | --- | --- |
| Symbols | `CodeSymbol` | name, kind, signature, description, source header, parameters; `FromPrototype` parses `int f(int a)` |
| Project index | `ProjectSymbolIndex` | regex-based C extractor on comment- and string-stripped text (functions, macros, structs/unions/enums with members, typedefs, globals); incremental per file by timestamp and length; skips `build`, `bin`, `obj`, `.git` ...; thread-safe; `Refresh` is cancellable and runs on a background task, `UpdateFile` indexes unsaved text |
| Library catalogs | `SymbolCatalog.Sections` | curated names and signatures per header with a platform filter (platform ids as in `RetroPlatform`; `PlatformFamily.Base` maps c64u to c64) |
| Engine | `CompletionEngine` | `Analyze` (context kind and IntelliCode key), `Complete` (merge, filter, rank), `Signature`, `QuickInfo`, `Lookup`; ranking = match quality + origin weight + included-header bonus + 40 x IntelliCode boost |
| Snippets | `SnippetCatalog` | `${1:name}`, `$0`; `Expand` indents continuation lines and returns the caret and selection |
| Signature help | `SignatureHelp` | scans back from the caret over the last 4000 characters for the innermost call and argument index |
| IntelliCode | `IntelliCodeStore` | per project JSON in `<user data>/code-assist/intellicode-<hash>.json`, half-life decay of 45 days, capped, `Reset`/`ResetAll`; context keys are `arg:<function>:<index>`, `after:<token>`, `member:<expr>`, `include` |
| AI settings | `CodeAssistSettings` (in `ClassicMacIdeSettings.CodeAssist`) | completion, while-typing, IntelliCode, AI master switch, inline (off by default), context level, size limit, inline delay |
| AI context | `AiContextBuilder` | selection first, then surrounding lines up to the limit, then signatures of used symbols; everything goes through `SecretScrubber` |
| Secrets | `SecretScrubber` | private keys, well-known token shapes, bearer headers, quoted and bare `password=`/`key=` assignments, `#define SECRET`, URL credentials, long hex, the profile folder; `IsSensitiveFile` blocks `.env`, `*.pem` ... |
| Prompts | `AiCodePrompts` | system prompt written for the retro toolchains (cc65, Retro68, Open Watcom, amiga-gcc, Z88DK limits); one user prompt per `AiCodeAction`; `ExtractCode` and `CleanInline` handle replies |
| Run | `AiCodeService.RunAsync` | one provider call without tools, so the model cannot touch the project |
| Diff | `TextDiff` | line LCS grouped into hunks; `Apply(acceptedHunks)`; keeps the original line endings |
| Regions | `CodeRegion.EnclosingFunction` | the function around the caret when nothing is selected |

The App never edits the file from an AI reply directly: `AiResultWindow` shows the diff (and exactly what was sent) and
`MainWindow.ShowAiResult` applies the accepted hunks as one undo step, only if the original text is still there. The
connection and key come from the assistant (`AiProviderCatalog.Create`, `AssistantPanel.ReadKey`); there is no second
credential. Completion lists are computed with `Task.Run` and shown only if the caret has not moved; index refreshes run
in the background after a save or a project change; the open buffer is pushed into the index lazily when dirty.

**Adding symbols for a new platform or library:** add a `SymbolCatalog.Section` (header name, platform ids, `IsGameLibrary`,
entries as `"prototype | description"`, macros). Sections with a non-empty platform list count as native and rank above the
portable ones; a header the file already includes gets a bonus. Add snippets to `SnippetCatalog.All` with a platform list
the same way, and members of library structs to `SymbolCatalog.KnownStructs`. `CodeAssistTests.EveryCatalogEntryParses` and
`CatalogIsPlatformAware` keep the data honest. To add an AI action, extend `AiCodeAction`, its branch in
`AiCodePrompts.Build` and the menu in `BuildEditorContextMenu`.

Tests: `CodeAssistTests` and `CodeRegionTests` (indexer, incremental refresh and cancellation, catalogs, completion ranking,
members, includes, comments and strings, snippets, signature help, IntelliCode persistence and decay, scrubber, context
trimming, prompts, reply cleaning, diff hunks, settings). `ClassicStudio.exe --smoke-test` opens the completion window in
the live editor (`MainWindow.SelfTestCompletion`), accepts an item, checks IntelliCode recording, signature help, F1, the
AI menu, the ghost-text generator and the result window. Live model calls have not been exercised; the prompts are covered
by a fake provider.

## Feedback and crash reports

Help > Send feedback opens `FeedbackWindow`; the unhandled-exception handlers (`CrashReporter.Install`: the
dispatcher, `AppDomain` and unobserved tasks) open `CrashWindow`. The pure logic is in `ClassicMacIde.Core/Feedback`:

* `FeedbackReportBuilder` builds the subject and body of a feedback message (category, urgency 1 to 5, title,
  description, optional name) and of a crash report (exception, scrubbed trace, what the user typed). System
  information and the last 60 lines of build output are attached only when the user ticks them.
* `ReportScrubber` runs over everything that goes into a report: the user profile folder becomes `%USERPROFILE%`, the user
  name and computer name are replaced, API keys, bearer tokens, `key=value` secrets, passwords inside URLs, other mail
  addresses and long token-like strings are replaced by `[secret]` or `[email]`.
* `FeedbackMail` validates the address and builds a `mailto:` link (shortened to 1900 characters with a marker; the full text
  goes to the clipboard then).

Nothing is ever sent automatically and there is no SMTP or MAPI code: the windows show the scrubbed report in an editable
box and offer **Open in mail program** (a `mailto:` link, the user presses Send), **Copy report** and **Save to file**. The
crash dialog is shown at most three times per session and once per distinct error (exception type and top frame); a fatal
error shows it before the process ends.

**The feedback address** is the `FeedbackEmail` setting (`ClassicMacIdeSettings`), edited in Tools > Options > Feedback or in
`%LOCALAPPDATA%\ClassicStudio\settings.json`. It is empty by default; with no address the mail button is disabled and the
windows say that no feedback address is configured.

## Workspaces, game profiles and editor layouts

`GameWorkspace` (Core/Platforms) defines the project folder layout and `Scaffold` creates it for every new project:
`src/`, `assets/<kind>/` (only the kinds the platform and game profile use), `docs/`, `build/`, `README.md`,
`.gitignore`. Asset files in a template's source set move to their folder by extension (`AssetFolderFor`). Editors use
`GameWorkspace.ResolveAssetPath` so projects with a flat `assets/` folder keep working.

`EditorLayouts` decides which editors a project shows:

- `Capabilities(platform)`: what the platform can do (designer, flow, sprites, tiles, palette, data, animation,
  entities, sound, hex map, rules, scene, track, charset, tests). Nothing beyond it is ever shown. Rules is on every platform,
  Scene and Track need sprites, Charset is C64, C128, Apple II and Amiga (`CharsetPlatforms`).
- `Defaults(platform, kind, GameProfile?)`: applications get designer + flow; games get the editors of their
  `GameProfile` (`Puzzle`, `Sports`, `Management`, `Strategy`, `RealTime`, `Board`, `Adventure`, `Racing`, `TextGame`). `GameProfile.Detect` recognises the game
  from workspace files (`watershed.cmhex`, `touchline.cmdata`, `harbor.cmdata`, `maze_engine.h`, or any `.cmscene`,
  `.cmtrack`, `.cmchars` or board/card `.cmrules` file under `assets/`).
  `GameProfile` (`Puzzle`, `Sports`, `Management`, `Strategy`, `RealTime`, `Arcade`, `Platform`, `Scroller`, `TopDown`).
  `GameProfile.Detect` recognises the game from workspace files (`watershed.cmhex`, `touchline.cmdata`, `harbor.cmdata`,
  `maze_engine.h`, `arcade_engine.h`, `ledge_engine.h`, `canyon_engine.h`, `crypt_engine.h`, `pinball_engine.h`, `comet_engine.h`).
- `Resolve(...)`: defaults adjusted by `EditorPrefs` (`editors.cmprefs`, written by Window > Editors).

`IdeWindows.For(platformId, projectOpen)` (Core, `Platforms/IdeWindows.cs`) lists every editor and tool pane with whether the
platform supports it and the reason when not; it supplies the titles of Window > Editors and the Home ribbon's **Window**
drop-down (`MainWindow.WindowMenu.cs`). Both go through `SetEditorsVisible` (writes `editors.cmprefs`, applies once);
`ShowIdeWindow(id)` shows and activates one window, `ShowAllWindows()` and `ResetDockLayout()` back the last two entries.
`C64DesktopDesignerTests` creates every desktop template of every C64 and C128-native profile (all VIC-II models and modes)
and requires the designer; the C128 Z80 / CP/M profiles (platform `cpm-z80`) and the Apple II have no form toolkit yet, so
their desktop projects show no designer until one is registered through `ISourceFormSupport`.
`IdeWindowsTests` covers the per-platform enabling and the smoke test opens a hidden pane from the drop-down.

To add an editor, add its ID to `EditorIds`, its capability to `EditorLayouts.Capabilities`, its default to the game
profiles that need it, a tab in `ApplyPlatformEditors`, and a case in `EditorLayoutTests`. To add a game archetype,
add a `GameProfile` and its detection rule.

Graphical game variants use the logical 256x192 `retro_gfx.h` API. One backend source per machine
(`retro_gfx_mac.c`, `_dos.c` with `-DGFX_VGA|CGA4|CGA2|HERC`, `_amiga.c`, `_c64.c`, `_apple2.c`, `_host.c` for tests);
`retro_gfx_text` replaces whole 8x8 cells (glyph on black). The Apple II build links at `0x4000` (Hi-Res page 1 is
`$2000-$3FFF`) with a 768-byte C stack (`-Wl -D,__STACKSIZE__=0x0300`; HIMEM `$9600` is the limit) and trims the ProDOS
template disk.

**Screen layout.** A game lays out its screen in logical cells: text never shares a pixel with a picture, so a message
line has a row of its own below the playfield (or clears a bar first, as Vector Arena does), and no help line exceeds
32 characters. The playfield should fill the frame: the party, tactics and stealth maps are drawn with doubled 16 x 16
tiles (`expedition_grid.h`: `grid_cell`, `grid_zoom`, tile ids 64..127) when the map fits; the Game Gear and Lynx, which
show a window of the frame, keep the 8 x 8 layout (`EXPEDITION_TALL` is not defined there, and `EXP_ROW(compact, tall)`
picks the text row). The platform projects rewrite some of these source lines (`SegaGameGear.cs`, `SegaProject.cs`,
`NesProject.cs`, `MegaDriveProject.cs`), so change a line and its replacement together.

### Game rendering and performance switches

The Macintosh, DOS and Amiga backends collect changed 8×8 cells in `retro_gfx_dirty.h`. Present merges adjacent
cells and consecutive full-width bands before copying. Software sprite saves and the DOS mouse pointer invalidate their
old footprints after the copy. The Apple II page-flip edition tracks spans of HGR byte columns so it can also copy the
palette bit in bytes shared across logical cells. The C64 and single-page Apple II backends draw into visible memory.

`RETRO_GFX_CELL_DIFF` is set by the Mac, DOS and Amiga game builds. Bellroot Caravan's map, Floodplain Signals and
Glass Archive compose their opaque cells before updating the display. Changes to map art invalidate the shadow.
Bellroot combat continues to draw its free-position portrait. Lucky Reels caches symbols between draws and resets the
cache after a clear. Apple II keeps the existing reel renderer because HGR cells can share a byte and its palette.

The game project templates ship the dirty-map and FPS headers with the backends that include them. New headers are
embedded by the Core project's game-header glob. Inline native code and custom-chip calls stay in their backend
translation units. The [improvement manual](../docs/improvement-manual.md) lists the optional defines, build switches and target
checks. The host test backend continues to use the original C view and game timing.

### Real-time archetype engines

#### Mars Conquest

The template's C89 engine in mars_engine.h handles production, fog, combat and harvesting. mars_ai.h reads the build order, composition, schedule and harvester count from mars.cmdata, rebuilds what was lost, sends waves, defends, pulls damaged units back and retargets.

Movement is one tile per hop (the unit's speed accumulates to `MARS_STEP`), so the occupancy map always names one cell per unit. A unit steps straight while every step gets closer to its destination; once blocked it asks for a route (`MARS_SEEK`). mars_flow.h runs one breadth-first search at a time (two direction bits per cell, a ring buffer and a per-tick budget); `mars_search_tick` serves the waiting units in turn and copies the next stretch of the route into each unit's own path, so new orders do not disturb units already under way. Distances to buildings are measured to the footprint (`mars_gap`). A unit in the way is swapped with when it is idle, comes head on or has blocked for long; a unit with no route gives up. Objectives are the `MARS_GOAL_*` values of the economy table, checked by `mars_won()`. `MarsMovementTests` compiles the engine for the host and orders units around every mission map (march, crossing traffic, harvest and assault) for several editions; run it after changing movement, maps or unit limits.

Memory on the 8-bit editions: the stock C64 keeps the occupancy map and unpacked terrain at `$B000`/`$B400` with the screen data in `$A000-$AFFF`; the C128 keeps them at `$1300`/`$1700`, the fog at `$1B00`, the search arrays in the unused RS-232 buffers at `$0C00-$0DFF` and its character set and screen at `$B000-$BBFF`; the IIe keeps the engine tables below the Hi-Res page in `LOWBSS`, which is not cleared at start, so only arrays that `mars_reset` clears may go there. The Ultimate build keeps everything below its sprites at `$C340`, which is why its maps are 48 x 48; a map size that is not a power of two divides on every cell-to-column conversion. Its cartridge loader links with a `__STACKSTART__` that leaves room for the whole banked image. Check the link maps after adding state. The Game Test driver runs the same rules against test_map.cmlevel. The side panel is chosen by `mars_context()` in mars_view.h from the selection (Castrum, units or a unit producing building), and `mars_listed()` filters the build list to match. mars_save.h writes the mutable tables (actors, sides, ore, fog, groups, clock) to `mars.sav` with stdio, or with cbm file calls on cc65, and rebuilds the occupancy map and path field on load; the Apple IIe and stock Commodore 64 builds leave it out for lack of memory.

The target front ends set the camera, HUD and native input. The QuickDraw and Amiga editions read pointer events directly from their backends. DOS uses INT 33h. mars_vicii.c assigns one programmable character per tile with VIC colour RAM and a hardware cursor. mars_hgr.c draws one seven-dot Hi-Res byte per tile. The Apple IIe ProDOS system file relocates the program above Hi-Res page 1, loads art and maps into the Language Card and caches terrain rows in auxiliary memory. The Ultimate build packs its executable into a banked cartridge and uses REU transfers and turbo detection through the existing Ultimate runtime.

The Hercules and Macintosh 1-bit editions (`MarsEdition.Native`) share mars_mono.h, which draws the whole screen into a one-bit bitmap using the dedicated art from MarsMonoArt.cs. mars_herc.c writes that bitmap to the Hercules graphics page and mars_mac1.c copies it to a full-screen QuickDraw window; both replace the generic backend, and the project gets no palette asset.

MarsProjectAssets exports mars_maps.h, mars_art.h, mars_data.h, mars_sound.h, the input tables and tech_table.h from the saved workspace. The terrain is run-length encoded per row and ferrite amounts are sparse. A build checks the dimensions, supported IDs, footprints, starting sites, and that ferrite, the enemy camp and the beacon can be reached. The default maps come from the layouts in MarsLayouts.cs. TechDocument validates mission reachability, producers and AND/OR dependencies. UnitDocument resolves ordered layers from the sprite dataset. Add an edition by defining its size and limits in MarsEdition, giving it a target front end, and generating its assets in MarsContent and MarsArt.

`starfall-guard` (`FIXED_ARCADE`), `ember-ledges` (`PLATFORM`), `comet-courier` (profile `Scroller`, detected by `comet_engine.h`), `canyon-strike` (`SCROLLER`) and `torchlight-crypt`
(`ACTION_TOPDOWN`) follow Cellar Chase: `<name>_engine.h` is a pure frame stepper (`arc_tick`, `ledge_tick`, `can_tick`,
`td_tick`), `<name>_gfx.h` draws (opaque tiles through a screen shadow so only changed cells are written, sprites in slot
order), `<name>_main.c` is the loop. They are graphical only (`PortableGameTemplate.ArcadeId` etc., listed in
`GraphicsTemplates`). Starter assets travel with the template (`ReadSourceFiles`): `<game>.cmsprites` (generated from the
art in `retro_art.h`, kept in step by `GameArtDatasetTests`), `<game>.cmdata` (tuning, plus `terrain` and `spawns` for
Canyon Strike), exported to `<game>_data.h` with `DataTableExporters.ToC`, and `.cments` starters for the games whose
profile shows the Entity editor. Memory: all four build with cc65 for the C64 (BSS ends below `$8800`); on the Apple II
Starfall Guard and Ember Ledges fit, Canyon Strike, Torchlight Crypt and graphical Watershed Councils do not, so
`PortableGameTemplate.Fits(templateId, platformId, hardwareId)` hides them there unless the hardware is the
`apple-iiee-128k` profile (`AppleGraphics.Enhanced128Id`, machine iiee, AppleWin `-model apple2ee`).

#### Comet Courier engine

`comet_engine.h` keeps all state in one struct `cm` (hero in pixels, vertical speed in 1/16 px per frame; foes, shots and the
`taken` bit set of collected items), so `comet_tick` is deterministic and tools such as the play-through solver can snapshot
it by copying. The 96x24 world is the `level` Data table (21 rows of 96 characters, lower rows repeat the last one); the
camera moves one tile per frame outside a dead zone (`cmt_camera`) and `comet_gfx.h` redraws changed cells via a shadow.
Tuning (`tuning`, `foes`) comes from `comet_data.h`. Memory: C64 builds define `RETRO_C64_MAX_TILES 40` (prepended in
`ReadSourceFiles`) so BSS ends below `$8800`; the Apple II 128K build wraps `cmt_key` and `cmt_pickup` in
`#pragma code-name (push,"LCX")` (Language Card segment, `RETRO_A2_LCX`) and uses `register` locals and hand-formatted HUD
text to fit. The `win`, `perfect` and `lose` routes in `GameScriptCatalog` were found with a beam search over `comet_tick`.

#### Sunset Circuit (`RACING_P3D`, `race_engine.h`)

The only game that uses the Track editor. `race_engine.h` is a frame stepper (`race_tick`) with a projection
(`race_project`) and a placement function (`race_screen`); `race_gfx.h` draws; `race_main.c` is the loop and key map.
Everything is integer maths: positions are `unsigned short` in sixteenths of a slice (a lap has at most 4095 slices,
enforced with `#error`), sideways positions are 1/1024 of the road half width, speed is in sixteenths of a slice per frame.
The clock counts frames (`RACE_FPS` per second).

Projection. Line `k` below the horizon (`k = 1 .. RACE_N`, `RACE_N = 104`, horizon at screen line `RACE_HZ = 88`) shows the road
`RACE_ZK / k` sixteenth slices ahead (`RACE_ZK = 3328`), the half width is `hw0 * k / RACE_N`. Bands are `RACE_BAND` lines
(2 in the full edition, 8 in the reduced one); going from the camera outwards `dx += curve(segment)` and `x += dx` (curves
accumulate twice), `dy += hill(segment)` (once), each scaled by `k`. `race_project` fills `race_cx`, `race_hw`, `race_top`,
`race_bot` and the stripe parity `race_par` per band; the reduced edition does it with 16-bit arithmetic only, 13 bands and no
hills (the 6502 and the 68000 spend 5 to 30 times as long on `long` operations). Objects and rivals use
`race_screen(distance, lateral, &sx, &sy)` for their position and a size class by `k` (small, medium, large sprite).

Editions. `RACE_REDUCED` is defined for `__C64__`, `__APPLE2__` and, from `PortableGameTemplate.ReadSourceFiles`
(`#define RACE_REDUCED 1` prepended to `main.c`), for the Amiga and Macintosh backends: tile road in 13 rows
(`race_shown`/`race_sig` skip rows whose road did not move and cells whose tile did not change), 2 rival and 5 object sprite
slots (stable slot per car or object so a C64 hardware sprite is not converted again every frame), `race_main.c` runs two
`race_tick` calls per picture. The DOS builds and the host test build use the full renderer. The C64 build prepends
`RETRO_C64_MAX_TILES 64` and `SAVE_POOL 8` (BSS has to end below `$8800`). The Apple II is not offered: with the 128 KB
profile's program memory `$4000..$9300` the C code, strings and BSS need about 1.7 KB more even with all static data moved into
LOWBSS.

Data. `race.cmtrack` (`TrackDocument`, PascalCase JSON like all game assets) holds the circuit; `RaceTrackExporter.ToHeader`
wraps `TrackDocument.ToC` and adds the generic aliases `TRK_SEGMENTS`, `TRK_SLICES`, `TRK_ROAD_WIDTH`, `TRK_LAPS`,
`TRK_OBJECTS`, `TRK_CHECKPOINTS`, `TRK_CARS`, `TRK_TYPES` and `trk_length[]`, `trk_curve[]`, `trk_hill[]`, `trk_obj_segment[]`,
`trk_obj_type[]`, `trk_obj_offset[]`, `trk_checkpoints[]`, `trk_car_speed[]`, `trk_car_lane[]`, `trk_car_names[]`,
`trk_obj_types[]` (so the engine does not depend on the track's name), and checks the engine limits (4095 slices, 200
objects, 12 per segment). The result is `src/race_track.h`, generated at project creation and again by the Track editor's
*Export C*. `race.cmdata` has the one-row table `tuning` (`start_time`, `bonus_time`, `top_speed`, `accel`, `drift`,
`podium`, `crashes`) exported to `race_data.h`. Object type names containing `sign` or `board` select the sign and billboard
sprites, other names the palm. The art is `RETRO_ART_RACE` in `retro_art.h` (63 tiles) and `race.cmsprites`.

Tests. `GameTestGames` lists the endings `win`, `timeup`, `place` and `wrecked` (outcomes 1, -1, -2, -3);
`test_dump` prints `outcome`, `lap`, `rank`, `time`, `speed`, `crashes`, `checkpoint`, `score`. The key scripts in
`GameScriptCatalog` were found with an autopilot that steers from the engine's own `race_screen` and are replayed by
`GameHostTests`/`GameTestPanelTests`; **change the engine, the track or `race.cmdata` and the scripts must be searched again**.

#### Orbit Pinball (`orbit-pinball`, `GameProfile.Pinball`)

`pinball_engine.h` is a frame stepper (`pin_tick`) with integer-only physics, files `pinball_gfx.h`, `pinball_main.c`,
`pinball.cmdata`, `pinball.cmsprites` and `pinball.cmsound` (`PinballStarterAssets`, shipped through `GameStarterAssets`).
`GameProfile.Pinball` (Sprites, Tiles, Palette, Data, Sound) is detected by `pinball_engine.h`.

* **Fixed point.** The ball is `long pin_x, pin_y, pin_vx, pin_vy` in 8.8 (1/256 pixel; speeds per frame). Gravity is added once
  per frame; the frame is split into `tuning[0].substeps` steps (`pin_step_ball`), each moving the ball by `v / substeps` and
  calling `pin_collide`. Speeds are clamped to `PIN_MAXV` (11 px/frame); with the ball radius `PIN_R` = 3 and at least 4 sub-steps
  a step never exceeds the radius, so thin walls cannot be tunnelled. All divisions truncate toward zero (the same on every
  compiler), there is no `float`, and `pin_isqrt` is the only root; the same keys on the same frames give the same game.
* **Collision.** `pin_hit_seg` takes a segment in pixels: bounding box test (cheap, 16-bit), projection parameter `t` in 8.8,
  closest point, squared distance against `(R*256)^2` (guarded so it cannot overflow), then push-out along the normal and a
  reflection with restitution (restitution is 0 below a small normal speed so the ball comes to rest). `kick` adds speed along
  the normal (slingshots, bumpers use `pin_hit_bumper` for circles); `surf` is the speed of a moving surface scaled by the
  contact position `t` (flippers swinging up); `oneway` makes the plunger-lane gate stop only a ball that falls onto it.
  Flipper angles are `pin_fl_pos` in quarter steps (0..24); `pin_fdx/pin_fdy` hold the tip offsets of the seven whole angles.
* **Table data.** `pinball.cmdata` tables `rows`, `segs`, `bumpers`, `lanes`, `flippers`, `tuning`, `scores`, `bonus` are exported
  with `DataTableExporters.ToC` to `pinball_data.h` (`PortableGameTemplate.ReadSourceFiles`). `pin_build_map` turns `rows`
  (characters ` .#W|`) into the tile map `pin_map` (24 x 72 bytes) and writes the slingshot, target, lane and bumper tiles from
  their tables; later changes (a lit bumper, a dropped target) write single cells with `pin_set` and set `pin_dirty`, which the
  view answers by redrawing the visible rows through its screen shadow. The tile ids written to the map (`PIN_T_*`) are the
  indices of `art_pinball` in `retro_art.h`; the flipper poses start at `PINA_FLL0_0` (12 tiles each, 3 poses, left then right).
  The `rows` and `segs` shapes were generated together (cells outside the table are solid, rails are marked where a rail
  segment passes), so edit both when a wall moves.
* **Game flow.** `pin_state` is `PIN_WAIT` (ball on the plunger, charging while the key repeats refresh `plunge_hold`),
  `PIN_PLAY`, `PIN_BONUS` (count of the bonus, then the next ball) or `PIN_OVER` (`pin_outcome` +1 at or above
  `tuning.target_score`, -1 below). Ball save, tilt (`pin_nudge`), the skill lane and a ball search for a resting ball are in
  `pin_tick`. Events for sound are the `PIN_SFX_*` codes in `pin_sfx`; `pinball_main.c` maps them to `SFX_*` of the shared sound layer (`pinball.cmsound`, mute key X).
* **Tests.** The endings are `win`, `lose` and `quit` (`test_endings`, `test_ending`, `test_dump`), their scripts are
  `GameScriptCatalog` entries found with a bot that plays the engine headless (the lose script never touches a flipper, the
  quit script ends with `q`; only an explicit `q` sets `pin_quit`, the end of a script does not), `OrbitPinballTests` checks
  the table data, the sound project, the offered platforms and strict `-std=c89 -pedantic` compilation, `GameHostTests` plays
  and checksums a launch.
* **Memory.** About 27 KB of code and tables (the 32-bit arithmetic is costly with cc65) plus the 24 x 72 map: it fits the Mac,
  DOS and Amiga builds and overflows the C64 (`$8800` limit) and the Apple II 128 KB layout, so `PortableGameTemplate.Fits`
  does not offer it on `c64` and `apple2`; CP/M has no graphics backend.

### HCM museum mystery

`PortableGameTemplate.Hcm` and its graphical variant share `hcm_engine.h` (the engine: 12 pages, the minute
clock, the notebook bit set, the attach state machine) and `hcm_main.c` (rendering through a few `hcm_*`
primitives). `hcm_gfx.h` draws the pictures, the side panel and the time bar through `retro_gfx.h`;
`hcm_terminal.h` adds ASCII art to the text builds. The C64 renderer uses a three-pixel-wide font for
multicolour mode. Native C128 80-column builds use the wide screen for a column of ASCII art. The CP/M C128
profile uses ADM-31 console control codes. Define `HCM_ANSI_TERMINAL` in the CP/M backend to use an ANSI terminal.

**Data.** `hcm.cmdata` has the tables `tuning` (one row: 80 minutes and the travel, examine, talk, ask and attach
costs), `media`, `machines` (year, era, specs, ports, a bit mask of the media it accepts), `places`, `cases`
(medium, machine, brief) and `leads` (`scenario`, `topic`, `text`: 16 rows per case). `hcm_rooms.cmscene` has seven
scenes (the rooms), 25 items (the topics) and the hotspots: a `Take` hotspot gives a topic, a `Goto` hotspot is a
door, `Needs` gates a topic and `Use` is `t` (talk, 3 minutes) or `e` (examine, 2 minutes). A case overrides the
generic item text with its `leads` row, which is how one scene serves five cases. `HcmTemplateAssets.Add`
exports `hcm_data.h` (`DataTableExporters.ToC`) and `hcm_rooms.scene.h` (`SceneDocument.ToC`).

**Art pipeline.** `hcm_art.cmsprites` is the master art: 23 pictures of 128 x 72 pixels in one 256-colour palette
(places 0-6, title 7, nine computers 8-16, six media 17-22). It is generated from cached museum photographs by
`tools/HcmArt` (a small WPF tool; `hcm-art-catalog.json` lists the sources, `Core/Assets/PhotoArt.cs` has the
resampling, median cut, error diffusion, ordered dither, multicolour reduction and ASCII shading). Only the master
art and the catalog are committed. `HcmArt.Convert` turns the master into the target's art when a project is
created: VGA keeps all 256 colours (palette in `hcm_palette.h`), the Amiga snaps 32 pens to 12 bits with
Floyd-Steinberg and loads them as the Intuition palette, the C64 reduces to multicolour cells (black plus three
colours per cell), Macintosh, Hercules and CGA ordered-dither to 1 or 2 bits and text builds use ASCII shading.
`hcm_pictures[id]` has width 0 for a picture that an edition does not carry.

**Editions.** The C64 graphics program and its BSS must end below `$8800` (`retro_gfx_open` fails otherwise), so
`HcmTemplateAssets.Compact` keeps `CompactTopics` (12 lead topics), one case and the eight place/title pictures
for it. The graphical Apple II edition does not fit above Hi-Res page 1; `PortableGameTemplate.Fits` offers the text
edition there, and `SourceBuildPlan` frees disk space for it by dropping the ProDOS utilities.

**Tests.** `HcmScripts` builds the `.cmtest` key scripts from the scene and data (`GameTestGenerator.ForGame`
adds one per ending and case: `hcm-win`, `hcm-win-2` ... `hcm-closed-5`). `HostGameTestDriver` runs them with gcc
against `retro_gfx_host.c`, using the `test_endings`, `test_ending` and `test_dump` hooks of the engine.

`GameProfile.MuseumMystery` enables Scenes, Data, Sprites, Palette and Sound, and no Rules or Tiles editor
(`EditorLayoutTests.AnHcmWorkspaceShowsOnlyInvestigationEditorsOnEveryPlatform`). See the
[HCM manual](games/types/adventure/investigation/hcm.md) and the
[sources note](games/types/adventure/investigation/SOURCES.md).

### Party RPG, grid tactics, fighting and stealth

The four engines sit beside their respective main files under `Platforms/Source/Games`. Their shared loop polls
the portable input module, updates the game, presents changed frames and routes sound events. RPG, tactics and
stealth share `expedition_grid.h`. RPG and tactics can build against `retro_game.h` for text. Mutable game state is
statically allocated and the RPG and fighter use the same masked 16-bit LCG for enemy targeting and CPU choices.

`WorkshopGameAssets` builds starter documents using existing models and exports C89 tables from those documents.
Platform source generation and `GameTestGames.ProjectSources` read saved assets before building. Tiles are packed to
cell bytes and 8?8 logical colour pixels. Palette entries are matched to the portable palette at generation time.
Config exports through `ConfigExporters`, dialogue through `SceneDocument.ToC` and fighter boxes through
`AnimationExporters`. The stealth exporter converts Entities waypoints to tile coordinates and the authored cone
angle to a fixed-point slope. Generated tables carry the `LicenseHeader` and the pack is checked against the target's
static asset budget.

| Engine | Data and state | Decisions |
|---|---|---|
| `bellroot_engine.h` | Party, enemies, XP thresholds and shop rows. A quest stage gates transitions from village to moor to cistern. | Speed determines attack order. The LCG picks living party targets. |
| `floodplain_engine.h` | Classes, deployments and scenario objectives. An 8?8 starter map can grow to 16?12. | Breadth-first movement respects walls and occupied cells. The CPU scores legal destinations by cover, distance, damage and knockout opportunities, with row-major tie order. |
| `kiln_circuit_engine.h` | Move rows select animation states. The frame determines active boxes and attack data. | Mirrored rectangles are intersected before resolving either fighter's hit. CPU cadence and block odds come from the difficulty table. |
| `glass_archive_engine.h` | Floor rows set starting positions, route masks, noise and alarm duration. | Guards step toward waypoints or react to noise and visible players. An integer cone test and Bresenham ray determine visibility. |

Each game registers its original score and cues in `GameSoundLibrary`. `WorkshopGameAssets` regenerates
`game_sound.h` via `GameSoundExporter` when the score is saved and the game is built. `expedition_loop.h` starts the
loop and dispatches victory, defeat and quit jingles. Engines trigger gameplay cues at the state change. Because
`retro_input.c` reads keys in another translation unit, the shared loop passes the key to `retro_sound_key()`.
Kiln Circuit reserves V for mute and uses M for match mode. The game test build compiles the sound calls to no-ops.
The Tests pane plays `.cmtest` scripts through ordinary input and checks engine state and the ending ID.

### Game test scripts and the Tests pane

Namespace `ClassicMacIde.Core.Testing`; the UI is `GameTestPane` (a self-contained `UserControl` built in code) hosted by
`MainWindow.GameTests.cs` (`InitializeGameTests`, `ApplyGameTests`, one hook each in `ApplyPlatformEditors` and the
constructor). `EditorIds.Tests` / `EditorLayout.Tests` register the pane: every platform is capable, games show it by
default (`EditorLayouts.Defaults` appends it to the profile's editors), applications never do; tests are in
`EditorLayoutTests` and `GameTestPanelTests`. Scripts live in `assets/tests` (`GameWorkspace.TestsFolder`, extension `.cmtest`).

**Script format** (`GameTestScript`, version 1, JSON with string enums): `Name`, `Game` (a portable engine id, or
`rules:<kind>` / `scene:<name>` for asset-derived scripts), `Ending { Id, Name, Kind }` with `Kind` one of `Win`, `Lose`,
`Draw`, `Timeout`, `Branch`, `Description`, `Source`, `MaxFrames`, `Steps` and `Assertions`. A step is `Key` (`Keys`, one frame
per character), `Wait` (`Frames`), `Joystick` (`Direction`, `Fire`), `Mouse` (`X`, `Y`, `Button`) or `Repeat` (`Count`,
nested `Steps`). An assertion is `State` (`Name`, `Op`, `Value`), `Ending` (`Value` = ending id, `none` while running) or `Text`
(substring of a screen row), checked after `After` top-level steps (-1 = at the end), which is how a failure names its step.

**Engine hooks.** Every portable engine exposes the same three things, compiled only with `-DRETRO_TEST_HOOKS=1` so no real
target build changes: `test_endings[]` (the ending ids), `test_ending()` (index of the ending reached, -1 while running) and
`test_dump()` (the observable state as `key=value` lines). They sit at the end of `<engine>_engine.h` (Breakwater Ledger:
`harbor_main.c`, where the company lives). `GameTestGames` lists the endings per game and a test checks the list against the
C tables; a new engine must add its hooks, a `GameTestGames` entry and scripts. The host backend also records the text
drawn by `retro_gfx_text` (`retro_gfx_host_text(row)`) for text assertions.

**Metro Planner simulation model.** `metro_engine.h` holds the whole model with integer arithmetic and an LCG (`*25173+13849`). `tick_month` order: `refresh_net` (power flood fill limited by `plants * power_cap`, road access), `update_maps` (pollution, land value), `compute_demand`, `grow`, `burn_step`, `disaster`, `finance`, `judge`. Rule values come from `metro.cmdata` through `DataTableExporters.ToC` into `metro_data.h` (`tools`, `tuning`, `scenarios`, `terrain`); art is `metro.cmsprites` exported to `metro_art.h` and the sound sheet `metro.cmsound` to `metro_snd.h`. Audio goes through the shared sound layer (`game_sound.h` from `metro.cmsound`, `metro_main.c` maps `EV_*` and the endings to `SFX_*`). Sources: `MetroTemplateAssets.cs`, `MetroScripts.cs`. The template is excluded from C64 and Apple II by `PortableGameTemplate.Fits` (memory) and reuses the Management profile (`metro.cmdata` marker).

**Generators** (`GameTestGenerator`): `ForGame`/`ForTemplate`/`ForProject` give one script per ending. Depot Shift's win
script comes from `DepotLevelPack.Solutions` (breadth-first with parent links); the other engines use known play-throughs in
`GameScriptCatalog` (compact `GameKeyScript` text), found by beam search over the engines' own state with the hooks. They
depend on the tuning data, so a changed table can make one fail, which is the point of the tests. `FromRulesPack` uses
`RulesSolutions` (Sokoban and sliding tiles, with moves rather than counts); `FromScenes` walks the (scene, inventory) graph
and emits the clicks to each scene without an exit.

**Level data.** The screens, waves, canyons, crypt floors and mazes of the real-time games are data, not code: tables of the
game's `.cmdata` (`ledge.screens`, `arcade.waves`, `canyon.terrain`/`spawns`, `crypt.rooms`, `depot.levels`) or `.cmlevel`
files (`maze`, `maze2`, `maze3`). `LevelContentTests` checks without a C compiler that they can be completed. When levels are
added, the `win` play-through of `GameScriptCatalog` must be extended: replay the old keys on the engine and search on from
there.

**Runner.** `GameTestRunner.Run/RunAll` evaluates a script through an `IGameTestDriver` (`CanRun`, `Play(script, stepCount)` returning
a `GameTestSnapshot` of state, ending and screen text). `HostGameTestDriver` writes the project's C sources (or the bundled
template when the project is a text variant or predates the hooks), adds `retro_gfx_host.c`, builds with gcc and a generated
driver that runs `main()` with the script (a file of host keys, `.` = idle frame) and prints the dump. A joystick step becomes
`a d w s` plus space for fire; mouse steps are refused (SKIP). **An emulator driver** has to boot the game's disk or
image in the runner, inject keys, joystick or mouse events frame by frame through the emulator's own input path (for example
the MAME Lua/`-autoboot` keyboard hooks, WinUAE/VICE key events or the Mini vMac mailbox), stop after the last step and read
the same state back, either from the memory of `test_dump` data (addresses from the map file) or over the serial agent;
`CanRun` then also accepts mouse steps. Nothing else in the pane changes.

### Level and shared art assets

`.cmlevel` is UTF-8 JSON with `version: 1` and camel-case properties. `name` and `arrayName` are C identifiers.
`width` and `height` range from 1 to 256 with at most 65,535 cells. `tileWidth` and `tileHeight` range from 1 to 64.
Each tile definition stores a unique C byte value, an art index (`-1` for no thumbnail), and wall and collectible flags.
The background `cells`, optional `foreground`, and optional `collision` arrays are base64-encoded row-major bytes.
They each contain width ? height bytes when present. Foreground byte 255 is empty. Collision bits 0?3
represent solid, ladder, hazard and door. Objects have a kind, cell coordinates, start flags, an optional export byte
and optional string properties. Level names, list order, tile dataset and music are stored in the document.

`LevelExporters` reads literal C string rows and flat or nested byte arrays. It exports C89 static tables with the
`/* cms-level: name */` marker and width/height macros. Object symbols overlay the base C values for engines that
store starts in the map. Separate optional layer tables carry foreground, collision and object coordinates. The
budget includes cell bytes, string terminators, target-width row pointers and five bytes per exported object. Validation
can check player-to-collectible reachability using a four-neighbour traversal with the tile and collision walls.
The editable JSON is the full-fidelity representation for layer metadata and object properties.

`LevelProjectAssets` refreshes generated headers for Mac, DOS, portable targets and the host game-test sources.
Cellar Chase reads `maze_rows` from `maze_level.h` and draws templates from `maze_art.h`, preserving the engine's
existing map and art slots. The workspace asset is `assets/levels/maze.cmlevel` and the art comes from
`assets/sprites/maze.cmsprites`. Other games keep their existing engine contracts.

The shared art dataset keeps tiles as sprite frames and optionally adds a `tile` record with a display name, group
and flags. Sprite names remain stable keys for engine exports and animation references. Older datasets infer a tile
set from frames of common dimensions and colour count. The editor remaps the art indices in loaded levels on tile
reorder or removal. Legacy expedition maps continue to keep their engine-specific map and tile IDs in `*.tiles.json`.
Project save writes changed documents and refreshes the generated headers used by the workspace. The recovery timer
copies modified assets into the project's ignored `build/asset-recovery` folder.

### Rules, Scene, Track and Charset editors

Each has a Core model with versioned JSON, validation and C export (`Core/Assets`), and a tab built in code in its own
`MainWindow.<Name>.cs`; `ApplyGameEditorTabs` (`MainWindow.GameAssets.cs`) is the single visibility hook and
`InitializeGameEditors` the single init. Shared helpers (`GameButton`, `GameAssetPath`, `OpenGameAsset`) are in
`MainWindow.GameAssets.cs`; the canvases are in `GameEditorControls.cs`. Files save through `GameWorkspace.EnsureAssetPath`,
which creates the asset kind's folder on demand in a scaffolded workspace.

| Editor | Model | File | Folder | Check |
|---|---|---|---|---|
| Rules | `RulesPack`, `RulesChecker` | `.cmrules` | `assets/rules` | breadth-first solvers for Sokoban (bitboards) and sliding tiles (with a parity test); board and card packs validate only |
| Scene | `SceneDocument` | `.cmscene` | `assets/scenes` | `Playthrough()` searches (scene, inventory) states: unreachable rooms, unobtainable items, dead hotspots |
| Track | `TrackDocument` | `.cmtrack` | `assets/tracks` | `Project()` gives the scanline road (segment-based pseudo-3D: depth falls off as 1/y, curves accumulate sideways offset) |
| Charset | `CharsetDocument` | `.cmchars` | `assets/charsets` | `ToBinary()` adapts bit order (Apple II hi-res: leftmost pixel in bit 0, 7 pixels) |

The designs use open concepts only (Sokoban rules, the 15-puzzle parity rule, point-and-click hotspot/inventory graphs,
the public pseudo-3D road technique, character-cell bitmaps); no third-party code is included. Tests are in
`GameEditorsTests` and `EditorLayoutTests`.

### Mesh, Generator and Config assets

The three editors use UTF-8 version 1 JSON with lower camel case property names. Project workspaces store them under
`assets/meshes`, `assets/generators` and `assets/config`. `GameProfile.Detect` adds editors for matching assets
while retaining the project's existing profile. The Config defaults are Arcade, Sports and Board. The Mesh default is
Vector and the Generator default is Roguelike. The dock placement table assigns inspectors to the right, and Parts and
Steps to the left. F1 opens the corresponding user manual section.

New workspaces use `src/` on all targets. The DOS build, native form preview and Project tree also recognise previously
created DOS workspaces whose sources are under `generated/`.

**Project templates.** `ProjectPackage` writes `.cmspkg` ZIP archives with one `project.cmideproj` entry, workspace files
from `src/`, legacy `generated/`, `include/`, `assets/`, and `docs/`, and selected root metadata such as `flow.graph.json`.
Import checks archive entry paths, extracts into a temporary sibling directory, validates the project with its platform
registry, and regenerates the sources before publishing the new folder. The IDE opens it through the ordinary project
loader. The File menu opens `Templates/` beside the per-user settings by default.

- **Mesh** stores signed coordinates, unordered edges, outward-wound faces, poses in 256ths of a turn and a camera.
  Scene instances reference the name of a mesh in the project. Nonplanarity is reported as a warning. `MeshProjection`
  and `retro_mesh.c` rotate Y, X, Z using the same 8.8 sine table and floor rounding. Projection and clipping truncate
  toward zero. `retro_mesh_set_camera`, `retro_mesh_project` and `retro_mesh_draw` accept the exported
  `RetroMesh` and camera tables. Flat mode fills stable depth-sorted front faces with horizontal spans. Reduced 6502
  builds use 64 vertex slots and wireframe drawing. Define `RETRO_MESH_RECIP_TABLE` for exact table-assisted division.
- **Generator** stores five rule families and ordered operations. Dungeon supports rooms, corridors and BSP. Cave supports
  cellular automata and corridors. Maze supports depth-first or randomized frontier growth. Terrain uses integer
  octaves, and Life uses B/S masks. Each family accepts scatter and objects. Runtime recipes encode an opcode and six
  parameter bytes. `retro_gen_seed` selects the stream and `retro_gen_run` fills caller-owned row-major tiles and
  objects. Generation uses the 16-bit LCG `s = (25173*s + 13849) mod 65536`. Region marking, maze parents and cellular
  updates use temporary high bits in the tile buffer. Flood fill uses a 256-byte queue and completes wide frontiers
  with tile marks. BSP uses a depth-six recursion stack and terrain uses four 16-bit salts. No operation allocates a second grid. After retries,
  return value -1 indicates a failed seed. `retro_gen_last_seed` and `retro_gen_object_count` describe the last output.
  Reduced runtime recipes on Apple II and CP/M support rooms, corridors, maze, scatter and objects up to 40 × 24.
  The map exporter uses the Tiles editor's `TileMap` format with 16-bit little-endian tile indices.
- **Config** stores players, action IDs, physical bindings, typed settings and serial metadata. `retro_input_init`
  installs the binding table. Call `retro_input_poll` once per frame to cache the action masks returned by
  `retro_input_actions(player)`. Polling keeps raw cursor events distinct from WASD for configurable input.
  `retro_options_run` edits the live values. `retro_options_load` and `retro_options_save` use a binary record with
  ASCII `CFG1`, one payload-length byte, little-endian 16-bit settings values and an 8-bit sum of the preceding bytes.
  Invalid files restore defaults. Settings files use the guest C library. Split and link describe the selected mode
  for the game engine. The Config runtime handles local input and options, while the game supplies viewport and serial
  transport logic.

Each exporter returns a C89 header and source. Runtime files are embedded under `Platforms/Source/Games`. Export writes
them alongside generated tables in `src/`, and the build includes those modules. Each generated source carries the
`LicenseHeader` notice. The validation status lists static table size against the target limit. Mesh budgets include
the shared sine table once. The sample projects ship their editable assets and one `.cmtest` for each ending.

The Core tests compile these exporters under strict host C89, compare the managed and C mesh pipeline at 200 poses,
compare seven generator recipes at 100 seeds each using FNV-1a fixtures, and test reachability across 1,000 seeds.
The Config test covers input masks and options-file corruption. `--smoke-test` opens all three shipped assets, and
`CLASSICSTUDIO_SMOKE_ASSET_SHOTS` saves their IDE screenshots to the chosen folder.

## DOS extended PC package (PicoMEM and EMS)

`platforms/dos/runtime/extended/` is an optional C library for DOS projects, original code under GPLv3. `xpc.h` is the
public API; `xpc_card.c` (detection, command channel, device services), `xpc_ems.c` (LIM EMS through INT 67h) and
`xpc_hw.c` (the only code touching ports, interrupts and far memory, behind `xpc_hw.h`) implement it. Core embeds the
files (`ClassicMacIde.Extended.*`); `DosExtendedPackage` copies them into `<project>/extended/`, and `MainWindow.ExtendedPc.cs`
is the **Run** menu toggle. The presence of `extended/xpc.h` is the whole opt-in state: there is no project-file field.
`build.bat` then adds `-dXPC_ENABLED -i=<project>\extended`, compiles every `.c` in the folder and links the objects in all
of its build paths. `ProjectPackage` includes the folder. The native preview links `platforms/dos/preview/xpc_hw_none.c`
(no card, no driver) in place of `xpc_hw.c`.

The card interface, as read from the PicoMEM firmware:

| Item | Detail |
|---|---|
| Detection | INT 13h `AH=60h AL=00h DX=1234h` answers `DX=AA55h`, `AX`=port, `BX`=BIOS segment, `CX`=IRQ and device bits; without the BIOS the test port (base+3, counts up on each read) is probed at 2A0h |
| Ports | base+0 command (write) and status (read: 0 ready, 1 busy, 2 error, 3 unknown), base+1/+2 data low and high |
| BIOS functions | 1: EMS port and page frame; 3: board, firmware revision, offset of the command parameter block |
| Shared memory | BIOS segment, offset 4000h; command answers in the parameter block, the clock buffer at offset 5F00h |

To add a command: add its `XPC_CMD_` number and a wrapper in `xpc_card.c`, answer it in the simulation in
`tests/dos-extended/xpc_sim_test.c` and add checks there. A new source file also goes into
`DosExtendedPackage.FileNames` (a test compares the list with the folder). `DosExtendedPackageTests` compiles the simulation
with Open Watcom and runs it on the host, compiles the DOS check program and builds projects through `build.bat`.
`tests/dos-extended/xpc_dos_check.c` is the program to run in an emulator with EMS or on real hardware.

## Rule: 1-bit screens use native, dedicated graphics

Repository rule 6: editions for the Hercules card (720 x 348) and for 1-bit Macintoshes (512 x 342: Plus, SE, Classic) must not run
through the portable 256 x 192 logical canvas that the colour backends share (`retro_gfx.h` scales and dithers it). They run full
screen in the native mode (the Hercules graphics page; a full-screen 1-bit Macintosh window) with art drawn for that resolution:
1-bit tiles, sprites and HUD that are pixeled by hand (or generated by an exporter that draws 1-bit shapes), not a dithered or
scaled copy of the colour art. The editable assets keep a 1-bit variant next to the colour one so the editors can change it.
Layout (map columns and rows, panel, text) follows the larger native screen. Never use a CGA mode for Hercules.

## Music and voice budget

The Music designer and the exporters share one description of what the sound hardware of a platform offers and how a tune and
the sound effects share it. It lives in `src/ClassicMacIde.Core/Sound/VoiceBudget.cs`.

**Voices per platform.** `VoiceBudgets.For(chipId, sidCount)` returns a `VoiceBudget`: the voices of the chip, the role of each
(`Music`, `Effect` reserved for sound effects, or `Shared`: a music track that an effect may take over) and a default level.
Values marked *verify* were taken from the vendor documentation or the chip data sheets and not measured on hardware.

| Platform / chip | Voices | Music | Stealable | Effects | Notes |
|---|---|---|---|---|---|
| Commodore 64, one SID (6581/8580) | 3 | 2 | 1 | 0 | The third voice carries the least important track; an effect takes it for its length. No per-voice volume: the level is the sustain. |
| Commodore 64 Ultimate, 2 SIDs | 6 | 4 | 1 | 1 | SID 1 and the first voice of SID 2 play the tune; the last voice is for effects. |
| Commodore 64 Ultimate, 4 SIDs | 12 | 9 | 0 | 3 | SID 4 is for effects (verify on hardware). |
| Commodore 64 Ultimate, 8 SIDs | 24 | 18 | 0 | 6 | SIDs 7 and 8 are for effects; 8 independent filters (verify on hardware). |
| Amiga Paula | 4 | 3 | 0 | 1 | Channel 4 plays effects; channels pair left/right. |
| MS-DOS PC speaker | 1 | 0 | 1 | 0 | One 1-bit voice: an effect interrupts the tune. |
| MS-DOS AdLib (OPL2) | 9 | 7 | 0 | 2 | Two-operator FM voices. |
| MS-DOS Sound Blaster Pro 2/16 (OPL3) | 18 | 15 | 0 | 3 | Two-operator voices; the second register bank. |
| MS-DOS Gravis UltraSound | 14 active | 11 | 0 | 3 | 14 voices at 44.1 kHz, up to 32 at lower rates (verify). |
| General MIDI | 16 channels | 13 | 0 | 3 | |
| Apple II speaker | 1 | 0 | 1 | 0 | 1-bit, the CPU is busy while it sounds. |
| Apple II Mockingboard (2 x AY-3-8910) | 6 | 4 | 1 | 1 | |
| Macintosh Sound Manager | 4 | 3 | 0 | 1 | Software mixed (the preview mixes four channels; verify the channel count on a real Mac). |

**Levels and headroom.** `MixBalance.WithDefaultLevels` gives the music (and stealable) voices together `1 - headroom`
of full scale (75 percent when the chip has effect voices) and the effect voices the rest, so the sum of all default levels is
exactly 1: every voice at full volume together never exceeds full scale (a unit test per chip renders full polyphony and
checks for clipping). A track's level is its voice's default level times the mixer fader (0-15). The chip synths
use `ChannelTick.Gain` (the level relative to the loudest voice): SID voices scale their amplitude (the exporters scale the
sustain nibble, the SID having no volume per voice), OPL and AY scale the output level, Paula the volume. Several SIDs add as
uncorrelated signals (each divided by the square root of the SID count), and the preview ends in a soft limiter
(`SoundChipRenderer.SoftLimit`) that never reaches full scale, so no combination clicks by hard clipping.

**Allocation and stealing.** `VoiceAssignment.Resolve` maps track *n* to the *n*th tune voice (music voices, then stealable
ones), further tracks to the effect-reserved voices (marked *FX*: the tune exports leave them silent), and an explicit
`SoundProject.TrackSids` entry to the next free voice of that SID. At run time `VoiceAllocator` (mirrored by the C sound layer,
below) follows these rules: an effect takes a free reserved voice, then a free stealable voice; when none is free it replaces
the busy effect of the lowest priority (the oldest on a tie) if its own priority is at least as high, otherwise it is dropped.
Music-only voices are never stolen. A voice that changes hands is released for `StealGapFrames` (1) frame before the new note,
so the change does not click, and the stolen track sounds again from its next note.

**File format (`.cmsound`, version 3).** Version 3 adds `SidCount` (1, 2, 4 or 8), `TrackSids` (explicit SID per track, -1 or missing
is automatic), `ReserveEffectVoices` (the song follows its chip's voice budget) and allows up to 32 tracks (`ChannelCount`). A
song that uses none of this is still written as version 2, so older programs open it, and version 1 and 2 files load unchanged
(`SidCount` 1, no reserved voices: every track is a plain music track, exactly as before).

**`MusicArranger`** adds supporting tracks around track 1 (bass, broken chord, echo, percussion, held chord tones and further
layers, up to 18 tracks) derived from the lead's own scale and chord tones: original to the tune and in its key.

**Players and exports.**
- *Games* (`retro_sound.h`, `retro_gfx.h`): the classic one- and two-voice layers are unchanged. A game that carries
  `RETRO_SOUND_MULTI` (set by `game_sound.h`, which the Music designer's Game sound export writes when the song reserves effect
  voices and has several tracks) plays one tune track per voice with reserved effect voices and priorities
  (`snd_sfx_pri[]`), on the Commodore 64 (3 SID voices, or `RETRO_C64_SIDS` SIDs on the Commodore 64 Ultimate) and the Amiga (4
  channels). The platform backend (`retro_gfx_c64.c`, `retro_gfx_amiga.c`) must agree: `PortableGameTemplate` and the Music
  designer's export put `#define RETRO_SOUND_MULTI 1` and `#define RETRO_C64_SIDS n` at the top of it
  (`GameSoundExporter.BackendPrefix` / `ApplyBackendPrefix`). Which games get it is `GameSoundLibrary.FullEdition`.
- *Tracker players* (SidPlayer export): one SID keeps the original small `c64sid.s`; several SIDs use `c64sidn.s`, which
  writes every voice through address tables (`voicelo/voicehi`, `sidlo/sidhi`) generated from `SidLayout` and has a master
  volume and filter routing per SID. The `.sid` file is a version 3 PSID for two SIDs (second SID address `$42`) and is not
  written for more than three SIDs (PSID cannot name them); the `.prg` always is.
- *OPL stream and MOD export* skip tracks that sit on effect-reserved voices.

**Multi-SID address layout** (`SidLayout`), from the Ultimate documentation page "Setting up 4 and 8 UltiSIDs": UltiSID 1 at
`$D400`, UltiSID 2 at `$D420`; the range split on A6 gives `$D400 $D420 $D440 $D460` (4 SIDs); the split on A7 and A8 with auto
address mirroring off gives `$D400 $D420 $D480 $D4A0 $D500 $D520 $D580 $D5A0` (8 SIDs, 24 voices, 8 filters). The Ultimate's
audio mixer lists UltiSID 1 and 2 (volume off, -42 to +6 dB, pan Left 5 to Right 5; defaults 0 dB, centre); whether UltiSID 3 to 8
appear there is **verify on hardware**. In VICE the layout is `-sidextra n -sid2address 0xd420 ...` (the test uses the same
addresses).

**Tests.** `VoiceBudgetTests` (budgets, levels, assignment, allocation and steals, no clipping at full polyphony for SID 1/2/4/8,
Paula, OPL2/3, AY, Mac; format round trip and old files), `MultiSidPlayerTests` (the exported players run on a small 6502 core
in the test project, `Mos6502.cs`, which records every write to `$D400-$D7FF`: each voice of 1, 2, 4 and 8 SIDs writes its notes,
envelope and gate at the address of the layout; and VICE with `-sidextra`), `GameSoundTests` (the C sequencer with two SIDs: tracks per voice,
effects on reserved voices, a gap frame before a steal, priority replacement), `GfxBackend6502Tests` (cc65 compiles the backend for
1, 2, 4 and 8 SIDs without warnings).

## Word processor examples (portable core and platform interfaces)

`Platforms/Source/Apps/WordProcessorTemplate.cs` registers the `word-processor` (and DOS `word-processor-text`) desktop
templates for every platform (`For`, `Describe`, `Create`, `CreateWorkspace`). `MacRetroPlatform`, `DosRetroPlatform`
and `SourceRetroPlatform` call it with one line each. The C sources are embedded resources
(`ClassicMacIde.Apps.<file>`, see `ClassicMacIde.Core.csproj`):

| File | Role |
|---|---|
| `wp_core.c/.h` | portable C89 core: `wp_doc`, insert/delete, selection, row layout (`wp_next_line`, `wp_row_of`), movement, `wp_find`, `wp_replace_all`, styles, `wp_serialize/deserialize/load/save`, `wp_welcome`. `WP_NO_STDIO` removes the file functions. Format: text, `0x01` then `'@'+style` (bold 1, italic 2, underline 4), `0x02` then `'0'+align`; CR is ignored on load |
| `wp_mac.c/.r` | Retro68 application (TextEdit with `TEStyleNew`, QuickDraw toolbar, Standard File). `MacProjectSourceWriter` detects `wp_mac.c` as a standalone backend and writes `add_application(... CREATOR "MWPR" ...)` |
| `wp_dos_events.c` | LVGL `user_events.c` for the DOS form; `platforms/dos/runtime/gui.c` has a key ring (`gui_read_key`, `gui_set_escape_exits`) and `build.bat` compiles `user_sources.txt` entries (also from `generated`) |
| `wp_dos_text.c` | text-mode build, `build.bat` branch `:BuildTextProgram` when `generated\wp_dos_text.c` exists |
| `wp_amiga.c` | LVGL application; the generated `form.c` calls the optional weak hook `form_ready()` after `form_create`. Uses `lv_snprintf` because libnix `printf` needs `mathieeedoubbas.library` |
| `wp_c64_events.c` | petwin `user_events.c`; re-initialises petwin with the lower-case charset (resets `pwf_desktop.shown`). cc65 translates character literals to PETSCII, so the document holds ASCII and only numeric codes are used for conversion. File names go to `fopen` bare: cc65 adds drive, type and mode and replaces an existing file, and a `@0:` prefix would become part of the name |
| `wp_apple2_main.c` | `apple2enh` 80-column MouseText UI. `SourceBuildPlan` selects the cc65 `apple2enh` target when a source includes `<apple2enh.h>` and deletes the template utilities to make room on the ProDOS disk |
| `wp_cpm_main.c` | terminal abstraction (ANSI, `WP_TERM_ADM31` for the C128 console); `-DWP_HOST` builds it for a host terminal |

Tests (`tests/ClassicMacIde.Core.Tests/Apps`): `wp_core_test.c` (55 checks, strict C89 with gcc), template and workspace
tests, `ToolbarLabelsFitTheirButtons` (label width from the platform font against the generated button width, and no
overlap or leaving the screen), and compile tests per toolchain that skip when it is missing (`SourcePlatformWorkspacesCompileWithTheirToolchain`,
`MacWorkspaceCompilesWithRetro68`, `DosWorkspaceCompilesWithOpenWatcom`, `DosTextModeWorkspaceCompilesWithOpenWatcom`).
`LiveAppBuildTests` (with `CMS_LIVE_APPS=<platform>:<profile>`, `CMS_REPO_ROOT`, `CMS_LIVE_OUT`) builds the workspaces
through `SourceBuildPlan` and writes `launch.txt` for a manual run.

## Table games (board, cards, casino)

`Flip Fields`, `Twenty-One Table` and `Lucky Reels` live in `Platforms/Source/Games` (`flip_*`, `twentyone_*`, `reels_*`,
registered in `PortableGameTemplate.TableGames`). Shared helpers: `table_ui.h` is a 32 x 24 (graphics) or 40 x 16 (text)
line layer with a per-row hash cache so unchanged lines are not redrawn (important on the 6502 machines), and `table_rng.h`
is a 32-bit LCG masked to `0xFFFFFFFF` so it behaves the same on 32- and 64-bit `long`. The seed is the number of idle
frames on the title screen plus the rules `seed`; tests fix it by sending a scripted key sequence.

- Flip Fields reads `flip.cmrules` (a `RulesKind.Board` pack): `RulesPack.ToC` writes `flip_rules.h` (board, start
  positions, tuning). The AI is a negamax with alpha-beta over a static weight table, integer-only, depth capped at 2 when
  `__CC65__`, `__Z80`, `__SDCC` or `__Z88DK` is defined. Easy is a greedy flip count.
- Twenty-One Table reads `twentyone.cmrules` (`RulesKind.Cards`, 52-card deck) via `twentyone_rules.h`.
- Lucky Reels reads `reels.cmdata` via `DataTableExporters.ToC` into `reels_data.h` (tables `symbols`, `strips`, `pays`,
  `tuning`); `TableGamesTests` checks the return to player stays within 85 to 98 percent. It uses the Management editor
  profile (no Rules tab); Flip Fields and Twenty-One use the `board-cards` profile.
- Test hooks (`RETRO_TEST_HOOKS`): each engine defines `test_endings[]`, `test_ending()` and `test_dump()`; the catalog entries in
  `GameTestGames` and the recorded scripts in `GameScriptCatalog` must match them (`TheEndingTableOfEveryEngineMatchesTheCatalog`).
- The graphics tiles must use at most two colours per 8 x 8 cell (C64 bitmap and CGA); `flip_art.h`, `cards_art.h` and
  `reels_art.h` are generated and checked against the `.cmsprites` files by `TableGameArtTests` (`UPDATE_GAME_ART=1` regenerates).

## Licence headers

`LicenseHeader` (Core) is the one place that knows the notice text. `LicenseHeader.Apply(fileName, content)` puts a comment
header on top of a source file in the syntax of its extension (`/* */` for `.c .h .cpp .r`, `;` for `.s .asm .inc`, `#` for
`CMakeLists.txt .cmake .mk`); data and JSON assets (`.cmdata`, `.cmsprites`, ...) are left alone. It keeps a leading BOM and
a `#!` line first, follows the file's line endings and does nothing when the marker text is already near the top, so it is
idempotent. It is applied at the funnels, so a new template cannot forget it: the `MacTemplateOutput` constructor (every
platform's `CreateProject`, including the portable game sources and their generated data headers),
`MacProjectSourceWriter.WriteIfChanged` and `EnsureUserSourceFiles` (all generated form code, runtimes, CMake files, which
stay unchanged on rewrite), and the platform writers of `user_events.c` and `main.c`. `GameWorkspace.Scaffold`,
`MacProjectTemplates.WriteProject` and `ExampleGames.Create` write `LICENSE-NOTICE.md` (`LicenseHeader.WriteNotice`); each
tutorial sample folder and `tutorial/games` carry one, and the sample sources carry the header in the repository. Tests
(`LicenseHeaderTests`) check every platform's template sources, the regeneration idempotency, the tutorial samples and the
scaffold.

## Docking workspace (AvalonDock)

The main window hosts a `Dirkster.AvalonDock` `DockingManager` (`DockHost`; Ms-PL, see THIRD-PARTY-NOTICES.md) with the
VS2013 light/dark theme following the IDE theme.

Core (`Platforms/DockLayout.cs`, tested in `DockLayoutTests`/`EditorLayoutTests`):

- `PanelGroup` (Source, Design, Art, World, Behaviour) and `EditorPanels.GroupOf(editorId)` map every editor to a panel;
  `PaneOf` returns the one document pane every group docks into (the group only fixes the tab order).
- `PanelPlacement` (`Platforms/PanelPlacement.cs`) is the placement rule. Each tool pane is a `PaneInfo` with a
  `PaneRole` (Navigator = tall list/tree -> left, Properties -> right, Log = wide short -> bottom), a preferred width and
  height (the zone size) and a `DockZone`; editors are always `DockZone.Centre`. `Relevant(editorId, paneId)` says
  whether a pane belongs to the front editor (`AlwaysVisible`: Project, Output; Components and Inspector: the widget
  designer; Instruments, Music inspector and Mixer: Sound). The sizes follow the reference IDE (left 230, right 300,
  bottom about 200). `CentreShare(width, panes)` keeps the centre >= 55% at 1280 and 1920 px. The Window menu stays driven by
  `IdeWindows`; tests assert each pane is relevant to some editor (or always visible) and listed by `IdeWindows.For`.
- `DockLayouts.LayoutVersion` (2) is stamped into every saved `DockLayoutFile`; a file with a lower `Version`
  (`IsCurrent` false) is ignored and the default plan is used. Bump it when the default arrangement changes
  incompatibly.
- `DockIds` names the code document and the tool panes (Project, Components, Inspector, Output; `Tests` is reserved).
- `DockLayouts.DefaultPlan(kind, EditorLayout)` returns the default `DockPlan`: tool panes (zone side, zone size from
  `PanelPlacement`, visible) and one document pane with all ordered editors. Only editors the `EditorLayout` shows are in the plan, so panels obey
  `EditorLayouts`.
- `DockLayoutFile`/`DockLayoutStore` (named layouts, `<settings>/layouts/*.cmlayout`, JSON wrapper around the docking
  library's layout XML) and `ProjectDockLayout` (`docking.cmlayout` beside `editors.cmprefs`).

App:

- `DockWorkspace` adapts the old tab API: editor code still creates `TabItem`s and sets their `Visibility`; adding one
  to `WorkspaceTabs.Items` turns it into a `LayoutDocument` (the tab keeps title and visibility, the dock owns the
  content). `SelectedItem`/`SelectedIndex`/`SelectionChanged` keep working. Tool panes are registered with
  `RegisterTool(id, title, element)`. `Reset(plan)`, `Serialize()`, `Deserialize(xml)`, `Fingerprint(xml)` (layout without
  generated pane ids, used to detect user changes) and `SetToolVisible` are the commands.
- `MainWindow.Dock.cs` builds the shell (`InitializeDock`), runs `ApplyDockLayout()` at the end of
  `ApplyPlatformEditors()` (a new project, platform or game profile loads the remembered or default layout; otherwise
  documents are only synchronised with the editor layout), applies `DockWorkspace.ApplyRelevance(frontEditor)` on every selection change (hides irrelevant side panes without
  losing their place; panes opened by hand via `SetToolVisible(..., byUser: true)` stay, closed ones stay closed, floating
  ones are untouched), saves
  the remembered layout on project switch and on exit (only when it differs from the default), and implements
  Window > Layout. `SelfTestDockLayout` is part of the smoke test.
- The XAML keeps the pane controls in a collapsed `DockStaging` grid; `InitializeDock` moves them into the dock.
- Screenshots and tests: `CLASSICSTUDIO_SMOKE_SHOT=<png>`, `CLASSICSTUDIO_SMOKE_TAB=<editor title>` and
  `CLASSICSTUDIO_SMOKE_THEME=<theme id>` with `ClassicStudio.exe --smoke-test <project>` save a screenshot of a
  given editor and theme.

To add an editor: give it a `PanelGroup` in `EditorPanels.GroupOf` and `Editors`, create its `TabItem` (header listed in
`DockWorkspace.TabIds`) and add it to `WorkspaceTabs.Items`. To add a tool pane: a `DockIds` constant, a `ToolPaneSpec` in
`PanelPlacement.Panes` (role and size), `PanelPlacement.Relevant` and `DefaultPlan`, a `Relevant` rule, and `RegisterTool` in `InitializeDock`.

## Amiga Workbench window library (retro_wb)

`src/ClassicMacIde.Core/Platforms/Source/AmigaWorkbench/` holds a C library for Workbench programs and its users.

* `retro_wb.h` / `retro_wb.c`: a window on the Workbench screen (close, drag, depth, optional size gadget), a menu strip
  from a table (`RWB_MENU`, `RWB_ITEM`, `RWB_END`), events (`rwb_wait`, `rwb_next_event`: close, key with the user's
  keymap through `console.device`, menu, mouse, refresh, resize, activation), the screen's pens (`RwbPens`,
  `rwb_match_pen`), clipped drawing in inner coordinates and its own message, text and file requesters. It only needs
  Intuition and graphics V33, so it runs on Kickstart 1.3; the 1.3 build (`-mcrt=nix13`, `__KICK13__`) uses the 1.3
  headers, so DrawInfo pens and `ObtainBestPen` are compiled out there. It formats numbers with `rwb_append_number`:
  `printf` would make libnix require the floating point libraries from the boot disk. The header documents every call.
* `retro_gfx_amigawb.c`: the `retro_gfx.h` backend of the games. Tiles are converted once into the screen's pens (solid or
  a checkerboard of two) at the window's scale (`sx`, `sy`), drawing goes to an off-screen bitmap, and `present` blits
  the changed cells with `BltBitMapRastPort`. It waits in `Wait()` while paused.
* `wp_amigawb.c`, `ss_amigawb.c`: the applications, over the portable `wp_core.c` and `sheet.c`.

`AmigaWorkbench` (C#) owns the two profile ids `amiga-500-workbench` and `amiga-1200-workbench`, the templates they offer
and `ConvertGame`, which replaces `retro_gfx_amiga.c` of a generated game by the window backend, keeping the `#define`
lines the wizard put in front and reusing its audio.device code (the part from `play_note` to the HCM block, written as
`retro_amiga_audio.h`). Keep those parts of `retro_gfx_amiga.c` in that order. `SourceBuildPlan` sees a `retro_gfx_*`
file and builds it like any graphical game; a project with `retro_wb.c` builds `sheet.c` in fixed point. To use the
library in another program, add `retro_wb.c` and `retro_wb.h` to its `src` folder. Tests: `AmigaWorkbenchTests` and the
Workbench rows of `RetroToolchainTests`.

## Spreadsheet example application

`GameWorkspace.CreateProject` writes the wizard, example game and word processor workspaces through the same path.
It writes template sources to `src/`, moves editable assets into their workspace folders, calls the target's source
generator, and saves the project file. The wizard then uses the regular project-open path so platform registries,
validation and editor selection match a later reopen. `EditorLayouts` selects Code for source-based applications and
the IDE opens their C entry file. Classic Macintosh forms can build with an empty dialog item list.
Mac LVGL applies its own widget registry when reopening and uses the shared preview renderer for LVGL controls.

`src/ClassicMacIde.Core/Platforms/Source/Apps/` holds the sources of the Spreadsheet template; they are embedded in
the Core assembly (`ClassicMacIde.Apps.<file>`) and written into new projects by `SpreadsheetApp` (the template id is
`spreadsheet`, registered by the Mac, DOS and Source platforms for the Desktop software type).

* `sheet.h` / `sheet.c`: the portable C89 engine, no libm or printf. The grid and number type scale with
  `SS_COLS`, `SS_ROWS`, `SS_POOL`, `SS_STACK`, `SS_FIXED` (chosen per compiler in `sheet.h`). Recalculation is an
  iterative depth-first walk with an explicit stack; a cycle gives `#CIRC!`. `ss_display` formats numbers to fit a
  column (fewer decimals, scientific notation, then `###`).
* `ss_mac.c` (Toolbox, built by a generated CMake file that globs `*.c`), `ss_dos.c` (Open Watcom, VGA mode 12h, built
  by the `:BuildSheet` branch of `platforms/dos/runtime/build.bat`), `ss_amiga.c` (installed as `main.c`, needs `-lm`),
  and `ss_text.c` + `ss_term_cc65.c` / `ss_term_cpm.c` (shared character UI for cc65 and Z88DK targets). On Apple II the
  cc65 build selects `apple2enh` with a 768-byte C stack when `ss_term_cc65.c` is in the sources.
* `ss_term_cc65.c` can be built with `-DSS_DEMO` and an `ss_demo.h` defining `SS_DEMO_KEYS` to feed scripted keys for
  screenshots (test builds only).
* Tests: `tests/ClassicMacIde.Core.Tests/Apps/sheet_selftest.c` (host gcc, also run on sim65 and z88dk-ticks by hand;
  `-DSS_FIXED` for the fixed point build) is run by `SpreadsheetAppTests`, which also checks the template registration,
  compiles the Mac (Retro68) and DOS (Open Watcom) apps, and checks that every toolbar label fits its button and the
  toolbar fits the screen. The cc65 and Z88DK builds are in `SourcePlatformTests` style theory
  `TemplatesCreateProjectsThatBuildWithTheInstalledToolchain`.
* The file format and formula language are documented in [spreadsheet-formulas.md](spreadsheet-formulas.md).
* **File tests.** `sheet_selftest.c` runs `test_save_load_full` (every cell, format, width and value of a 26 x 100 sheet,
  and byte-stable re-saving) in three builds: double, `-DSS_FIXED` and `-DSS_FIXED -DSS_FORCE_RAWIO`, the last one
  compiling the `open` / `read` / `write` file code of the cc65 machines on the host. That test found a real fault: the
  shared 64 byte buffer was not reset when a file was opened for writing, so an Open followed by a Save wrote stale bytes.
* **Live self-test.** `ss_selftest.h` (header only, used by `ss_text.c`, `ss_dos.c`, `ss_mac.c`; `ss_amiga.c` has the same
  test inline with a full snapshot) saves the sheet to `SS_TEST_FILE`, clears it, loads it and compares a checksum of all
  cells. It runs when `ss_config.h` defines `SS_SELFTEST`. If the file already exists it is loaded instead of written
  (a restart check). The word processors do the same through `wp_selftest.h` (`WP_SELFTEST` in `wp_config.h`).
## RetroBASIC

RetroBASIC is a BASIC dialect that is translated to C and built with the compiler of the target machine. The user of a
BASIC project never sees C. The language is described in the [RetroBASIC reference](retrobasic-reference.md); this
section describes how it is built. It does text programs, text files and windows with controls and events.

### Pipeline

| Stage | Where (`src/ClassicMacIde.Core/Basic`) | What it does |
| --- | --- | --- |
| Preprocess | `Syntax/Preprocessor.cs`, `Syntax/Lexer.cs` | `#INCLUDE` (project files and `<library>` files), `#IF`, `#DEFINE`; every token keeps its file, line and column |
| Parse | `Syntax/Parser.cs`, `Syntax/Ast.cs` | recursive descent to a syntax tree, one diagnostic per bad statement |
| Bind | `Semantics/Binder.cs`, `Builtins.cs`, `Symbols.cs` | names, types, constants, labels, target capabilities; dead `HAS()`/`PLATFORM()` branches are dropped |
| Emit | `Emit/CEmitter*.cs` | one C89 file with `#line` directives that point back into the `.bas` files |
| Stage and build | `BasicBuild.cs`, `BasicBuildRunner.cs` | `build/basic/stage` gets the C file and the runtime files the program uses; the platform's ordinary build plan (MS-DOS: one `wcl` call) compiles it; results are copied to `build/` |

`LanguageService/BasicEditing.cs` has completion, outline and RENUM for the editor; they work on the text, so they also
work while the program has errors (`EditingTests`).

`BasicFrontEnd.Analyze` runs the first three stages; the IDE's live check calls it with the unsaved editor text as an
overlay (`IBasicFiles`). `BasicBuild.Create` does everything and returns diagnostics or a `SourceBuildPlan`.

A project is BASIC when its `.cmideproj` has `"language": "retrobasic"` (a C project has no `language` key). The entry
file is `src/main.bas`.

### Libraries for C programs (C first, then BASIC)

What BASIC needs from the machine is a C library that any C program can use. The files are in
`Basic/Runtime` and are embedded resources; the `c-console` project template copies them into a C project.

| Library | Header | Functions |
| --- | --- | --- |
| Text console | `retro_console.h` | open and close, text output, cursor, colours, keys, line input, seconds, sleep, entropy, beep |
| Random numbers | `retro_random.h` | `rrnd_seed`, `rrnd_next`, `rrnd_below`: the same sequence on every compiler |
| Integer mathematics | `retro_math.h` | `retro_isqrt` |
| Text files | `retro_file.h` | up to four numbered files: open, write, read a line or a comma separated item, end of file, remove |
| Windows | `retro_window.h` | windows, menus, controls, properties, events, a timer, message, question and input boxes |

A C program that uses the windows:

```c
#include "retro_window.h"

int main(void)
{
    rwin_event event;
    rcon_open();
    rwin_window(0, "Hello", 0, 0, 30, 8);
    rwin_add(0, 0, RWIN_LABEL, "Press the button", 1, 1, 24, 1);
    rwin_add(0, 1, RWIN_BUTTON, "Press", 1, 3, 0, 0);
    rwin_show(0);
    while (rwin_wait(&event, 1) != RWIN_CLOSE) {
        if (event.type == RWIN_CLICK && event.id == 1) rwin_set_text(0, "Thank you");
    }
    rwin_close();
    rcon_close();
    return 0;
}
```

`retro_window.c` keeps the state and the event queue. Add one implementation (the `rwx_` functions of
`retro_window_priv.h`):

| Implementation | Files with it | Machines |
| --- | --- | --- |
| Characters on the console | `retro_window_cells.c`, `retro_window_console.c` | any with `retro_console` |
| GEM and Wimp windows | `retro_window_cells.c`, `retro_window_desk.c`, `retro_console_desk.c`, the desk library | Atari ST, RISC OS |
| Workbench window | `retro_window_cells.c`, `retro_window_wb.c`, `retro_wb.c` | Amiga |
| LVGL widgets | `retro_window_lvgl.c`; the program's entry is `rwin_main()` | Amiga LVGL runtime |
| Scripted test screen | `retro_window_cells.c`, `retro_window_host.c` | host tests |

A new desktop with character cells implements the `rws_` functions of `retro_window_surface.h`. The LVGL
implementation needs from the platform's LVGL runtime: `main()` that calls `form_create(screen)`, and `lvgl_host.h`
(`lvgl_host_step`, `lvgl_host_take_quit`, `lvgl_host_quit`, `lvgl_host_shutdown`; see `platforms/amiga/runtime`). To
enable another LVGL platform: give its runtime that header, give it a BASIC target whose build takes the stage's
sources, and add its id to `BasicTargets.GraphicalWindowPlatforms`. The Macintosh runtime has no `lvgl_host.h` and no
BASIC console yet; the MS-DOS LVGL forms need the FreeRTOS build and are not offered to BASIC.

The console has one core (`retro_console.c`, `retro_console_input.c`, `retro_console_time.c`) and one backend per
machine family: `retro_console_{dos,amiga,cbm,apple,atari,atmos,bbc,cpc,cpm,msx,spectrum,desk,stdio}.c` (`desk`: a
window on GEM and the Wimp). `stdio` is for the
host tests. `rb_*` files are the BASIC-only part (strings, `PRINT` formatting, `INPUT`, `DATA`); they never touch
hardware themselves (a test checks this). All runtime files carry the GPLv3 header with a runtime linking exception,
whose wording awaits legal advice.

With cc65, include `retro_console.h` before any character or string literal: it selects the ASCII character map.

### Targets

`Targets/BasicTargets.cs` lists, per platform, the console backend and the capabilities (`color`, `sound`, `timer`)
that `HAS()` answers. Every platform of the catalog has either a target or a stated reason (tested):

- Built: Atari ST, Archimedes, Risc PC, MS-DOS, Amiga, Commodore 64 / 64 Ultimate / 128, VIC-20 (8 KB or more), PET, Plus/4 and C16, Apple II,
  Atari 8-bit, ZX Spectrum, CP/M, MSX, Oric, BBC Micro, Amstrad CPC.
- Not yet: Macintosh (no console backend); unexpanded and 3 KB VIC-20.

### Adding to the language

1. If it needs something from the machine, write the C function first, in a `retro_*` library with a public header,
   for every backend, with a host test (rule 7 of `AGENTS.md`).
2. A statement: add the node in `Syntax/Ast.cs`, parse it in `Parser.cs`, check it in `Binder.cs`, emit it in
   `CEmitter.Statements.cs`. A function: add it to `Semantics/Builtins.cs` and the emitter.
3. Add a `### KEYWORD` entry with an example to `docs/retrobasic-reference.md`. The entry is the F1 topic
   (`LanguageService/ReferenceTopics.cs`); `ReferenceTests` fails for a keyword without one, and compiles and runs the
   examples.
4. Add a conformance program or extend one.

A new platform needs a `retro_console_<name>.c` backend and a line in `BasicTargets` (or in its list of reasons).

### Tests

- `tests/ClassicMacIde.Core.Tests/Basic/Conformance/*.bas` with `.out` (and optional `.in` key script): each program
  runs on the host with gcc, in `sim65` (cc65) and in `z88dk-ticks` (Z88DK) and must print the same text.
  `CMS_UPDATE_BASIC_EXPECTED=1` rewrites the `.out` files from the gcc run.
- `TargetBuildTests` compiles a program using every statement, and the adventure template, with every distinct
  compiler command of the hardware profiles (profiles that differ only in graphics card or screen mode share one). The
  disk and system image steps are not run. The window application template and the file program are compiled once per
  platform; Atari ST and RISC OS need `ATARI_GCC_HOME` and `RISCOS_GCC`.
- A missing compiler shows as a skipped test. `CMS_REQUIRE_BASIC_TOOLS=1` makes a missing host compiler a failure;
  `CMS_REQUIRE_CROSS_TOOLS=1` does the same for Open Watcom and amiga-gcc.
- `.github/workflows/retrobasic.yml` runs these tests with cc65 and Z88DK downloaded from their own sites.

Compiler traps found by these tests, which the emitter and runtime now avoid: cc65 can miscompile a chained `?:` of
character constants (the emitter writes `if`/`else`); Z88DK can give 1 instead of -1 for `-(a == b)` (comparisons as
values go through `rb_truth`); Z88DK's headers define a symbol `colors`.

### Command line

```
cms-test basic check <project.cmideproj> [--profile id]
cms-test basic build <project.cmideproj> [--profile id]
```

### Differences from the design plan

- There is no separate intermediate representation: the binder annotates the syntax tree and the emitter lowers it.
- One C file per program; `#line` replaces a source map file.
- Not in this stage: array parameters, `TYPE`, `ON ERROR`, `LONG`, `SINGLE`, `ENUM`, `DEF FN`, random-access and
  binary files, serial ports, `SHARED` inside a `SUB` (use `DIM SHARED`), graphics, input devices, `FORM LOAD`,
  `IMPORT`.
- Windows are declared in character cells, not loaded from the designer; the property is `.VALUE`, `.TEXT` and so on
  on a control name, and events are bound with `ON ... CALL` or `GOSUB`.
- No overflow checks: integers wrap. `TIMER` counts seconds since the program started. `CHR$(0)` cannot be put in a
  string; the arrow keys are `CHR$(128)` to `CHR$(131)`. A `FOR` over a `BYTE` counts upward only.
- The text templates are applications, so the adventure keeps its rooms in `DATA` statements rather than in editable
  assets; exporting editor assets to BASIC belongs to the next stage.
- MS-DOS BASIC programs are built with `wcl` directly, and the C console template is not offered for MS-DOS. The
  build follows the project's processor and coprocessor choice (`dos-compiler.cfg`); a Hercules profile defaults to a
  NEC V20 with an 8087, as for C projects.

## RetroLink (serial transfer and debugging)

* Protocol: MSAG framing with the [protocol 2 messages](serial-agent-protocol.md#protocol-2-retrolink); plan, machine
  table and wiring drafts in [retrolink-plan.md](retrolink-plan.md).
* Target side: `platforms/retrolink` ([README](../platforms/retrolink/README.md)). The core is C89 and knows no hardware;
  an `rl_platform` supplies callbacks, and a NULL callback removes the capability. New machine: one folder with the UART
  driver (interrupt driven on slow processors) and the callbacks, a target in `build.ps1` and an emulator test.
* IDE side: `ClassicMacIde.Core/RetroLink`: `IRetroLinkTransport` (TCP, pipes, or any stream; the App wraps COM ports),
  `RetroLinkSession` (one request at a time, log records at any time, protocol 1 and XMODEM for the Mac agent) and
  `RetroLinkText`. The window is `ClassicMacIde.App/RetroLinkWindow`; it is shown for the platforms named by
  `PlatformCommand.RetroLink`: add the platform there when it gets an agent.
* Tests (`tests/.../RetroLink`): the session against a scripted loopback peer and against the C core built with GCC, and
  the C64 and MS-DOS agents in VICE and DOSBox (paths from `CC65_HOME`, `VICE_HOME`, `WATCOM`, `DOSBOX`). A test whose
  tool is missing passes without running. Tests never name a real serial port: every emulator port is pointed at
  127.0.0.1 or disabled.

## MS-DOS Panels (`platforms/dos/desktop`)

The `dos-desktop` platform (`Platforms/Dos/DosDesktopRetroPlatform.cs`) generates `src/apps.cfg` and the program
folders; the sources of the desktop itself stay in `platforms/dos/desktop`. `SourceBuildPlan` runs
`build-desktop.ps1 -ProjectDirectory <project> -Display hercules|cga640 [-Cpu 8086|v20|286|386]`, which builds LVGL, FreeRTOS,
the shell and every listed program into `build/DWM.EXE`. The architecture, the program interface (`dwm.h`), the
per-program symbol renaming, the retargeting of `retro_gfx_dos.c` (`RETRO_DWM`), `retro_game.h` and `desk.h`, and the
test scripts (`DWM.EXE /s FILE`) are described in [dos-multitasking.md](dos-multitasking.md). Only the code editor is
shown for such a project (`EditorLayoutTests`), and the Sound editor when it has music (`EditorLayouts.ProjectEditors`
looks for `src/music/dosplayer.c`).

**Music** (`platforms/dos/desktop/music`, `apps/app_tracker.c`, `apps/app_deck.c`): see
[Music in dos-multitasking.md](dos-multitasking.md#music-tracker-and-tune-deck). `Sound/DosPanelsMusic.cs` provides the
template's player sources, the song assets and their export to `build/*.CTS` (`WriteGeneratedSources`), and the songs of
floppy images. `music/song_data.h` must declare `SongInfo` as `DosTrackerProject.Export` does, and the Control Panel's
card ids must be driver ids; `DosPanelsMusicTests` checks both. New icons are added to `icons/icons.txt` and generated
with `scripts/generate-panels-icons.py`. The same windows are to serve the [Amiga port](amiga-panels.md).

**Display drivers** (`dwm_video.c`): a table gives each driver its size and line layout; the BIOS or a few registers set
the mode. `gui.c` is built with `-DFREERTOSX86_RUNTIME_VIDEO`, so its size and `hgc_asm_*` calls come from the chosen
driver (Hercules still uses `hgc.asm`). A new card is one table row, a case in `dwm_video_set_mode` and, if its lines
are not interleaved or linear, a case in `row_of`.

**Colour** (`dwm_color.c`): LVGL is built at 8 bits and every colour value is a palette index, so use `dwm_rgb()` or a
theme entry, never a mixed value. Each driver states its depth and `dwm_video.c` dithers, maps to 16 colours or copies.
The vendored LVGL has two small changes for Open Watcom at this depth (see its `UPSTREAM.md`).

**1-bit drawing** (`dwm_mono.c`, `dwm_font.c`): on 1-bit displays LVGL's blend and letter functions are replaced by
ones that draw into a packed buffer, one bit per pixel, with a 4-line dither pattern per palette index; code that
writes LVGL's buffer itself (icons, cursor, surfaces) tests `dwm_mono`. The default font is unscii 8 with direct glyph
lookup.

**32-bit build** (`port32/`, `-Cpu 386`): the FreeRTOS port for DOS/32A (see
[386 protected mode](dos-multitasking.md#386-protected-mode)), DPMI helpers in `flat.c` and empty Hercules routines.
`wasm` needs `assume cs:flat, ds:flat` in `portasm.asm`, or references are fixed up relative to the code segment.

**S3** (`dwm_s3.c`): a screen-to-screen copy through the 8514/A ports; `move_on_card` in `dwm_shell.c` uses it for
window moves. PC-only code is kept out of the Amiga build, which compiles the shared shell.

**Mouse**: `dwm_shell.c` moves and resizes windows (`on_title_drag`, `on_frame`) and tracks the pointer for cursor
shapes and menus; the shapes are bitmaps in `dwm_cursor.c`. A program that can use a new size handles
`DWM_EV_RESIZE` (`desk_dwm.c` turns it into `DESK_RESIZE`).

**LVGL programs** (`dwm_lvgl.c`, `dwm_lvgl_app.h`): the `lvgl` kind compiles a DOS form project's `gui_task.c` and
`user_events.c` with a header that turns `lv_scr_act()` and the `gui_*` calls into the program's window. LVGL (all
widgets but the grid layout) is linked as a library.

**Templates and icons**: the games template lists its games in `WindowGames` and the ones switched on in
`ActiveWindowGames` (all of them for the 386 profile, which alone gets HCM). Every graphics game whose
`retro_gfx_dos.c` honours `RETRO_DWM` can be listed. Icons, the File Manager, the spreadsheet (`grid` kind) and the RetroLink window are described in
[dos-multitasking.md](dos-multitasking.md#built-in-programs-and-icons). `DosDesktopTests` covers the platform, the generated files and the
build plan; set `CMS_DESKTOP_OUT` to have it write the suite project to a folder.

## Amiga Panels (`platforms/amiga/panels`)

The shared shell of MS-DOS Panels (`dwm_shell.c` and the apps) compiled with amiga-gcc; what belongs to the PC is inside
`#ifndef __amigaos__`. `panels_rtos.c` provides the FreeRTOS calls as a cooperative scheduler in one AmigaDOS process,
`panels_amiga.c` the screen, input, memory and Paula tones, and `compat/` the DOS headers. `build.sh <output-folder>`
runs in WSL. A new shell or app function that uses the PC must be guarded or given an Amiga version, and the script
rebuilt to check it (remove its `obj-68000` folder after a header change).

`Platforms/AmigaPanelsPlatform.cs` is the IDE platform (`amiga-desktop`): `SourceBuildPlan` runs `build.sh` and writes
the boot floppy with `AmigaBootMedia` (program, startup script, `assets/config/panels.cfg` as `DWM.CFG`), and
`WinUaeRunner` boots that floppy. `AmigaPanelsTests` covers them; set `CMS_AMIGA_PANELS_OUT` to keep a built floppy.
The plan for the rest is in [amiga-panels.md](amiga-panels.md).

## Adding a widget

Use the selected platform's registry and generator. Add typed designer properties, defaults, minimum bounds,
a preview renderer and event bindings. Exercise the generated form on the intended target and test normal input.
See the [Macintosh generator](platforms/macintosh.md#adding-a-widget) for a native resource-backed example.

## Testing

See [Development and validation](development.md) for host, cross-build and guest test scopes.
`ClassicMacProjectTests` checks the project model and round trips. `EditorLayoutTests` and
`PlatformMenuTests` check capabilities and commands. The app smoke test exercises the WPF shell
using a temporary data directory and writes a report on failure.

```powershell
src\ClassicMacIde.Appin\Release
et10.0-windows\ClassicStudio.exe --smoke-test
```

Use the selected platform guide for guest testing. The [compatibility matrix](compatibility-matrix.md)
describes the evidence to record before asserting hardware support.

## Themes

`IdeTheme` (Core) is a set of colour tokens; `IdeThemeCatalog` loads the built-in Light and Dark themes and custom
`*.theme.json` files. `ThemeManager` (App) turns a theme into `Theme.<Token>` brush resources, overrides the
`SystemColors` keys so stock control templates follow, and sets `Application.ThemeMode` (Fluent) for dark themes.
Rules that keep every surface in step:

- `App.OnStartup` calls `ThemeManager.Install(persistedThemeId)`: the stored theme is applied before the first window
  exists, and a class handler gives every `Window` (dialogs, Options, Help, floating panes) `Theme.Window` and
  `Theme.WindowText` unless it sets its own. Windows therefore never flash the wrong colours and need no per-window code.
- UI chrome built in code uses `SetResourceReference` or `DynamicResource` with a `Theme.*` key, never a fixed brush
  (the designer ruler reads the theme on every render and repaints on `ThemeChanged`). Canvases that show game or form
  art (sprite sheets, tile maps, the hex map, the form preview) keep neutral colours on purpose.
- `MainWindow.Dock.cs` switches the AvalonDock `Vs2013LightTheme`/`Vs2013DarkTheme` on `ThemeChanged`.
- `SelfTestTheme` (smoke test) switches dark, light and dark again, asserts the dock theme, the window and code editor
  backgrounds and scans every editor tab plus the Options and Help windows for chrome surfaces whose background
  contradicts the theme. `CLASSICSTUDIO_SMOKE_DARK_SHOT` / `CLASSICSTUDIO_SMOKE_LIGHT_SHOT` save the screenshots,
  `CLASSICSTUDIO_SMOKE_THEME` starts a run in a theme.

## Help system

The help is built from the manuals, with no second copy of any text. `ClassicMacIde.Core.Help`:

- `MarkdownDocument` reads the manuals (headings, paragraphs, nested lists, fenced code, tables, quotes, inline bold,
  italic, code, link, image).
- `HelpLibrary` lists the sources (`docs/userManual.md`, `developerManual.md`, `classic-c-language.md`, the toolchain,
  compatibility and serial-agent manuals, the README and every `docs/games/**/*.md`); `HelpIndex.Build` turns each
  manual's headings into topics (level 1 = the manual, levels 2 and 3 = child topics, deeper headings stay in their topic).
  Topic ids are `source-id/heading-slug` (a leading number is dropped: `user-manual/sprites`).
- `HelpIndex.Search` (all words must match, titles rank first), `ResolveLink` (topic, anchor, `file.md#anchor`, external,
  image, repository file or broken) and `BrokenLinks` (used by the tests).
- `HelpIndex.EditorTopics` maps every `EditorIds` and `DockIds` value to its topic; F1 uses it.

The App embeds the manuals as `Help/<repository path>` resources (`ClassicMacIde.App.csproj`), so editing a manual
changes the help at the next build. `HelpWindow` shows the contents tree (or the search results), Back/Forward and the
topic, which `HelpMarkdownRenderer` converts to a themed `FlowDocument`. `MainWindow.Help.cs` opens it and implements F1:
the pane that has the keyboard focus wins (Project, Components, Inspector, Output, Tests), otherwise the selected editor.

To document a new editor: add a `### <Name>` section to `docs/userManual.md` under *Editing assets*, add the id and the
heading's slug to `HelpIndex.EditorTopics`; `HelpIndexTests` fails until every editor and pane has a topic and every link
in the manuals resolves. Keep links in the manuals relative (`other.md#heading`); files outside the help (licences,
sample projects) are shown as plain text.

## Performance work

Where assembler and platform tricks would speed up the games (backend primitives, per-platform hardware, per-game bottlenecks, memory fit) and how to do it without breaking the C reference and the tests: see the [improvement manual](../docs/improvement-manual.md).

## Split screen, dual screen and the large tile Mars edition

**Split screen.** `platforms/c64/splitscreen/` (embedded as `splitscreen/*`) holds the library: `splitscreen.h` (API),
`splitscreen.c` and the raster interrupt `splitscreen_irq.s`, which the build links when the file is in `src/`. On the C128
the library switches the KERNAL editor's interrupt use of the VIC off (`$D8`) and restores the memory configuration itself.
The asset is `.cmsplit` (JSON, `SplitScreenDocument`: split row, two parts with mode and colours, 200 pixel lines, 25 text
and colour lines); `ToHeader` writes `split_screen.h` and `SplitScreenProject.Refresh` rewrites it on save. The editor is
`MainWindow.SplitScreen.cs` with `SplitScreenCanvas`.

**Bitmap graphics (`c64gfx`).** `platforms/c64/c64gfx/` (embedded as `c64gfx/*`, `C64BitmapLibrary`) is the C graphics
layer of the C64, C64 Ultimate and C128 40 column screen: `c64gfx_open` (hi-res or multicolour), `c64gfx_plot`, `line`,
`box`, `bar`, `circle`, `text`, `point`, `c64gfx_split` with a text panel (`c64gfx_panel_put/print/scroll`), all on top
of `splitscreen`. VIC bank 2: matrix `$8C00`, ROM character set `$9800`, bitmap `$A000`. A build whose sources hold
`c64gfx.c` is linked with `__HIMEM__=$8C00` (`SourceBuildPlan`), so a program that does not fit fails at link time. A C
program adds `C64BitmapLibrary.Files()` (the five library files) to its `src/`; `c64gfx.h` documents every function.

**RetroBASIC graphics.** `SCREEN`, `SPLIT`, `PSET`, `PRESET`, `LINE`, `CIRCLE`, `DRAWTEXT` and `POINT` map one to one onto
`Basic/Runtime/retro_graphics.h`, a C library that also works without BASIC: CGA colour numbers as in `retro_console`,
and the panel takes over the console through `rcon_hw_panel` (`retro_console_hw.h`), so `PRINT`, `INPUT` and `CLS` work
under the picture. The parser makes a `GraphicsStmt`, the binder requires the `graphics` capability
(`BasicTargets.HasGraphics`), the emitter adds the `graphics` module and sets `rb_screen_hook` so that `END` and run time
errors restore the text screen first. `BasicBuild.Translate` adds the libraries to the stage.

**Dual screen.** `DualScreenEditions` defines the profiles `c128-native-dual-d` and `-dcr`, the templates offered and the
files added: `dualscreen.[ch]` (`platforms/c64/dualscreen/`), the REU driver, `dualscreen_config.h` (which screen shows the
manual) and `manual.cmmanual` (`ManualDocument`). `ManualDocument.Export(columns)` writes `MAN1`, columns, rows, page
count, then from offset 256 the pages as screen codes. REU layout: `$010000` manual, `$020000` game tiles (64 bytes each),
from bank 16 one bank per document slot. The build assembles `ReuCartridge.C128Loader` (bank 0 loader, then the data, then
the program, 16 KB banks, C128 cartridge header type "Magic Desk 128"): the loader checks the REU, copies the manual by DMA,
copies the program to `$1C01` and calls it. A game is offered when its variables end below `$8500` (a test builds each and reads the linker map). Games move the C stack under `$8800` and keep their tiles in the REU
(`retro_gfx_c64.c` under `DUAL_SCREEN`), as their screen and bitmap sit at `$8800`-`$BFFF`.

**Bitmap manual pages (C128DCR).** When the DCR profile's manual is on the VDC, `dualscreen_config.h` defines
`DS_BITMAP`. `ManualDocument.Layout` takes the rows each `@picture` needs, `ManualBitmap` renders the pages (UNSCII font of
`retro_hgr_font.h`, pictures from `manual_art.cmsprites`) into 16,000 bytes of pixels and 2,000 attribute bytes (ink in
the low nybble, RGBI), and the loader puts `MANB`, a page count and from offset 256 the pages at REU `$040000`
(`ReuCartridge.C128Loader` takes a second block; each 16 KB cartridge bank has its own REU address). `dualscreen.c` sets
bit 4 of VDC register 28, checks that four addresses 16 KB apart do not alias, copies a page through the CPU (REU DMA
cannot reach the VDC) into one of three 18 KB areas and shows it with the display and attribute start registers
(register 25 = `$C0` or above). Games define `DS_NO_DOCUMENTS`, which leaves out the document functions: their memory
is short (BSS must end below `$8500`, under the C stack at `$8800`).

**Mars Conquest, large tiles.** Template `mars-conquest-large+gfx` (C64 Ultimate profiles) is the Ultimate edition with
`MARS_LARGE`: `mars_large.c` replaces the character renderer by a multicolour bitmap (VIC bank 3: screen `$CC00`, bitmap
`$E000`, program below `$C800`), a map cell is 16 x 16 pixels and the U64 runs at 48 MHz. The art is
`assets/sprites/mars_large.cmsprites` (one sprite per tile id; structures are 32 x 32; palette index = C64 colour). The
export writes `mars_large_art.inc`, 40 bytes a tile after a 16 byte `MLT1` header; `MarsBoot.Ultimate` puts it in its own
8 KB bank of the Magic Desk cartridge and copies it to REU bank 3 before starting the program. The team colours of the
opponent are remapped by the export (light green to red, green to brown).

Frames 2 to 4 of the `rock` sprite are variants of open rock. The export appends them after the structure stamps and
defines `MARS_ART_ROCKS` and `MARS_ART_ROCK_COUNT` in `mars_art.h`; `mars_art_for` (`mars_view.h`) picks one from the map
position, so a place always looks the same. A project with a single frame gets no variants. The atlas holds at most 127
tiles.

Tests: `tests/ClassicMacIde.Core.Tests/Commodore/SplitAndDualScreenTests.cs` (documents, headers, profiles, cartridges, and
builds with cc65 into `.local-tools/compile-tests/`).

## Game specifications and the content rule

New games with a new editor or a new engine technique are specified first in `docs/game-specs/` ([Mars Conquest](game-specs/mars-conquest.md), a real-time strategy game, and [Ridgefall](game-specs/bump-mapped-fps.md), a bump-mapped first-person shooter). Every game keeps its content in editable assets with a WYSIWYG editor, and adds an editor when none fits: see section 1.7 of [editor-specs.md](../docs/editor-specs.md).

## The flight games (Lantern Reach and Thistle Raid)

`Platforms/Source/FlightGameAssets.cs` adds the assets (`FlightContent.cs`, `FlightArt.cs`) to a new project, writes
`flight_edition.h` (screen size, 1-bit flag) and re-exports the headers from the asset files at build (`Refresh`). The C
files are `lantern_main.c` / `lantern_engine.h` (meshes of `retro_mesh.c`), `thistle_main.c` / `thistle_engine.h` and
`flight_common.h`. Colour editions use the portable `retro_gfx.h` backend. The Hercules, compact Macintosh and Atari ST monochrome editions
replace it with `mars_herc.c` / `mars_mac1.c` / `mars_st1.c` (screen and keys) and `flight_mono.c` (drawing on the native bitmap).

Screen layout: the message and instrument bands are kept apart from the drawing. The mesh camera ends above the
instrument panel, the top band is cleared before the message is written, and the 1-bit layouts leave a blank line between
text rows. The DOS wizard passes the selected card to `ReadSourceFiles` for these two games only. Specifications:
[Lantern Reach](game-specs/lantern-reach.md), [Thistle Raid](game-specs/thistle-raid.md).

## Ridgefall and the height-field renderer

`Platforms/Source/RidgefallProject.cs` creates the project and exports the assets; the C sources are embedded from
`Platforms/Source/Games/` (`retro_terrain.[ch]`, `ridge_engine.h`, `ridge_dos.c` as `main.c`). A project with
`src/ridge_engine.h` uses `GameProfile.Terrain3D`, and `platforms/dos/runtime/build.bat` builds it with `-ml` and
`-3` unless `dos-compiler.cfg` asks for a V20 or 286.

**Terrain document** (`.cmterrain`, `Assets/TerrainDocument.cs`): version, size (64, 128 or 256), heights and
materials (base64, one byte a cell; material 0 means "by height and slope"), water level, snow line, wade depth, light
(angle, elevation, ambient, bump noise), material rules, palette name, objects and seed. A document with wrong sizes
is rejected.

**Baked surface** (`TerrainMath.Bake`): each cell is `material << 5 | shade`. The shade comes from the height
differences to the neighbouring cells dotted with the light direction, plus a little noise, so the runtime does no
lighting. `build/MAPn.DAT` is `"RIDG"`, size (0 = 256), water, wade, 0, heights, surface.

**Renderer:** front to back with a y-buffer per column, step `1 + (z >> 5)`, reciprocal table for the projection,
fog `shade - (z >> 4)`, sky gradient above; billboards are clipped against the column heights stored every eight
cells. `Assets/TerrainRenderer.cs` repeats the arithmetic exactly (for the future Terrain editor preview);
`RidgefallTests` compares the two and a golden hash. On the 16-bit compiler the projection multiply and the span fill
are inline assembler.

**Terrain editor:** `MainWindow.Terrain.cs` (tab `EditorIds.Terrain`, capability on `dos-x86`, shown for
`GameProfile.Terrain3D`) and `TerrainControls.cs` (map canvas and the 3D view, which calls `TerrainRenderer`). Brushes,
generators (fractal, thermal erosion, terraces, island, river), resampling and the reachability check are in
`TerrainMath`. Undo keeps whole documents. The specification's ramp, plateau, region copy, mirror, minimap, contour
lines, material ramp editor, tile export and billboards in the 3D view are not implemented.

## Atari 8-bit, ZX Spectrum and VIC-20

`Platforms/Source/ClassicComputers.cs` holds the three platforms (`atari8`, `zx-spectrum`, `vic20`): profiles, the
text screen template, the game list, the build steps (`cl65 -t atarixl|atari|vic20`, `zcc +zx -create-app`) and the two VIC-20 linker
configurations cc65 does not ship (+3 KB and +8 KB; +32 KB uses cc65's `vic20-32k.cfg`). The runners are in
`Emulators/ClassicComputerRunners.cs` (`AltirraRunner`, `FuseRunner`) and `ViceRunner("vic20")` (`xvic -memory`).
`EditorLayouts.Capabilities` returns the editors the games compile plus the Designer for the profiles of
`ClassicComputers.SupportsForms` (every Atari and Spectrum profile, the VIC-20 with 32 KB); `Resolve` gives the asset
editors to game projects only and the Designer to form projects only. Adding a backend means declaring its editor there,
with a case in `EditorLayoutTests` or the tests named below.
VIC-20 shares the Commodore floppy media (`ProjectDiskImage`); Atari and Spectrum disks are described below.

**Applications.** The spreadsheet (`Apps/sheet.c`, `ss_text.c`, grid sizes per machine in `sheet.h`) and the small-screen
word processor (`Apps/wp_small.c` over `wp_core`) draw through the terminal layer `ss_term.h`: `ss_term_cc65.c` on the
Atari and VIC-20, `ss_term_zx.c` (ROM font, keyboard matrix) on the Spectrum. The Spectrum saves with `zx_tape.c` (ROM
tape routines) and `ss_zx_file.c`, and its application builds use `-zorg=24576`. `SpreadsheetApp.AppliesTo` and
`WordProcessorTemplate` decide which profiles are offered. `SmallComputerAppTests` creates and builds every one.

**C128 80 columns.** `petwin.c` fills rectangles on the VDC with its block repeat (register 30), which makes redrawing a
form usable, and runs at 2 MHz (`fast()` in `pw_open`, `slow()` in `pw_done`). The conio terminal `ss_term_cc65.c` does
the same when the screen is 80 columns wide (never for dual screen editions, whose other screen is in use), and
`SourceBuildPlan` defines `TERM_C128_80` for the `c128-native-80` profile so that it switches to the VDC itself.

**Forms.** `ClassicComputerForms` wraps `PetwinFormSupport` with the machine's width. `PetwinCodeGenerator.ColumnsOf` and
`RowsOf` give 40 x 24, 32 x 24 and 22 x 23; `PetwinWidgetCatalog.CreateRegistry(columns, rows)` cuts default widget sizes
to fit. The runtime `platforms/c64/petwin/petwin.c` has one screen backend per machine; code outside the Commodore
machines names glyphs with the `G_*` macros. `PetwinPalette.For` holds the colour maps the designer preview shares with
the runtime (keep them equal). `SmallComputerFormTests` checks the layout, the editors and the build of each profile.

### Games

`ClassicGameFit` lists what each machine offers. The portable games use these backends in `Platforms/Source/Games`:

| Backend | Screen |
|---|---|
| `retro_gfx_spectrum.c` | 256 x 192, one ink and paper per 8 x 8 cell, software sprites; `RETRO_SPEC_128` adds AY sound |
| `retro_gfx_atari.c` | ANTIC mode E, narrow playfield: 128 x 192 in 4 colours (a tile is 4 x 8 wide pixels), screen at `$A000`, two POKEY channels |
| `retro_game_spectrum.c` | text games: 40 columns of 6-pixel cells |
| `retro_game_atari.c`, `retro_game_vic20.c` | text games on the conio screen (VIC-20: 22 columns) |

The Atari graphical build reserves the screen with `__RESERVED_MEMORY__` and uses the `atari` target on both profiles.
The Spectrum build links at `$6000` with the stack at the top of memory. sccz80 scales a value added to a pointer
returned by a function, so the Spectrum backends compute screen addresses as numbers.

### Editors and assets

`ClassicGameAssets` owns the assets. When a project is created the sprite and tile art is reduced to the machine
(`Reduce`), the dataset palette becomes the machine's rendering of the 16 logical colours, and the art tables in
`retro_art.h`, `flip_art.h`, `cards_art.h` and `reels_art.h` are written from the datasets. `Refresh` (called by
`WriteGeneratedSources` and by the IDE's Save) checks the limits (`Problems`) and regenerates the art, data, rules, map,
sound and track headers. `CompiledEditors` recognises these workspaces by their backend source and gives
`GameProfile.Detect` exactly the editors whose documents reach the program; other programs of these platforms show none
(`EditorLayouts.Resolve`). The other platforms' art tables are not generated from the datasets.

## Text-stage machines (`RetroMachines`)

`Platforms/Source/RetroMachines.cs` is a table of machines that share one implementation: profiles (compiler target and
arguments, output extension, emulator arguments, templates that do not fit), one `SourceRetroPlatform` each, the
portable text games on `retro_game_mcc65.c` unless the machine names its own backend (`TextBackendOverride`), and `Emulators/MachineRunners.cs`.
`RetroMachineAssets` regenerates the game headers from the editor documents before a build, and
`RetroMachines.Editors` / `EditorApplies` declare which editors each game kind shows (`EditorLayoutTests`).
To add a machine, add a table entry and an emulator entry in `MachineRunner`, run `RetroMachineTests` with the real
compiler to find what does not fit, then add its platform page and matrix row.

The BBC Micro has no cc65 library: `BbcRuntime` holds the start-up code and linker configuration the build writes, the
game backend is `retro_game_bbc.c` (VDU and OSBYTE calls), and `Toolchains/DfsDisk.cs` writes a 40-track single-sided
DFS image (two 10-sector catalogue sectors, files stored from sector 2, `!BOOT` with boot option 3).

The TRS-80 Model 4 / 4P (`trs80`) does not use Z88DK's `trs80` target, which is the Model I/III 64 x 16 layout. It
builds with the bare `z80` target at $3000 with the stack below $F400, and `Platforms/Source/Trs80/` supplies the
machine layer every project carries (`RetroMachine.RuntimeSources`): `trs80m4.h`/`trs80m4.c` (memory map 2 through port
$84 = $86, keyboard matrix at $F400, video at $F800, 60 Hz latch, speaker), `trs80m4_disk.c` (WD1793 sector access)
and `trs80m4_boot.asm`, which the build assembles. `Toolchains/Trs80Disk.cs` writes the JV3 disk (boot code in track 0
sectors 0 and 1, sectors numbered from 0) and the /CMD file, checks `__BSS_END_tail` against $F000 and keeps the sheet
area (tracks 19 to 35) of a previous image. The games use `retro_game_trs80.c` (40-column wide characters); the
spreadsheet uses `ss_term_trs80.c` and `ss_trs80_file.c` through `SS_EXTERNAL_IO`. Two boot rules: the Model 4
reads sector 1 and the 4P sector 0 (`Trs80Tests`), and the 4P takes a boot sector holding the bytes `CD xx 00` for a
Model III package (checked in `RetroMachineTests` where Z88DK is installed).

The runtime's only interrupt is the 60 Hz clock (IM 1, vector at $0038): it scans the keyboard into a 64-byte type-ahead
ring, so keys are not lost while a program recalculates or redraws. The disk routines disable it during a transfer.
Two sccz80 traps met here: a constant index on a constant address (`KEYS[0x80]`) compiles to 0, so read by address;
and trs80gp's `-ik` masks are hexadecimal.

The Amstrad CPC is built with Z88DK: `retro_game_cpc.c` and `ss_term_cpc.c` call the firmware jump blocks (stack
arguments in `__naked` functions, because sccz80 ignores `__z88dk_fastcall` here). Z88DK's appmake writes the disk
image; a post-build step reads `__BSS_END_tail` from the linker map and fails above `&A6FC`, because the linker does not.
The spreadsheet calls CAS IN/OUT itself: the Z88DK AMSDOS library reports a missing file as open and never reports the
end of a file.

The Exidy Sorcerer (`sorcerer`) is built with Z88DK's `+srr` target (program at 0100h, `appmake` writes the `.srr`
cassette file and its `.wav`). `retro_game_sorcerer.c` builds the 40 x 16 grid off screen and copies it to the middle of
the 64 x 30 screen at F080h; `sorcerer_screen.h` is the small runtime it shares with the starter program and the
spreadsheet terminal. `ss_sorcerer_file.c` saves sheets with the monitor's `SA`/`LO` commands through Z88DK's
`monitor()`, which only knows Monitor 1.0. A post-build step checks `__BSS_END_tail` against the profile's RAM less
512 bytes and writes `<name>-quick.bin` in MAME's quickload format, which is what **Build & Run** starts.
`RetroMachine.ExtraEditors` adds the Charset editor; `sorcerer_glyphs.cmchars` (codes 192-255) becomes
`sorcerer_glyphs.h` in `RetroMachineAssets`. The `mame-sorcerer` runner starts MAME in its own folder so that its
`roms` folder is found.
The Osborne 1 (`osborne1`) is a CP/M machine in the same table: `retro_game_osborne.c`, `ss_term_osborne.c` and the
`WP_TERM_OSBORNE` branch of `wp_cpm_main.c` use the BIOS console codes (`^Z` clear, `ESC =` row column, `ESC l`/`ESC m`
underline, `ESC T` erase to end of line) through BDOS direct console I/O. A post-build step checks `__BSS_END_tail`
against `0xD000` and `Toolchains/OsborneDisk.cs` writes the disk. That class holds the format: 40 tracks, one side,
three reserved tracks, 64 directory entries; single density 10 x 256 bytes with 2 KB blocks and sector skew 0 2 4 6 8 1
3 5 7 9, double density 5 x 1024 bytes with 1 KB blocks. It writes ImageDisk (`.imd`) files with a fixed header (so each
density has one size), gives bare sectors to Greaseweazle (`occ1.sd`, `occ1.dd`), and copies system tracks from the
owner's disk (`OSBORNE_SYSTEM_DISK`), in which case the program is `AUTOST.COM`. The runner is `mame-osborne1` in
`MachineRunners.cs`. See [the platform page](platforms/osborne-1.md) for what has not been run.

## Atari ST and STE

`Platforms/Source/AtariSt.cs` holds the platform (`atari-st`): four profiles (ST and STE, colour and monochrome) and the
templates. `Toolchains/AtariStToolchain.cs` builds with `m68k-atari-mintelf-gcc` (`-m68000 -std=gnu99`); the packaged
compiler does not search its `sys-root`, so the build passes `-isystem`, `-B` and `-L`, and adds `-lgem` when a source
includes `<gem.h>`. `Emulators/HatariRunner.cs` passes absolute paths only (Hatari stops at a console prompt otherwise)
and starts a window at zoom 1. `Toolchains/AtariStDisk.cs` writes the FAT12 image and the MSA packing.

Runtime files under `Platforms/Source/Games/`: `st_system.h` (screen, palette, IKBD joystick and mouse vectors, ROM
font), `st_sound.h` (YM2149, STE DMA), `retro_gfx_atarist.c` (low resolution backend of `retro_gfx.h`: a software
double buffer in the ST's word-interleaved planes), `retro_game_atarist.c` (text backend, both monitors),
`mars_st.h` and `mars_st1.c` (Mars Conquest colour and native monochrome). `Apps/ss_term_st.c` is the spreadsheet's
VT52 terminal; the word processor uses `WP_TERM_VT52` in `wp_cpm_main.c`.

`PortableGameTemplate.Fits` offers no graphical game on a monochrome profile except Mars Conquest. A new game with a
dedicated 1-bit edition must be added there. `EditorLayouts.Capabilities` drops the Palette editor for monochrome
profiles (`EditorLayoutTests.AtariStEditorsFollowTheProjectAndTheMonitor`). `AtariStTests` builds every template for
every profile when `ATARI_GCC_HOME` points to the compiler (about ten minutes).

## Acorn Archimedes, Risc PC and A7000

`Platforms/Source/AcornComputers.cs` registers `archimedes` (26-bit) and `riscpc` (32-bit). `PlatformFamily.Base("riscpc")`
is `archimedes`, so editors, palette, sound chip (`vidc`) and game backends are shared.

- Runtime (`Platforms/Source/RiscOs`, embedded): `riscos_crt0.s` (AIF-style header at &8000, the word at &30 is 26 or 32),
  a freestanding C library (`riscos_libc.c`, `libc/*.h`), `riscos_screen.c` (256-colour canvas), the backends
  `retro_gfx_riscos.c` and `retro_game_riscos.c`, the Wimp toolkit, the console window and `ss_term_riscos.c`.
- Programs are compiled with `-Dmain=cms_main` (a function called `main` would pull in the compiler's own start-up).
  Registers for a SWI are loaded after any function call, because a call may change them.
- Build (`Toolchains/AcornToolchain.cs`): one WSL script compiles with `-mcpu=arm2|arm3 -mapcs-26` or
  `-mcpu=arm610 -mapcs-32` and links with `drlink -bin -base 0x8000`. `AcornPackage` writes `!Name/` and `AdfsImage`
  the 800 KB ADFS D disc (old map, new directories).
- Runners (`Emulators/AcornRunners.cs`): ArcEm gets `FloppyImage0` and a CMOS copy that boots the floppy; RPCEmu gets
  the application in HostFS, a boot task and a CMOS file that boots HostFS.
- Tests: `AcornTests`. Set `CMS_RISCOS_BUILD` to a folder (and `RISCOS_GCC`) to build every template with the real
  compiler.

## Desktop windows (GEM and Wimp editions)

`Platforms/Source/Desk/` is a small C library for one window on a native desktop, usable by any C program:
`desk.h` with `desk_gem.c` (Atari ST/STE; AES, VDI, gemlib) and `desk_wimp.c` (RISC OS 3.1 and 5). It gives a titled
window with close and move (GEM also sizer, full box and vertical slider; Wimp a scroll bar and size icon), pull-down
menus (GEM menu bar with `evnt_multi`; Wimp icon bar icon and menu with `Wimp_PollIdle`), key, click, drag, menu,
resize, scroll and file-drop events, text and rectangles, an indexed 16-colour canvas, dialogs, file names and simple
sound. A draw handler paints the work area; the library walks the rectangle list and clips. A program uses it like this:

```c
static const desk_item file_items[] = { { "Quit      ^Q", 1 }, { 0, 0 } };
static const desk_menu menus[] = { { "File", file_items }, { 0, 0 } };
desk_draw_handler(draw);
if (desk_open("Title", menus, 0, 0, 0)) return 1;
while (running) { desk_wait(&event, -1); /* DESK_KEY, DESK_CLICK, DESK_MENU, DESK_QUIT ... */ }
desk_close();
```

Built on it: `retro_gfx_desk.c` and `retro_game_desk.c` (the backends of the windowed games), `wp_desk.c` (on
`wp_core`) and `ss_desk.c` (on `sheet.c`). `DesktopEditions.cs` offers them as templates with the suffix `+win` on
`atari-st`, `archimedes` and `riscpc`: a windowed game is the normal project with `retro_gfx_atarist.c` /
`retro_gfx_riscos.c` (or the `retro_game_*` text backend) exchanged for the desk backend, so games, assets and editors
are the same. The `#define RETRO_*` switches at the top of the replaced backend are kept. A new function in
`retro_gfx.h` or `retro_game.h` must be added to the desk backends too.

Notes:

- GEM colour: the canvas owns the 16 hardware colours while the program runs (0 stays white and 15 black for the
  desktop) and restores them on exit. In a 320 x 200 desktop the menu and title bars leave less than 192 lines, so the
  last line of some text rows is left out. Monochrome draws the canvas 512 wide (text games 640) with an ordered dither.
- GEM windowed games have no joystick (the desktop owns the port). `desk_gem.c` needs `st_sound.h`; the build adds
  `-lgem` because the source includes `<gem.h>`.
- Wimp: the canvas is a 256-colour sprite plotted with scaling through a ColourTrans table (the source palette is
  passed explicitly; a 16-colour desktop reduces the colours, mostly to greys). Closing a game's window
  pauses it on the icon bar. There is no file selector: a name panel in the window, or drag a file onto the window.
- Macintosh needs no separate editions: `retro_gfx_mac.c` and `retro_game_mac.c` run in a window with an Apple and a
  File menu. The 1-bit native editions (Mars Conquest, the flight games on the Plus, SE and Classic) stay full screen,
  as the 1-bit rule requires.

## Atari Lynx

`Platforms/Source/Lynx.cs` holds the platform `lynx` with its one profile, the list of offered games and the build plan
(`cl65 -t lynx`, `-Ors`; `-Oi` makes cc65 2.19 emit an out-of-range branch). cc65 supplies the start-up code, the
encrypted boot loader and the 64-byte `.lnx` header.

| File | Content |
|---|---|
| `Games/retro_gfx_lynx.c` | The `retro_gfx.h` backend: Suzy sprites, a retained tile map, text, rectangles and sprites, the buttons as key events, two Mikey channels for sound. |
| `Source/LynxProject.cs` | `lynx_view.h` (how each game maps onto 160 x 102), key defines, on-screen legends and two cheaper map loops. A replacement whose source line is gone throws. |
| `Source/LynxArt.cs` | The default palette and the generated `lynx_palette.h`. |
| `Source/LynxCartridge.cs` | `.lnx` header check and the headerless `.lyx` ROM. |
| `Assets/LynxSpriteExporters.cs` | Literal four-bit Suzy data for the Sprites and Tiles editors. |
| `Emulators/RetroArchRunner.cs` | Starts RetroArch with the Handy core. |

The console has no tile map hardware, and drawing a whole field of tiles takes about ten video frames. The backend
therefore keeps, for each of the two screen buffers, a bit per cell that is out of date and the places of the sprites,
and draws everything only after a camera move, a changed rectangle or a new screen. A game that redraws unchanged cells
costs almost nothing; one that clears the screen every step does not profit. Tests: `LynxPlatformTests`.

## Sega Mega Drive

`Platforms/Source/MegaDrive.cs` holds the platform `megadrive` (profiles `megadrive-ntsc`, `megadrive-pal`), the offered
games, the build plan and `md.cmdata` (`MegaDrivePalette`).

| File | Content |
|---|---|
| `Source/MegaDrive/md_crt0.s`, `md.ld` | 68000 vectors, SEGA header, security write, RAM set-up; ROM at 0, work RAM at `$FF0000`, stack below `$FFFE00`. A `main` that returns starts again. |
| `Source/MegaDrive/retro_gfx_md.c`, `retro_md.h` | The `retro_gfx.h` backend: VDP patterns, hardware sprites, name table shadow copied in the vertical blank (polled, no interrupts), three-button pad as key events, PSG sound. The file comment gives the VRAM map. |
| `Source/MegaDrive/md_libc.c` and headers | The freestanding C library subset. |
| `Source/MegaDriveProject.cs` | Key defines and on-screen legends (reuses the NES wording). A replacement whose source line is gone throws. |
| `Toolchains/SgdkToolchain.cs` | One `gcc` run (with `libgcc.a`, without `libmd.a`) and `objcopy`; the compile, assemble and link steps of SGDK programs. |
| `Source/MegaDriveSgdk.cs`, `Source/MegaDrive/sgdk_main.c` | SGDK programs: detection (`genesis.h`), the template, the generated `res/*.png` and `src/tune.h`, the build plan. |
| `Toolchains/JavaRuntime.cs` | Finds Java for rescomp (`JAVA_HOME`, `.local-tools/java`, `PATH`). |
| `Toolchains/MegaDriveRom.cs` | Pads the ROM and writes titles, end address, region and checksum. |
| `Assets/MegaDriveArtExporter.cs` | 4-bit pattern export of the Sprites and Tiles editors. |
| `Emulators/BlastEmRunner.cs` | Starts BlastEm with a 640 x 480 window and the profile's region. |

Sprite pixels of logical black use a second copy of each tile and palette lines 1..3, because colour 0 of a sprite is
see-through.

A project is an SGDK program when a `src/*.c` file includes `genesis.h` (`MegaDriveSgdk.IsProject`); the same test drives
the build plan, the generated assets, the game layer of the workspace and the editor layout (Sprites, Data, Sound). Its
build is: rescomp for each `res/*.res` (output in `build/res/`), assemble it; compile SGDK's `rom_head.c` to
`build/out/rom_head.bin`; assemble SGDK's `sega.s` (from `build/`, because it includes that file by relative path);
compile and link the sources with `libmd.a`, `libgcc.a` and SGDK's `md.ld`; `objcopy`; `MegaDriveRom.Finish`. Link-time
optimisation is off. Tests: `MegaDrivePlatformTests`, `EditorLayoutTests`.

## Nintendo NES

`Platforms/Source/Nes.cs` holds the platform `nes` with the profiles `nes-ntsc` and `nes-pal`, the list of offered games
and the build plan (`cl65 -t nes -C build/nes.cfg`, `-Oirs`, `-DNES_PAL=1` for PAL).

| File | Content |
|---|---|
| `Source/Nes/nes_crt0.s`, `nes.cfg` | Own start-up code, NMI handler and memory map: NES 2.0 header (mapper 1, 32 KB PRG, 8 KB CHR-RAM, 8 KB PRG-RAM), C stack `$0500`-`$07FF`, variables in PRG-RAM. |
| `Games/retro_gfx_nes.c`, `retro_nes.h` | The `retro_gfx.h` backend: CHR-RAM tiles, a name table shadow with a queue drained in the NMI, hardware sprites, controller as key events, APU sound. |
| `Source/NesArt.cs` | `nes.cmdata` (colours and palettes), the generated `nes_palette.h`, art reduction and validation. |
| `Source/NesProject.cs` | What a NES project changes in the shared sources: key defines, on-screen legends, cheaper map drawing. A replacement whose source line is gone throws. |
| `Source/NesCartridge.cs` | iNES reader and EPROM export. |
| `Assets/NesSpriteExporters.cs` | CHR export of the Sprites and Tiles editors. |
| `Emulators/MesenRunner.cs` | Starts Mesen. |

Frame budget: the NMI writes at most 40 changed cells; a larger change repaints with rendering off. The CPU, not the
video, limits the action games, which call `retro_gfx_present()` once per game step. To add a bank-switched board,
change `nes.cfg`, the MMC1 setup in `nes_crt0.s` and `NesCartridge` together. Tests: `NesPlatformTests`.

## Sega Master System and Game Gear

`Platforms/Source/Sega.cs` holds the platforms `sms` (profiles `sms-ntsc`, `sms-pal`) and `gamegear`, the offered games
and the build plan (`zcc +sms [-subtype=gamegear] --smslib -compiler=sdcc -SO3 -create-app`).

| File | Content |
|---|---|
| `Games/retro_gfx_sega.c`, `retro_sega.h` | The `retro_gfx.h` backend on SMSlib: tiles, a name table copy flushed at vertical blank, a glyph cache for coloured text, hardware sprites, pad as key events, SN76489 sound. |
| `Source/SegaArt.cs` | The default palettes and the generated `sega_palette.h`. |
| `Source/SegaProject.cs`, `SegaGameGear.cs` | What a Sega project changes in the shared sources: key defines, on-screen legends and the 20 x 18 layouts. A replacement whose source line is gone throws. |
| `Source/SegaCartridge.cs` | Header check, region byte and EPROM export. |
| `Assets/SegaTileExporters.cs` | Four-plane export of the Sprites and Tiles editors. |
| `Emulators/MesenRunner.cs` | Starts Mesen (one runner per Sega platform). |

The build checks that code, constants and initial values fit in 32 KB and that the variables end 768 bytes below the top
of the 8 KB of RAM. appmake writes the cartridge as `<name>.sms` or `<name>.gg`; the `<name>.bin` beside it is only the
raw code. `--smslib` is required: it links SMSlib's interrupt handler. To add bank data, use
`#pragma constseg BANK_nn` and `SMS_mapROMBank(nn)`. Tests: `SegaPlatformTests`.

## MSX1 and MSX2

`Platforms/Source/Msx.cs` holds the one platform `msx` with the profiles `msx1`, `msx1-disk`, `msx2` and `msx2-disk`
and the build plan (`zcc +msx -subtype=rom|msxdos -compiler=sdcc`, `-DRETRO_MSX2=1` for the V9938). The runtime is our
own: `retro_msx.h` (VDP, PSG and PPI ports), `retro_msx_keys.h` (keyboard matrix), `retro_gfx_msx.c` (screen 2 with
hardware sprites on MSX1; screen 5 with the command engine on MSX2) and `retro_game_msx.c` (40-column text). No BIOS
calls are needed. `Toolchains/MsxDisk.cs` writes the FAT12 image, `Emulators/OpenMsxRunner.cs` starts openMSX and
`Assets/MsxSpriteExporters.cs` converts editor pictures to VDP data. Tests: `MsxPlatformTests`.

## Game Boy

`Platforms/Source/GameBoy.cs` holds the platform `gameboy` (profiles `gb` and `gbc`; the Color build adds `-Wm-yC -DGB_COLOR` and reads the `gbc_` pictures), its templates and the build plan.
`Source/GameBoy/` has the runtime (`retro_gb.c`: tiles, sprites, window status line, pad, sound registers, save RAM),
one `gb_<game>_main.c` per game on the portable `*_engine.h` rules, and the pictures. `Assets/GameBoyArtExporter.cs`
turns `.cmsprites` into 2bpp tile data in a switched bank (`gb_art.h`, `gb_art.c`), `Toolchains/GbdkToolchain.cs` calls
`lcc` (it clears `INCLUDE`, which other compilers set and SDCC would read), `Toolchains/GameBoyCartridge.cs` reads the
header and writes the EPROM files, and `Emulators/SameBoyRunner.cs` starts SameBoy. Tests: `GameBoyPlatformTests`
(the build theory is skipped when GBDK is not installed).

## Video recording (`Video/`)

`DosboxRecorder` writes a DOSBox 0.74 configuration (Sound Blaster 16, no other sound source, `cycles=max`), starts
DOSBox and drives it with window messages, so it needs no keyboard focus: `WM_ACTIVATE` first (SDL drops keys
otherwise), then Ctrl+Alt+F5, DOSBox's capture, around the recording. `FfmpegArguments` joins the ZMBV AVI files,
cuts the lead-in, upscales 4:3 and encodes H.264 and AAC. `VideoSound.Require` then fails a video without an audio
stream or with only silence. A recorder for another machine should end with the same check. The UI is
`RecordVideoWindow` (`MainWindow.Video.cs`), shown for PC projects only.

## Downloadable images (`tools/ExportOutput`)

`output/<platform>/<example>/` holds the disk, cartridge or tape image of every wizard template, with `thumbnail.png`
and `README.md`. The files are generated; do not edit them by hand. Rebuild them after changing a template or a
runtime:

```
dotnet run --project tools/ExportOutput -c Release -- <repository> <work folder> [platforms] [examples]
dotnet run --project tools/ExportOutput -c Release -- <repository> --index
```

`platforms` and `examples` are comma lists (`*` for all platforms). The tool creates each project as the wizard does,
builds it with the same plan the IDE uses (compiler folders from Tools > Options or `CC65_HOME`, `GBDK_HOME` and the
like), and writes the image with `ProjectDiskImage`. A game with a graphical and a text edition is published as the
graphical one; an example that does not fit the preferred profile is built for the next one.

Only what this project builds may be published. The tool refuses to run while an MSX-DOS, CP/M or Osborne system
disk is configured, and the Apple II disk is a new, empty ProDOS volume (no `PRODOS`, `BASIC.SYSTEM` or boot blocks)
instead of the copy of AppleWin's disk that Build & Run uses. Thumbnails come from our own captures in `docs/images`;
an example without one gets a title card.

### Recorders without a window

`ViceRecorder` (C64, C128, C64 Ultimate) runs a program twice, identically: once with VICE's WAV writer as its sound
output, and once stopped at every player interrupt through the binary monitor, which hands over each picture. The video
starts at the song's first note. `LibretroRecorder` is its own front end for a libretro core (used with `puae` for the
Amiga, with the user's own Kickstart ROMs): it takes pictures and samples straight from the core. A core keeps global
state, so one process records one video. Neither opens a window or plays sound, and both check the result with
`VideoSound`. Run > Record Video uses them for the music tracker projects: `TrackerRecording` builds the request for the
project's machine, and `RecordVideoWindow` takes it as a `MachineRecording`. Other C64, C128 and Amiga programs are not
offered: the VICE recorder follows the tracker's player interrupt, and both videos start at the first sound.

## Tool installer script

`scripts/windows/install-tools.ps1` is a Windows PowerShell 5.1 script. It shows a disclaimer and exits unless the user types `I AGREE`; there is no bypass switch. Each component is an entry in the `$core` (plain download) or `$optional` (winget, WSL) table with a `Setting` (the id of a `ToolDirectoryCatalog` entry), a `Check` that finds the installed folder, and an `Install` block. After installing it merges `ToolPaths` in `settings.json` (honouring `CLASSICSTUDIO_DATA_DIR`, with a timestamped backup). A new tool therefore needs a catalogue entry in `ToolDirectories.cs`, a component entry, setup instructions in the [platform guide](installing-tools.md#platforms), and, when it needs licensed media, a paragraph in [roms-and-media.md](../docs/roms-and-media.md). `InstallToolsScriptTests` checks that every `Setting` id exists in the catalogue. The installer never downloads ROMs or system disks.

## Template previews in the New Project wizard

`TemplatePreviews` (Core) maps a platform id and template id to a screenshot under `docs/images` (`overview/<game>-<platform>.png`, `apps/...`); `NewProjectWindow` shows it under the description on the template page. The images are copied to the IDE's `Previews` folder by the App project (`Content` items), and the lookup also finds `docs/images` in a source checkout. A new example game or desktop template adds its slug to `TemplatePreviews.Games` (or the desktop table) and its captures to `docs/images`; `TemplatePreviewTests` checks the mapping.

The About box shows the git commit the IDE was built from (`git describe --always --dirty`, stamped as the `GitCommit` assembly metadata by the `StampGitCommit` target in the App project; "unknown" without git, a `-dirty` suffix for uncommitted changes) instead of a version number. Menu dropdowns open left-aligned below their header even when Windows' menu-drop alignment setting is on (`App.AlignMenuDropdownsLeft`).

## Help viewer (HTML, Mermaid)

The help window shows a topic with WebView2 when the runtime is installed: `HelpIndex` keeps each topic's raw Markdown (`HelpTopic.Markdown`, sliced at level 2 and 3 headings outside code fences), `HelpHtmlView` converts it with Markdig (advanced extensions, raw HTML allowed), and a bundled `mermaid.min.js` (extracted to `%LOCALAPPDATA%\ClassicStudio\help-cache`, mapped to a virtual host) draws ```` ```mermaid ```` blocks per diagram, with an error box for a diagram that fails. Images load from the checkout's `docs` folder through a second virtual host; link clicks are posted back and resolved by `HelpIndex.ResolveLink`. Without WebView2 the plain FlowDocument viewer is used. The smoke test (`--smoke-test`) opens a topic with diagrams and fails when none are drawn or one reports an error.

**Current state.** Mars Conquest, Thistle Raid, Lantern Reach and every portable game on `retro_gfx.h` except HCM follow
this rule. HCM still draws its pictures from the colour art on Hercules and 1-bit Macintoshes; native art for it is open
work. None of the native screens has been checked in an emulator yet; they are tested with the host backend and compiled
with Open Watcom and Retro68.

### Native 1-bit art for a portable game

`retro_gfx_mono_picture()` registers a native bitmap for a block of tile ids; the first call switches the Hercules or
compact Macintosh backend (and the host backend built with `-DRETRO_HOST_MONO=1` or `=2`) to `retro_mono_canvas.h`:
the whole screen, the 32 x 24 logical grid in cells of 16 x 14 (Macintosh) or 22 x 14 (Hercules) pixels, with tiles,
text, fills, frames, lines and sprites drawn at native pixels; a picture can carry a mask, so sprites cover only their
own shape. A colour Macintosh ignores the call (its high-resolution editions use the colour art instead). The pictures of each game are lists of shapes in
`MonoGameArt.Pictures.cs` that are rasterised separately at both sizes (not scaled from the colour art). `MonoGameArt`
writes them to `<game>_mac.cmsprites` and `<game>_herc.cmsprites` (0 black, 1 lit, 2 transparent) and exports
`mono_art.h`; the DOS and Macintosh builds export it again from the edited datasets. To add a game: give `MonoGameArt`
its pictures in tile id order, include `mono_art.h` under `RETRO_GFX_MONO_ART` in the game header, call
`mono_art_register()` after the colour art is defined, a leading `~` in the shapes mirrors a picture, `retro_gfx_mono_active()` lets a game pick other fill colours for
the 1-bit screen (Sunset Circuit does), and add it to `MonoScreenTests`, which fails on a cell that has
no picture.

### Native colour art for high-resolution screens

`MonoGameArt.AmigaHires.cs` draws the same shape lists at 16 x 16 pixels per cell, with a colour string per picture
(`HiresColours`: an optional `=X` background, then one hex digit per shape). A project gets `<game>_hires.cmsprites`
(colours 0..15 and 16 = transparent) and `hires_art.h`; `mono_art.h` includes it, so the games use their existing
`mono_art_register()` hook. `retro_gfx.h` switches the hook on under `RETRO_HIRES`, which the project conversion writes
on top of that header;
`retro_gfx_native_picture()` registers one byte-per-pixel art for a block of tile ids, after which
`retro_gfx_define_tile()` leaves those ids alone. The Amiga window backend implements it under `RETRO_HIRES` (16 x 16
cells, a Scale2x-smoothed font, native lines). The Atari ST monochrome full-screen backend
(`retro_gfx_atarist.c` under `RETRO_ST_MONO`) reuses the Macintosh 1-bit art through `retro_mono_canvas.h`
(640 x 400). `retro_wb.c` under `RWB_HIRES_SCREEN` opens a 640 x 512 interlaced public
screen when the Workbench is lower. Another backend can reuse the art by implementing that one function; `HiResEditions.OffersGame` says which games
such an edition may offer. The art arrays carry `RETRO_ART_FAR`, which keeps them out of DGROUP in 16-bit DOS programs.

DOS VGA 640 x 480 (profile `dos-80386-vga-hires`): `HiResEditions.ConvertDosGame` replaces the content of
`retro_gfx_dos.c` with `retro_gfx_dos_hires.c` (the file name stays, `build.bat` looks for it), splicing in the palette
and font and the keyboard and sound code of the standard backend. The backend draws into four plane buffers of 24 KB in
far memory and copies the changed cells to mode 12h.

Colour Macintosh 640 x 480 (profiles `mac-ii-68k`, `mac-ii-16in-68k`, `mac-lc-iii-68k`):
`HiResEditions.ConvertMacGame` defines `RETRO_HIRES` in `retro_gfx.h`; `retro_gfx_mac.c` then keeps a 512 x 384 frame
(cells of 16 x 16, a Scale2x font) and shows it unscaled. `MacHiResTests` builds every such game with Retro68 when
`CMS_MACHIRES_BUILD` names a folder.

Risc PC and Archimedes 640 x 480 (profiles `riscpc-hires`, `arc-a440-vga`; `ArcEmRunner.PatchCmos` sets the VGA monitor
type): `HiResEditions.ConvertRiscOsGame` defines `RETRO_HIRES` in `retro_gfx.h` and
`riscos_screen.c`; `retro_gfx_riscos.c` then draws a 512 x 384 canvas shown unscaled in mode 28, and `SourceBuildPlan`
gives the program a 1.5 MB slot. For screenshots of RPCEmu, use `PrintWindow` for a static screen and a screen copy of the topmost window
(`CopyFromScreen`) for an animated one: `PrintWindow` can return black while the emulated screen is being redrawn.

## Portable LVGL (cs_gui)

LVGL 8.3 is kept once, in `platforms/dos/runtime/third_party/lvgl-v8.3`, and used by reference everywhere.
`platforms/lvgl/cs_gui.h` is the common C interface for programs on every machine except DOS (which keeps its
FreeRTOS `gui.h`):

| Function | Meaning |
|---|---|
| `cs_gui_open()` | Display, input and LVGL; 0 on success. |
| `cs_gui_screen()` | The screen to create widgets on. |
| `cs_gui_step()` | One turn of input, timers and drawing; 0 when the program should end. |
| `cs_gui_quit()` / `cs_gui_close()` | Ask to end / give everything back. |
| `cs_gui_is_mono()` | 1 on a 1-bit display. |
| `form_create(screen)` | Provided by the program (the designer generates it); `form_ready()` follows. |

`cs_gui_main.c` is the usual `main()`; a project with its own `main()` is built without it.

| Driver | Machine |
|---|---|
| `platforms/lvgl/cs_gui_st.c` | Atari ST/STE full screen |
| `platforms/lvgl/cs_gui_riscos.c` | RISC OS full screen (320 x 256) |
| `platforms/lvgl/cs_gui_desk.c` | GEM and Wimp window, on `desk.h` |
| `platforms/amiga/runtime/amiga_gui.c`, `amiga_gui_wb.c` | Amiga custom screen, Workbench window |
| `platforms/mac/runtime/mac_gui.c` | Macintosh window or full screen |

`cs_gui_theme.c` sets LVGL's mono theme with an 8-pixel bitmap font on 1-bit displays, and the form generator swaps
its white-on-black colours for black-on-white there. `platforms/lvgl/lv_conf.h` configures the Atari and Acorn builds.
`Platforms/Source/LvglForms.cs` holds the templates (`lvgl-form`, `lvgl-form+win`), the source lists and the machine
filter; the Widget designer is offered to these platforms only for application projects.

Portability rules learnt while porting: the 68000 aligns 32-bit data to two bytes, so LVGL's heap needs
`__attribute__((aligned(4)))`; MiNTLib's default stack is too small; on big-endian 68k the RGB332 bits are
`BBGGGRRR` (always use the `lv_color_t.ch` fields); the old ARM ABI of GCCSDK rounds structures to four bytes, so
`-mstructure-size-boundary=8` is needed; drlink has no weak symbols (the Acorn build writes `form_stubs.c`) and no
`libgcc` (`cs_gui_arm.c` supplies the helpers); an LVGL program needs a `WimpSlot` of 1536 KB.

### LVGL support matrix

| Machine | LVGL | Full screen | Desktop window | How it was checked |
|---|---|---|---|---|
| Macintosh Plus, SE (1-bit, 68000) | yes, mono theme | yes | yes | both run in Basilisk II at 512 x 342, 1-bit (with a Color Classic ROM) |
| Macintosh colour 68k | yes | yes | yes | window run in Basilisk II (Color Classic) |
| Amiga 500 (OCS, 1 MB or more) | yes | no: needs Kickstart 2.0 | Workbench 1.3 window | window run in WinUAE |
| Amiga 1200 and other Kickstart 2.0+ | yes | yes | Workbench window | both run in WinUAE |
| Atari ST / STE, colour monitor | yes | yes (320 x 200) | GEM window | both run in Hatari with EmuTOS (ST; the STE profile not run) |
| Atari ST, monochrome monitor (1-bit) | yes, mono theme | yes (640 x 400) | GEM window | both run in Hatari with EmuTOS (ST; the STE profile not run) |
| Archimedes A440 (4 MB, ARM3) | yes | yes | Wimp window | both run in ArcEm |
| Risc PC / A7000 | yes | yes | Wimp window | both run in RPCEmu (Risc PC) |
| MS-DOS PC (Hercules, CGA) | yes (FreeRTOS runtime, as before) | yes | no desktop | unchanged |
| Archimedes A3000 (1 MB) | no | | | the program with its data needs more than 1 MB |
| Sega Mega Drive | no | | | 64 KB of work RAM and no desktop: not implemented |
| NES, Master System, Game Gear, Game Boy, Lynx | no | | | 8-bit CPU or a few KB of RAM (the Lynx has 64 KB) |
| Commodore 64/128/VIC-20/PET/Plus4, Apple II, Atari 8-bit, ZX Spectrum, CP/M, MSX, BBC Micro and the other 8-bit computers | no | | | LVGL needs a 32-bit C compiler and several hundred KB |

The example applications (`LvglExamples.cs`) are a control list in C# plus one C file each in
`platforms/lvgl/examples/`, embedded in the core assembly. The generator creates one screen child per control, in
form order, and each file uses that order in `form_ready()`. Layouts fit 320 x 170, the smallest window (Atari ST).
The platform classes add the file to the new project; on DOS it becomes `user_events.c`, with `user_app_init()`
calling `form_ready()`. To add an example, add its C file and an entry in `LvglExamples`; `LvglExampleTests` checks
that it is offered everywhere and fits.

RetroBASIC can use `cs_gui.h` on the Macintosh, the Amiga (screen or Workbench window), the Atari ST/STE, the
Archimedes A440 and the Risc PC/A7000. DOS has its own `gui.h` and does not implement `cs_gui`.

## Courses (`docs/courses/`)

The courses are plain Markdown, one folder per course. `CourseTests` keeps their code from going out of date. An HTML
comment before a fenced block says what the block is:

| Marker | Checked |
|---|---|
| `quote: path` | the block still occurs in that file |
| `program: group/file.c [dos] [ml] [rtos]` | host or DOS build; with `output:` (and `input:`) the printed text |
| `basic: name [c64]` | the RetroBASIC program is translated and built; its output is compared |
| `project: name template profile`, then `edit:` or `new:` | the project is created, changed and built |

An `edit:` marker is followed directly by two blocks, the text to find (exactly once) and its replacement. A new file
under `tests/` is compiled with gcc and run, and compiled with Open Watcom. DOS builds are skipped when the tools are
missing. Every course page names the author; see `docs/courses/LICENSE.md`.
