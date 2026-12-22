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

## 4. Build and run

**Run** selects the emulator for the platform (WinUAE, VICE, AppleWin, DOSBox-X or PCem, Mini vMac or Basilisk II).
**Build & Run** compiles with the platform's toolchain and starts the emulator. The toolchains and emulators are not
included; see [toolchain and emulator setup](toolchain-and-emulators.md). Game manuals are under `docs/games/`.

## 5. Editing assets

- **Sprites**: pick a format for the machine, draw, then *Save dataset* / *Load dataset*; *Export* writes C data for the
  platform's hardware format. Games from the wizard already contain their art in `assets/sprites`.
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
- **Map strategy**: hex or province maps for the strategy game.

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
