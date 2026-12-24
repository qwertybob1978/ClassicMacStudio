# ZX Spectrum

ClassicStudio builds C programs for the Sinclair ZX Spectrum with Z88DK into a `.tap` tape file. This is a first stage: a
text screen program. There are no asset editors, beeper or AY sound model or game templates yet.

The text screen program has been seen on screen in Fuse 1.10.2 on the 48K and 128K machines. Key input, real hardware
and replicas have not been tried.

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

## Disk (+3)

After a build, **Home > Disk image** saves a `.dsk` for the Spectrum +3 (180 KB, +3DOS). Start it with the +3 menu item
*Loader*: a BASIC file called `DISK` loads the code from the disk and runs it. **Home > Write to floppy** writes it with a
Greaseweazle to a disk for a +3 drive or its 3.5-inch replacement. The 48K and 128K machines have no disk drive of their
own; use the tape file there. TR-DOS (Beta Disk) images are not made.

The disk has been booted in Fuse as a +3. Writing a physical disk has not been tried.
