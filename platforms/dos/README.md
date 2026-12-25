# DOS platform (FreeRTOS + LVGL on 8088 / 80386)

This folder holds the runtime that the IDE's DOS platform module builds against. The
designer, the LVGL code generator and the display preview live in
`src/ClassicMacIde.Core/Platforms/Dos`; they were merged in from the owner's x86Studio
project (GPLv3, same author).

## Contents

| Path | What |
|---|---|
| `runtime/` | FreeRTOS config, LVGL 8.3 port for DOS, Hercules driver (`hgc.asm`), serial agent, `build.bat`, `build-and-run.ps1`, example project |
| `desktop/` | The multitasking desktop (`dos-desktop` platform): window manager, Task Manager, Control Panel, `build-desktop.ps1`; see [dos-multitasking.md](../../docs/dos-multitasking.md) |
| `runtime/extended/` | Optional "Extended PC" API (PicoMEM card and LIM EMS), see the [MS-DOS guide](../../docs/platforms/dos-pc.md#extended-pc-support) |
| `runtime/third_party/lvgl-v8.3/` | LVGL v8.3 (MIT), see `UPSTREAM.md` and `LICENCE.txt` |

## Toolchain (not in the repository)

| Tool | Where the IDE looks |
|---|---|
| Open Watcom 2 | `WATCOM` environment variable, else `C:\WATCOM` (needs `owsetenv.bat`) |
| FreeRTOS-LTS (tag 202604-LTS) | `FREERTOS_KERNEL`, else `.local-tools/FreeRTOS-LTS/FreeRTOS/FreeRTOS-Kernel` (git-ignored) |
| DOSBox-X | `DOSBOX_X`, else `.local-tools/dosbox-x/dosbox-x.exe` (only needed to run) |

`git clone --depth 1 --branch 202604-LTS --recurse-submodules https://github.com/FreeRTOS/FreeRTOS-LTS.git .local-tools/FreeRTOS-LTS`

## Building

In the IDE choose a DOS project and press Build & Run (or Build & Test for the DOSBox-X smoke
test). By hand:

```
powershell -File platforms/dos/runtime/build-and-run.ps1 -ProjectDirectory <project> [-SmokeTest]
```

Only the `dos-8088-hercules` profile builds today; the other DOS profiles are designer-only.

## What differs from x86Studio

* Project files use the shared `.cmideproj` schema (x86Studio's `.x86gui` opens too).
* `build.bat` and `build-and-run.ps1` take the FreeRTOS and DOSBox-X locations from the
  environment instead of sibling directories.
* The build script tolerates compiler warnings under Windows PowerShell 5.1.

## Status of verification

* Open Watcom build of the Hercules example: verified, output `FRTOSGUI.EXE` is the same size as the
  owner's earlier x86Studio build.
* DOSBox-X smoke test (`-SmokeTest`): the guest writes `status=RUNNING` and does not reach GUI
  initialisation within the time limit, with DOSBox-X 2026.10.01 and also in the owner's earlier
  x86Studio run. Needs investigation before Build & Test is enabled for DOS in the IDE.

## Emulators

`src/ClassicMacIde.Core/Platforms/Emulators` holds the runner abstraction (`IEmulatorRunner`):
DOSBox-X, or PCem (v17) when **Run > PCem** is selected. PCem needs ROMs you are licensed to use and a DOS boot disk you
own; see [Run in PCem](../../docs/platforms/dos-pc.md#run-in-pcem). ROMs and DOS files are never committed.
