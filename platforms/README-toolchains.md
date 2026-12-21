# Retro toolchains (local installs)

Nothing here is bundled in the repository. The IDE looks for each tool in `.local-tools/` (git-ignored) or via an environment variable.

| Platform | Compiler | Emulator / test | Lookup |
|---|---|---|---|
| Commodore 64 / 128 | [cc65](https://cc65.github.io) | [VICE](https://vice-emu.sourceforge.io) (`x64sc`, `x128`) | `CC65_HOME`, `.local-tools/cc65`; `VICE_HOME`, `.local-tools/vice/*` |
| Z80 / CP/M (C128 Z80 mode) | [Z88DK](https://github.com/z88dk/z88dk) | `z88dk-ticks` (headless), VICE `x128` with a CP/M disk you supply | `Z88DK_HOME`, `.local-tools/z88dk/z88dk` |
| Apple II / IIe | cc65 (`-t apple2`) | [AppleCommander](https://applecommander.sourceforge.net) builds a ProDOS disk, [AppleWin](https://github.com/AppleWin/AppleWin) runs it | `APPLECOMMANDER`, `APPLEWIN`, `.local-tools/applecommander`, `.local-tools/applewin` |
| Amiga | [amiga-gcc](https://github.com/erique/amiga-gcc) built in WSL (`~/amiga/opt`) | WinUAE from your own Cloanto Amiga Forever installation (ROMs and Workbench are never copied into the repository) | `.local-tools/amiga-build.sh` builds it |

Verified on this machine: amiga-gcc build of both Amiga templates; the A1200 program runs in WinUAE (Kickstart 3.1 from the Cloanto files, booting from the build folder). cc65 C64 build + VICE screenshot (output appears on the emulated screen), Z88DK CP/M build + `z88dk-ticks` run, AppleCommander ProDOS disk image with the cc65 program on it. AppleWin starts with the disk, its window cannot be screenshotted here.

AppleWin shows a GPL notice on its first start that has to be accepted by the person using it; the IDE does not click it for you.
