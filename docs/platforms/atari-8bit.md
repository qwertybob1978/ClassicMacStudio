# Atari 8-bit

ClassicStudio builds C programs for the Atari 400/800, XL and XE computers with cc65 into an `.xex` binary load file and
runs them in [Altirra](https://www.virtualdub.org/altirra.html). This is a first stage: a text screen program. There are
no asset editors, sound model (POKEY), game templates or disk/cartridge export yet.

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

## Real hardware and replicas

The `.xex` file is the standard Atari binary load format. Loading it on a real machine or on a Retro Games replica
(THE400 Mini, THE800XL) has not been tried; check the device's manual for the formats it accepts.
