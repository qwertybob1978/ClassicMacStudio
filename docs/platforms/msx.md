# MSX1 and MSX2

ClassicStudio builds C programs for MSX computers with Z88DK (zsdcc) and runs cartridge builds in openMSX. The programs
talk to the video chip, sound chip and keyboard matrix directly, so they need no BASIC and run on the free C-BIOS.

## Profiles

| Profile | Output | Video | openMSX machine |
|---|---|---|---|
| MSX1 (cartridge) | 16 or 32 KB `.rom` | TMS9918A, screen 2 | `C-BIOS_MSX1_EU` |
| MSX1 (MSX-DOS disk) | `.com` and 720 KB `.dsk` | TMS9918A | your own machine (`OPENMSX_MACHINE`) |
| MSX2 (cartridge) | 16 or 32 KB `.rom` | V9938, screen 5 | `C-BIOS_MSX2_EU` |
| MSX2 (MSX-DOS disk) | `.com` and 720 KB `.dsk` | V9938 | your own machine (`OPENMSX_MACHINE`) |

Cartridges have no ROM mapper, so a program is at most 32 KB and gets 16 KB of RAM.

## Install the toolchain and emulator

- Z88DK: the [tool installer](../installing-tools.md) component `z88dk`, or set `Z88DK_HOME`.
- openMSX: the tool installer component `openmsx`, set `OPENMSX` to `openmsx.exe`, or set it under
  **Tool options > MSX**. It includes C-BIOS.

## Make and run a program

1. **File > New**, choose **MSX1 / MSX2**, a profile and a template.
2. Edit the sources and assets.
3. **Build & Run**. The output is written to `build/`. openMSX opens in a 640 x 480 window.

Templates: a text screen program, the Switchboard puzzle, the portable games in text and graphics editions, and, on the
disk profiles, the spreadsheet and word processor. The wizard only offers what fits the chosen profile.

## Disk programs

A disk build writes a FAT12 720 KB image holding the program and an `AUTOEXEC.BAT`. MSX-DOS (`MSXDOS.SYS`,
`COMMAND.COM`) is not redistributable and C-BIOS has no disk ROM, so:

- set `MSXDOS_FILES` to a folder with your own `MSXDOS.SYS` and `COMMAND.COM` to have them copied onto the image;
- set **Tool options > MSX > openMSX machine** (or `OPENMSX_MACHINE`) to an openMSX machine with a disk drive for which
  you own the firmware, to run it.

The image can be written to a physical 3.5-inch disk from the IDE (see [floppy hardware](../floppy-hardware.md)).

## Editors

| Editor | MSX export and limits |
|---|---|
| Sprites | MSX1: 16 x 16, one colour per sprite. MSX2: 16 x 16, one colour per line. C arrays in VDP order. |
| Tiles | MSX1: screen 2, two colours in each 8-pixel row. MSX2: screen 5, 4 bits per pixel. |
| Sound | AY-3-8910-compatible PSG, three tone channels with shared noise and envelope. |

The palette is fixed: the TMS9918A colours on MSX1 and the runtime's 16-colour palette on MSX2. The game editors
(levels, data, rules, tests and so on) work as on the other platforms.

## Graphics, sound and input

The playfield is 256 x 192 in 32 x 24 tiles. MSX1 allows two colours per tile row, and more than four sprites on a line
flicker. Sound effects use the PSG. Keys are read from the keyboard matrix; the cursor keys and joystick port 1 steer
the games.

## Serial link

MSX computers have no serial port as standard, so the RetroTerm agent and serial debugging do not apply.

## What has been tried

Cartridge builds of the templates were built with Z88DK and started in openMSX 22.0 on the C-BIOS MSX1 and MSX2
machines; their first screens were looked at, and key presses reached the programs.

![Cellar Chase on MSX1](../images/platforms/msx1-cellar-chase.png)

![Comet Courier on MSX2](../images/platforms/msx2-comet-courier.png)

The MSX2 disk programs (text screen, spreadsheet, word processor, Cellar Chase) were also seen running and taking a key
press when their `.com` file was loaded straight into memory with the openMSX debugger. That is not MSX-DOS: booting the
disk image, saving and loading files, and the MSX1 disk programs have not been tried.

The HCM adventure has a text edition only: its graphics edition does not fit the Z80's address space.

Not tried: playing the games through, sound by ear, joystick input, the disk images on a drive, and real MSX hardware.

See also the [first cartridge tutorial](../../tutorial/guides/msx-first-cartridge.md).
