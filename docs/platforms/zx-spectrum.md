# ZX Spectrum

ClassicStudio builds C programs for the Sinclair ZX Spectrum with Z88DK into a `.tap` tape file. This is a first stage: a
text screen program. There are no asset editors, beeper or AY sound model, game templates or disk export yet.

> **Not verified in an emulator.** The build is checked (the TAP file is produced and its structure read), but the
> program has not been run in Fuse or on a Spectrum.

## Profiles

| Profile | Build | Fuse machine |
|---|---|---|
| ZX Spectrum 48K | `zcc +zx` | `48` |
| ZX Spectrum 128K | the same program; the extra memory is not used | `128` |

## Install the toolchain and emulator

- Z88DK: the [tool installer](../installing-tools.md) component `z88dk`, or set `Z88DK_HOME`
  (checkout fallback `.local-tools/z88dk/z88dk`).
- [Fuse](https://fuse-emulator.sourceforge.net/): install it yourself and set `FUSE` to `fuse.exe`, or put it in
  `.local-tools/fuse`. The installer does not download it, because its package includes the Spectrum ROMs
  (see [ROMs and licensed media](../roms-and-media.md#atari-8-bit-zx-spectrum-and-vic-20)).

## Make and run a program

1. **File > New**, choose **ZX Spectrum**, 48K or 128K, and **Text screen program**.
2. Edit `src/main.c`. The screen is 32 x 24 and `<stdio.h>` output works.
3. **Build & Run**. The tape is written to `build/<name>.tap`; with Fuse installed it is loaded automatically.
   Without Fuse, load the TAP file in any Spectrum emulator (`LOAD ""`).
