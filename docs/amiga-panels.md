# Panels on the Amiga: design for the port

**Status: first stage built, the rest designed.** This document holds how [MS-DOS Panels](dos-multitasking.md), with
its Tracker and Tune Deck windows, comes to the Amiga 500 and Amiga 1200. `platforms/amiga/panels` builds a first
desktop (window manager, menu bar, mouse, keyboard, Task Manager, Control Panel, Clock, Calculator, Paula tones) that
runs on a stock 1 MB Amiga 500 (very slowly) and on an Amiga 1200 in WinUAE. It differs from the design below in one
point: instead of exec tasks it runs a small cooperative scheduler behind the FreeRTOS calls, inside one AmigaDOS
process, so the shared shell compiles unchanged. The IDE platform **Amiga Panels** builds a floppy that boots into it.
Still to do: a hardware editor in place of the settings text file, the other hardware settings, safe boot, File
Manager, games, Tracker and Tune Deck. The requirements:

1. The machine boots from a floppy or hard disk straight into the desktop; no Workbench step by the user.
2. All the hardware of the machine is supported and set in a Control Panel.
3. The same settings can be made in the IDE before the build, and there is always a configuration that works.

## Base decision: run on AmigaOS, not beside it

DOS offers no tasks and no drivers, so DOS Panels brings FreeRTOS and its own drivers. The Amiga's Kickstart already
has a preemptive kernel (exec) and drivers for every chip. The port therefore keeps AmigaOS running and replaces the
Workbench: the boot disk's `s/startup-sequence` starts `Panels`, which opens its own Intuition screen. A program of
Panels is an exec task, the lock around LVGL is a `SignalSemaphore`, and no FreeRTOS is linked. Taking over the
machine instead would mean writing disk, serial, keyboard and SCSI drivers that the ROM already has.

| Part of Panels | DOS | Amiga |
|---|---|---|
| Tasks, queues, lock | FreeRTOS | exec tasks, message ports, `SignalSemaphore` |
| Program interface | `dwm.h` | the same header; `dwm_shell.c`'s window code stays, its DOS calls move behind a small system layer |
| Screen | `dwm_video.c` drivers | an Intuition custom screen; LVGL draws chunky, `c2p.c` writes the bitplanes |
| Keyboard, mouse | BIOS, mouse driver | `input.device` events of the screen's window |
| Files | DOS calls | `dos.library` (tasks must be Processes to call it) |
| Settings | `DWM.CFG` | `S:Panels.prefs`, the same `key=value` lines |
| Sound | the DOS tracker's drivers | `audio.device` for tones, `modplayer.c` for music |

What exists already: the LVGL Amiga runtime (`platforms/amiga/runtime`: `amiga_gui.c`, `c2p.c`, `lv_conf.h`), the
boot media writer (`AmigaBootMedia`), the machine table (`AmigaGraphics.Machines`), the WinUAE runner and the
ProTracker replayer (`modplayer.c`).

**Kickstart 1.3 is the first risk.** The A500 profile uses it, and the present LVGL full-screen form fails on it (see
`docs/open-work.md`). The first stage of the port is to find and fix that failure; until then nothing else on
the A500 can be verified. Calls that need Kickstart 2.0 (`OpenScreenTags`, ASL requesters, `CreateNewProc`) must have
a 1.3 path (`OpenScreen`, own file window, `CreateProc`).

## Screens and memory

| Machine | Chipset, Kickstart, memory | Default screen | Choices in the Control Panel |
|---|---|---|---|
| A500 | OCS, 1.3, 512 KB chip + 512 KB slow | 640 x 256 PAL, 4 colours (2 planes) | 640 x 200 NTSC, 640 x 512 laced, 8 or 16 colours, 320 x 256 |
| A1200 | AGA, 3.1, 2 MB chip | 640 x 256, 16 colours | 640 x 512 laced, DblPAL, 256 colours, productivity 640 x 480 |

A 640 x 256 screen of four colours is 40 KB of chip memory, sixteen colours 80 KB. LVGL's 8-bit buffer lives in fast
or slow memory and only changed rows are converted. Programs' stacks, the songs' patterns and the windows share what
is left: an unexpanded 512 KB A500 is not a target (the build warns), 1 MB is the minimum, and music samples must be
in chip memory.

## Hardware support and the Control Panel

Each row is a page of the Control Panel, a set of keys in `Panels.prefs` and a field in the IDE. A device that is not
present is shown greyed with the reason.

| Hardware | Through | Settings |
|---|---|---|
| Display: OCS, ECS, AGA | graphics.library, intuition.library | screen mode, PAL/NTSC, colours, palette, overscan, position |
| Graphics cards (Picasso96, CyberGraphX) | their RTG modes, if the libraries are installed | mode and depth; off by default |
| Sprites | graphics.library | mouse pointer shape |
| Paula audio | audio.device; `modplayer.c` with CIA-B | volume, stereo separation, low-pass filter, event sounds |
| Keyboard | input.device, keymap.library | key map, repeat delay and rate |
| Mouse, joysticks, CD32 pad | input.device, gameport.device, potgo | speed, button swap, port use, joystick type |
| Floppy drives DF0-DF3 | trackdisk.device, dos.library | list, format, verify, drive click |
| IDE and SCSI hard disks, CompactFlash | scsi.device and dos.library volumes | volumes, free space; no partitioning |
| PCMCIA (A600, A1200) | card.resource, compactflash.device when installed | status |
| CD drive | the installed CD file system | status |
| Serial port | serial.device (RetroLink) | baud rate, handshake |
| Parallel port | parallel.device, printer.device | printer driver, test page |
| Real-time clock | battclock.resource, timer.device | time and date, 12 or 24 hours |
| Processor, FPU, caches | exec `AttnFlags`, `CacheControl` | information; instruction and data cache on the 68020 and later |
| Memory | exec memory list | information, chip and fast |
| Expansion boards | expansion.library `FindConfigDev` | list of Zorro boards with maker and product |
| Network | a bsdsocket stack if one is running | status only; Panels brings no stack |

Anything not listed is reported in the hardware list, not driven. "All hardware" is met by this table: the port is
done when every row has been exercised in WinUAE, and rows that WinUAE cannot show are marked untested.

## Tracker and Tune Deck

The window code of `app_tracker.c` and `app_deck.c` talks only to `dwm.h`, `dwm_music_ui.h` and `dwm_music.h`, so it
moves as it is once those exist on the Amiga. Behind `dwm_music.h` a second engine wraps `modplayer.c`, which already
plays ProTracker modules on Paula from a CIA-B interrupt, so music keeps time whatever the windows do.

- **Songs** are the same `assets/sound/*.cmsound` documents. The build writes each as a `.mod` into `Songs/` with
  `SoundTrackerExporters.BuildTrackerMod` after `ModTrackerProject.Arrange` (four channels); the three bundled
  modules are used as they are, with their credit.
- **Tracker** shows four channels, which fit 640 pixels, with period, sample and effect from `mod_cell`; the meters
  come from `mod_state.channel[]`. The view model needs a `music_cell_text(pattern, row, channel)` call so that the
  window no longer knows a cell's bytes: add it to the DOS engine first.
- **Tune Deck** keeps its layout; the spectrum is built from the channels' periods and volumes.
- **One sound at a time:** the engine allocates the four audio channels through `audio.device`; event sounds are
  dropped while music plays. The interrupt and channels are released on exit, on a program's end and from the trap
  handler.
- A song must fit in chip memory: the list shows the size and refuses one that does not.

## Preconfiguration in the IDE and the guaranteed working path

The **MS-DOS Panels** platform stays as it is; the port is a platform **Amiga Panels** with hardware `A500` and
`A1200` and a project template that includes the Tracker and Tune Deck.

- A **Target hardware** editor (registered in `EditorLayouts`, with its test) edits `assets/config/panels.cmcfg`: the
  Control Panel's settings, with the memory and expansions of the target machine. The build writes it as
  `S:Panels.prefs` on the boot disk.
- Each model has one **baseline** that the tests boot in WinUAE and compare against a stored screenshot: A500 with
  Kickstart 1.3, 512 KB chip + 512 KB slow, DF0, PAL 640 x 256 in four colours; A1200 with Kickstart 3.1, 2 MB chip,
  PAL 640 x 256 in sixteen colours. A new project starts with the baseline.
- The IDE validates the configuration against the model (no AGA mode on OCS, chip memory for the screen) and will not
  build one that cannot work.
- At boot, holding the **right mouse button** skips `Panels.prefs` and uses the baseline. A changed screen mode asks
  for confirmation and falls back after 15 seconds. A boot that did not reach the desktop (a marker file that the
  desktop removes) makes the next one use the baseline.
- Run and record use the IDE's WinUAE runner with the matching machine; the user supplies Kickstart, which is never
  committed or copied into a repository.

## Stages

1. LVGL full screen on Kickstart 1.3 (A500), then on 3.1 (A1200).
2. The window manager on exec: windows, menu bar, mouse, keyboard, Task Manager, boot disk.
3. Control Panel and `Panels.prefs`, safe boot.
4. The music engine on `modplayer.c`, Tracker and Tune Deck.
5. IDE platform, template, hardware editor, baseline tests, documentation and screenshots.
6. The remaining rows of the hardware table.

Each stage is verified in WinUAE with screenshots, and the sound of stage 4 from a recording that is checked not to
be silent.
