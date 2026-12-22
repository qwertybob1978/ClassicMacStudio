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
   On the Macintosh, desktop applications offer two templates families: System 7 controls (native dialogs) and
   **LVGL form**, a window built from LVGL widgets. The **Widgets** ribbon of an LVGL form lists the same groups as on
   DOS and the Amiga (controls, data, media, containers); drag them onto the form like any other widget.
   *Build & Run* compiles LVGL with Retro68 and starts the form in Mini vMac (Plus and SE) or Basilisk II (colour
   Macs); File > Quit (Command-Q) or the close box leaves it. *Build & Test* is only for System 7 forms.
5. Choose the project file name. The IDE creates the workspace folders described below.

## 2. The workspace

```
MyGame/
  MyGame.cmideproj     project file
  src/                 your code and generated headers (main.c, engine, backend)
  assets/data/         tables (.cmdata) and strategy maps (.cmhex)
  assets/sprites/      sprite datasets (.cmsprites)
  assets/tiles/ charsets/ palettes/ animations/ entities/ sound/ maps/   (only the kinds the game can use)
  assets/rules/ scenes/ tracks/                                           (puzzle/board/card rules, adventure scenes, racing tracks)
  assets/tests/        game control scripts (.cmtest) made by the Tests pane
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
| Grid puzzle game | Rules, Sprites, Tiles, Palette, Data, Sound |
| Board or card game | Rules, Sprites, Palette, Data, Sound |
| Graphic adventure | Scenes, Sprites, Palette, Data, Sound |
| Racing game | Track, Sprites, Palette, Data, Sound |
| Text or character game (C64, Apple II, Amiga) | Charset, Tiles, Palette, Data, Sound |
| Turn-based sports, management game | Sprites, Palette, Data, Sound |
| Map strategy game | Sprites, Palette, Data, Sound, Map strategy |
| Real-time action game | Sprites, Tiles, Palette, Data, Animation, Entities, Sound |

Every game also shows the **Tests** pane (below the editors, see section 7); applications do not.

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
  platform's hardware format. Games from the wizard already contain their art in `assets/sprites`; the Sprites tab loads it when you open the project.
- **Data**: edit tables (levels, teams, goods) in a grid; *Validate* checks them (the Depot Shift level pack is solved
  by a search). The game's headers are generated from the table.
- **Sound**: a tracker for the platform's sound chip (SID, Paula, OPL, speaker, Mac snd). Two buttons fill the song
  quickly:
  - **Test tune** replaces the song with the built-in original eight-bar tune, reduced to the voices of the selected
    chip (SID 3, AY 3, Paula 4, PC speaker 1, Apple II speaker 1, Mac 1, OPL 8). Use it to check that the chip, the
    sound card and the player work on a machine before you compose.
  - **Import MIDI/MOD** reads a Standard MIDI File (type 0 or 1) or a ProTracker module (4, 6 or 8 channels). Notes are
    rounded to rows (4 rows per beat), placed on the chip's voices and moved by whole octaves into its range. When more
    notes sound at once than the chip has voices, the note with the lower priority is dropped (priority = loudness,
    plus a bonus for high notes and long notes, so the melody survives). MIDI percussion (channel 10) is skipped and
    tempo changes only change the row timing. For a MOD the sample names, loops and volumes become instruments (Paula
    plays the real samples); slides, vibrato and Bxx jumps are not imported. The status line lists what was dropped.
  Both replace the current patterns and instruments (Undo restores them) and keep your sound effects. Use
  **Save** to keep the result as a `.cmsound` file.

![Sound tab with the C64 test tune](images/sound-import.png)
### The Music designer (Sound editor)

![The Music designer for a C64 project: pattern grid, Music ribbon tab, Instruments, Music Inspector and Mixer](images/music-designer-c64.png)

The Sound editor is a designer like the Form and Flow designers. While its document is the active one, the **Music** ribbon
tab appears and three panes open around the tracker; when you switch to another editor they close again.

- **Document.** A large pattern grid (channels are columns, rows are lines: note, instrument, volume, effect letter and
  parameter) with the pattern selector, the row count and the **order list** (pattern numbers in play order) above it.
  The tabs *Piano roll* and *Waveform* show the selected pattern as coloured notes (one colour per channel) and as the
  rendered waveform of the chip model.
- **Music ribbon tab.**
  - *Transport*: Play (whole song), Pattern, Stop, **Loop**, **Entry** (piano keys write notes; off = they only play),
    **Step** (rows the cursor advances after an entry, 0-8), BPM +5 / -5.
  - *Edit*: Undo, Redo, Cut, Copy, Paste, transpose +1 / -1 / +12 / -12, **Fade** (linear volume between the first and last
    note of the selection) and Clear.
  - *Pattern*: Add, Duplicate, Clear, Insert row, Delete row and Rows +4 (any length 1-64 in the Rows box).
  - *Song*: Import (MIDI or MOD), Test tune, Load, Save, export format and Export, SID (builds the C64 `.prg`/`.sid`).
  - *Instruments*: New, Clone, Preview and Chip preset (rebuilds every instrument for the chosen chip).
  - *MIDI keyboard*: see below.
- **Music Inspector** (right): song properties (name, sound chip, sound card, tempo, speed, generic synth), the selected
  instrument with the editor of the chip (SID registers and filter, OPL operators, Paula sample, AY, speaker, Mac snd), the
  effects the chip implements, the MIDI settings and the sound-effect editor.
- **Instruments** (left, next to Project): the list of instruments with New / Clone / Delete / Play, and a preview of the
  envelope (or the Paula sample).
- **Mixer and keyboard** (bottom): per channel Mute, Solo and a 0-15 fader, and an on-screen piano. Clicking a key plays it
  and, with Entry on, writes it at the cursor. The mixer state is saved in the `.cmsound` file.
- **Window menu**: Music Inspector, Instruments and Music Mixer and keyboard can be shown or hidden by hand; Window >
  Layout resets, saves and loads the arrangement as for every other editor.

Keyboard entry: Z-M and Q-P are piano keys, F1-F8 set the octave, arrows move, Tab changes channel, hex digits fill the
instrument, volume and parameter columns, letters fill the effect column, Del clears, Ins inserts and Ctrl+Del deletes a
row, Ctrl+C/X/V copy, cut and paste, Ctrl+Up/Down transpose, Ctrl+I fades the volume, Shift+arrows select, Space plays.

![The Music designer for an Amiga project (Paula samples)](images/music-designer-amiga.png)

![The Music designer for a DOS project (PC speaker, OPL cards); the dark theme with the piano roll](images/music-designer-dos.png)

![Dark theme, piano roll view](images/music-designer-dark-piano-roll.png)

#### Recording from a MIDI keyboard

The MIDI input uses the Windows multimedia API; any class-compliant keyboard or a virtual MIDI port works. Choose the
device in the *MIDI keyboard* group of the Music ribbon tab or in the Music Inspector (Rescan looks again; a keyboard that
is plugged in or removed while the editor is open is noticed within two seconds). With no device the controls are disabled
and the tooltip says so. The settings are kept per user.

- **Live play and step entry.** Notes you play sound through the chip model of the preview. With *Step entry* on they are
  written at the cursor and the cursor advances by the Step value; the notes of a chord go to the next channels of the same
  row; key velocity sets the volume column; releasing the keys writes OFF in the next empty cell. Program change n selects
  instrument n. Optionally CC 7 sets the volume of the cursor channel and CC 20-27 mute channels 1-8.
- **Recording.** *Record* plays a count-in (none, 1, 2, 4 or 8 beats, with a click), then the selected pattern or the whole
  song (Record into) with an optional metronome while you play. Notes are quantised to 1, 2 or 4 rows; polyphony is spread
  over the chip's voices with the same priority rules as the MIDI import (the highest and longest notes survive, extra
  voices are dropped and the status line says how many); the sustain pedal holds releases; the mod wheel writes a vibrato
  effect where the chip has one. *Overdub* keeps the existing notes, *Replace* clears the recorded range first. The
  take is one Undo step. Latency (ms) shifts the played times. While recording you hear the song and the click, not
  your own keys; pitch bend is not recorded.
- The activity light next to the device blinks with every message.

- **Map strategy**: hex or province maps for the strategy game.
- **Rules**: a pack of puzzle levels, board set-ups or a card deal. Pick the kind (Sokoban, Sliding tiles, Board, Cards),
  draw the levels as text and press *Check with solver*: every Sokoban and sliding-tile level is searched, an
  impossible level is reported and the shortest solution becomes the level's par. *Export C* writes the tables
  (`name.rules.h`); *Save* writes `assets/rules/name.cmrules`.
- **Scenes**: the rooms of a graphic adventure. Drag on the screen to draw a hotspot; set what Look and Use say, which
  item it Takes, which item it Needs and which scene it leads to (Goto). *Playthrough check* plays every room with every
  item you can get and lists rooms never reached, items never obtainable and hotspots that can never be used. Items and
  the screen size are in the JSON panel. Saves `assets/scenes/name.cmscene`; *Export C* writes `name.scene.h`.
- **Track**: a pseudo-3D racing circuit as a list of segments (length, curve, hill). The view shows the road ahead of
  the position slider and a plan of the lap. Roadside objects, checkpoints, rival cars, laps and road width are in the
  JSON panel. Saves `assets/tracks/name.cmtrack`; *Export C* writes `name.track.h`.
- **Charset** (C64, C128, Apple II, Amiga): the sheet of characters on the left, the selected character as a pixel grid
  on the right. Left click paints, right click erases; Commodore machines also have multicolour characters (choose the
  ink). The Apple II character is 7 pixels wide. *Export C* writes `name.charset.h` and a raw `name.chr` in the
  platform's bit order; *Save* writes `assets/charsets/name.cmchars`.

![Rules editor](images/editors/rules.png)
![Scenes editor](images/editors/scenes.png)
![Track editor](images/editors/track.png)
![Charset editor](images/editors/charset.png)

An editor that is not in your game's list (for example Scenes in a puzzle) can be added with **Window > Editors**; its
folder is created in the workspace the first time you save.

## 6. Tool directories (Tools > Options)

The IDE does not ship compilers, emulators, ROMs or disk images. **Tools > Options** lists one folder per third-party
tool or asset root: Retro68 and the WSL distribution, Open Watcom, FreeRTOS, MinGW, DOSBox-X, PCem and its ROMs, cc65,
VICE, Z88DK, AppleWin, AppleCommander, the CP/M system disk, WinUAE, the Amiga files, Mini vMac, Basilisk II and the Mac
ROM and disk image folder.

- Type a folder or press **...** to browse. Leave a row empty to use the tool's environment variable (for example
  `CC65_HOME`, `WATCOM`, `DOSBOX_X`) or the auto-detected default (`.local-tools` next to the IDE, the usual install
  folders).
- The order is always **setting, then environment variable, then default**.
- The dot shows the result: green = the folder holds the tool, red = the folder you typed is not valid (a red setting is
  skipped so a working environment variable still applies), grey = nothing found, blue = a path inside WSL that Windows
  cannot check.
- The folders are saved per user in `%LOCALAPPDATA%\ClassicMacStudio\settings.json`, never in a project, so a project
  can be shared without your machine paths.

![Tools > Options](images/tool-options.png)

## 7. Game tests (Tests pane)

The Tests pane plays your game by script and tells you whether each ending can still be reached. Use it after you change
art, data tables, levels or code.

1. Open a game project and choose **Window > Editors > Tests** (it is on by default for games). The bottom pane opens on
   the **Tests** tab.
2. Click **Generate all**. The list fills with one script per ending of the game: for example `cellar-chase-win` and
   `cellar-chase-lose`, `touchline-football-win`, `-draw` and `-lose`, or the four `watershed-strategy-` endings
   (`conquest`, `prosperity`, `capital-lost`, `year-limit`). A Depot Shift script solves every level with the shortest
   solution the level solver finds. Projects with a rules pack (Sokoban or sliding tiles) get a win script from the same
   solver, and a scene adventure gets one script per room that has no exit.
3. Click **Run all** (or select rows and **Run selected**). Each script is played headless: the IDE builds the game with
   gcc for the host (MinGW-w64 or any gcc on the path), feeds the keys frame by frame and checks the assertions. A row
   shows PASS, FAIL (with the failing assertion and the step it was checked after), SKIP (the host cannot play the
   script, for instance a mouse script or a scene adventure) or ERROR (the game did not build). Select a row to read its
   steps and assertion results on the right.
4. **Export to project** saves the scripts as `.cmtest` files in `assets/tests`; **Open script** opens a script's JSON in the
   code editor so you can edit steps and assertions. Saved scripts are listed again the next time you open the project,
   and **Run all** checks them without generating.

A script has steps (`Key` with the keys to press, one frame each; `Wait` idle frames; `Joystick`; `Mouse`; `Repeat`) and
assertions: a state value (`score >= 100`), the ending (`ending is win`) or text on the screen. Edit tuning data and the
scripts may fail on purpose: a win script for Canyon Strike stops winning when you make the boss tougher. That is the
signal to adjust the script, or the game.

Game tests need gcc. Without it the pane still generates and exports scripts; running them is skipped with a message.
The text variants of a game are tested through the graphical build of the same engine.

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
