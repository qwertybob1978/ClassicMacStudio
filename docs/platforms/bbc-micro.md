# BBC Micro and Master 128

ClassicStudio builds C programs for the BBC Micro with cc65 into a bootable 100 KB DFS disk (`.ssd`). This is the text
stage: MODE 7 (40 x 25 teletext) programs, the text editions of the portable games and the spreadsheet. No bitmap
modes, teletext colour graphics or sound.

cc65 has no BBC Micro library, so the build writes its own start-up code and linker configuration to `build/`
(`bbc_crt0.s`, `bbc.cfg`). The program loads at `&1900`, keeps its C stack below the screen at `&7C00` and therefore has
about 24 KB. There is no `conio.h`: use `printf`/`putchar`, or the `retro_game.h` calls the games use.

Hockey Club Manager is too big and is not offered.

![Breakwater Ledger in B-em](../images/platforms/bbc-breakwater-ledger.png)

## Tutorial: build and run a game

1. Install `cc65` with the [tool installer](../installing-tools.md), or set `CC65_HOME`.
2. Install [B-em](https://github.com/stardot/b-em/releases) with the [tool installer](../installing-tools.md)
   (`-Components b-em`), or unpack a release into `.local-tools/b-em`, set `B_EM` to `b-em.exe`, or choose its folder
   under **Tools > Options > Tool directories**.
3. **File > New**, choose **BBC Micro and Master 128**, the **Model B** profile and a game.
4. **Build** writes `build/<name>.bin` and the disk `build/<name>.ssd`.
5. **Build & Run** starts B-em as a Model B (`-m3`) and boots the disk (`-autoboot`).

If Windows reports that `libssp-0.dll` was not found, the release you unpacked is incomplete: the 64-bit
`issue219c` archive has this fault. Use a release that ships the DLL; `0ad2b1a` (release `issue216#1`) was used here.

## Disks

The `.ssd` image holds `!BOOT` and the program, with boot option 3 (`*EXEC`). Press SHIFT+BREAK with the disk in drive 0.
Writing to a physical 5.25 inch disk goes through **Write to floppy** with Greaseweazle; this has not been tried.

## Checked and not checked

| Checked | Not checked |
|---|---|
| Every offered template builds; Breakwater Ledger and Depot Shift seen running in B-em 0ad2b1a as a Model B | Keyboard play, saving options, real hardware, physical disk writing |

The **Master 128** profile builds the same disk but **has not been seen running**: in that B-em release neither our disk
nor B-em's own Welcome disk autobooted on a Master. BeebEm 4.19 was also tried and reported disk faults here, so it has
no runner.
