# Atari 8-bit

ClassicStudio builds C programs for the Atari 400/800, XL and XE computers with cc65 into an `.xex` binary load file and
runs them in [Altirra](https://www.virtualdub.org/altirra.html). This is a first stage: a text screen program. There are
no asset editors, sound model (POKEY), game templates or cartridge export yet.

## Profiles

| Profile | cc65 target | Altirra machine |
|---|---|---|
| Atari 800XL / 130XE (64 KB) | `atarixl` | 800XL, 64 KB, PAL |
| Atari 800 (48 KB) | `atari` | 800, 48 KB, NTSC |

## Install the toolchain and emulator

Run the [tool installer](../installing-tools.md) with `-Components cc65,altirra`, or install them yourself: set
`CC65_HOME` to the folder holding `bin\cl65.exe` (or use `.local-tools/cc65`), and `ALTIRRA` to `Altirra64.exe`
(or use `.local-tools/altirra`). Altirra contains its own replacement OS and BASIC, so no Atari ROMs are needed.

## Make and run a program

1. **File > New**, choose **Atari 8-bit**, a machine, and **Text screen program**.
2. Edit `src/main.c`. The screen is 40 x 24; `<conio.h>` provides `clrscr`, `cputsxy` and `cgetc`.
3. **Build & Run**. The program is written to `build/<name>.xex` and started in Altirra with BASIC disabled.

The IDE starts Altirra with `/portable`, so the emulator keeps its settings in its own folder.

![The text screen program on an Atari 800XL](../images/platforms/atari-800xl.png)

## Disk

After a build, **Home > Disk image** saves a bootable single-density `.atr` (90 KB) and **Home > Write to floppy** writes it
with a Greaseweazle and a 5.25-inch drive. The disk has ClassicStudio's own boot loader and the program; no Atari DOS is
on it, so a DOS does not list its files. On an XL or XE, hold OPTION while booting to switch BASIC off. Programs that
load over `$0700`-`$097F`, where the loader works, are refused.

The disk has been booted in Altirra (800XL). Writing a physical disk and booting it on a real Atari have not been tried.

## Real hardware and replicas

The `.xex` file is the standard Atari binary load format. Loading it on a real machine or on a Retro Games replica
(THE400 Mini, THE800XL) has not been tried; check the device's manual for the formats it accepts.
