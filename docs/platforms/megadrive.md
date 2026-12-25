# Sega Mega Drive / Genesis

ClassicStudio builds games in C for the Sega Mega Drive (Genesis) with the m68k GCC that comes with
[SGDK](https://github.com/Stephane-D/SGDK) and its own start-up code and runtime, makes a `.bin` cartridge ROM and runs
it in [BlastEm](https://www.retrodev.com/blastem/). No console firmware or ROM files are needed. Your own programs can
also use [SGDK's library](#sgdk-programs).

## Profiles and cartridge

| Profile | Console | Screen |
|---|---|---|
| `megadrive-ntsc` | Mega Drive / Genesis (NTSC, 60 Hz), ROM region `JU` | 320 x 224 |
| `megadrive-pal` | Mega Drive (PAL, 50 Hz), ROM region `E` | 320 x 240 |

The ROM is a plain cartridge without save memory or bank switching, padded to a multiple of 128 KB, with the SEGA
header, title and checksum filled in by the build. The portable games draw on a 256 x 192 frame in the middle of the
screen, one screen pixel for each art pixel.

## Install the toolchain and emulator

- SGDK 2.11: the [tool installer](../installing-tools.md) component `sgdk`, or set `SGDK_HOME` or
  **Tool options > Sega Mega Drive > SGDK** to the folder that holds `bin\gcc.exe` and `lib\libgcc.a`. The games and the
  text program use only the compiler and `libgcc.a`; SGDK programs also use `lib\libmd.a`, `inc` and `src\boot`.
- Java (only for SGDK programs with resources, because SGDK's `rescomp` is a Java program): the tool installer component
  `java` (Eclipse Temurin JRE 21), set `JAVA_HOME`, set **Tool options > Sega Mega Drive > Java runtime**, or have
  `java.exe` on the `PATH`.
- BlastEm 1.0.0: the tool installer component `blastem`, set `BLASTEM` to `blastem.exe`, or set it under
  **Tool options > Sega Mega Drive > BlastEm**.

## Make and run a game

1. **File > New Project**, choose **Sega Mega Drive / Genesis**, NTSC or PAL, and a template.
2. Edit the sources and assets.
3. **Build & Run**. The build writes `build/<name>.bin` (and the linked `.elf`) and starts BlastEm in a 640 x 480 window.

In BlastEm's default key map the arrows are the direction pad, **A**, **S** and **D** are the pad buttons A, B and C, and
**Enter** is Start. A gamepad works as BlastEm maps it.

## Templates

A text screen program, an [SGDK program](#sgdk-programs) and the graphical editions of these games:

| Game | Controller |
|---|---|
| Cellar Chase | Pad steers, Start pauses, C new game |
| Starfall Guard | Pad moves, A fires, Start pauses, C new game |
| Ember Ledges | Pad walks, A jumps |
| Canyon Strike | Pad flies, A fires |
| Torchlight Crypt | Pad walks, A swings the sword |
| Comet Courier | Pad runs, A jumps, B fires |
| Sunset Circuit | Left/right steer, A or up accelerates, B or down brakes, C restarts, Start pauses |
| Orbit Pinball | Left/right (B for right) flippers, A plunger, up nudges, Start pauses, C new game |
| Depot Shift | Pad moves, B undoes, C resets, Start next level |
| Flip Fields | Start plays, pad moves, A places, B hints, C menu |
| Twenty-One Table | Left/right bet, A deals, B hits, down stands, right doubles |
| Lucky Reels | Up or B bet, A spins, left/down/right hold, Start pay table |
| Bellroot Caravan | Pad walks, A acts, B skill, Start tonic, C+A back or flee, C+B next hero |
| Floodplain Signals | Pad moves, A selects, moves and attacks, B ends the turn |
| Kiln Circuit | Pad moves, A hits, B kicks, down blocks, up special, C mode, Start difficulty |
| Glass Archive | Pad moves, A waits |
| Crypt Delve | Pad walks, A strikes (character graphics) |

There are no desktop applications: the console has no keyboard and these cartridges have no save memory. Also not
offered: Harbor, Watershed, Touchline, HCM, Metro Planner, Mars Conquest and Pong Duel (letter commands, a mouse, key
rebinding or files), and Vector Arena, Lantern Reach and Thistle Raid (their line and mesh drawing has no Mega Drive
backend yet).

## SGDK programs

A project whose `src/*.c` files include `genesis.h` is built against SGDK's own library: the whole SGDK API (sprites,
planes, DMA, XGM music, joypads), SGDK's start-up code and ROM header. It is decided by that include for each project;
the games do not include it and still build without Java.

The **SGDK program** template shows a sprite that walks with the pad and flips, a tune on the PSG (Start turns it off and
on) and an effect (A):

| File | What it is |
|---|---|
| `src/main.c` | The program. |
| `assets/sprites/hero.cmsprites` | The figure, two frames of 16 x 16, edited in **Sprites**. |
| `assets/data/md.cmdata` | Its colours, edited in **Data**. |
| `assets/sound/tune.cmsound` | Tune and effect, edited in **Sound**. The first song track and the first effect are used. |
| `res/resources.res` | The rescomp list. It is yours: the build only creates it when it is missing. |
| `res/hero.png`, `src/tune.h` | Made by the build from the assets; do not edit them. |

To add resources, put PNG, WAV, VGM or other files that rescomp takes in `res/` and name them in `res/resources.res`
(the syntax is in SGDK's `bin\rescomp.txt`), then include `resources.h`. Every `res/*.res` file is compiled; each gives a
header of the same name. A sprite in a `.cmsprites` document becomes `res/<name>.png` with its frames side by side, and
its sides must be multiples of 8. To change the ROM header, copy SGDK's `src\boot\rom_head.c` to `src/boot/`; the build
still writes the title, region, end address and checksum.

The build compiles with SGDK's release flags without link-time optimisation. Only C sources directly in `src/` are
compiled, and ClassicStudio's runtime (`retro_gfx.h` and its C library files) is not part of an SGDK program.

![SGDK program in BlastEm](../images/platforms/megadrive-sgdk.png)

## Editors and assets

The **Sprites**, **Tiles**, **Data**, **Level**, **Rules** and **Sound** editors appear for the documents a game
compiles. The game art is shared with the other platforms; the Mega Drive shows all 16 of its colours. The colours are
in `assets/data/md.cmdata`: red, green and blue from 0 to 7 for each logical colour. The build turns it into
`src/md_palette.h`. The **Mega Drive** formats of the Sprites and Tiles editors export 4-bit VDP patterns. Music and
effects are `.cmsound` documents, played on the console's SN76489 sound generator (the YM2612 is not used).

## C library

The programs are freestanding. ClassicStudio writes a small runtime to `build/`: `string.h`, `stdlib.h` (`abs`,
`atoi`, `rand`, a `malloc` whose `free` does nothing), `stdio.h` (`sprintf`, `snprintf`, `vsnprintf` only), `limits.h`,
`stdarg.h`, `stddef.h` and `stdint.h`. There is no floating point formatting and no file access.

## What has been tried

The NTSC SGDK program was built with SGDK 2.11 and Temurin JRE 21 and run in BlastEm 1.0.0: the sprite was seen to walk
and animate with scripted key input. Its sound was not heard, and the PAL build of it was not run.

The NTSC build of every game was compiled with SGDK 2.11 (GCC 13.2), and the games were run in BlastEm 1.0.0 with
scripted key input: each was seen to draw its screens, and most to react to the pad. The PAL text program was run too.

Not tried: playing games through, sound by ear, a physical gamepad, PAL games on screen, flash cartridges and real
hardware. Speed was not measured; Sunset Circuit is visibly slower than on a 32-bit machine.

![Depot Shift](../images/platforms/megadrive-depot-shift-play.png)
![Comet Courier](../images/platforms/megadrive-comet-courier-play.png)
