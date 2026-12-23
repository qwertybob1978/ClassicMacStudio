# Improvement manual: speed with assembler and platform tricks

This manual says where the example games would run better if crucial parts were written in assembler and tuned to the
machine, and which improvements help every game at once or only one game on one platform. It is an analysis and a plan,
not a record of finished work. Back to the [developer manual](developerManual.md) and the
[game progress list](game-progress.md).

**What is measured and what is not.** The frame rates quoted here are what the screenshot runs reported (emulators on a
fast PC, keys injected). Everything marked *expected* is an estimate from reading the code and from known behaviour of
these machines. Nobody has profiled the games yet; step 0 of the plan below is to do that, so no effort goes into code
that is not the bottleneck. Real hardware is slower than an emulator at maximum speed. In particular, DOSBox-X at
`cycles=max` hides slowness on a real 386 or 486, so DOS must be tested at a fixed cycle count.

## 1. Where the time goes today

Every graphical game draws only through the portable layer (`retro_gfx.h`: tiles, fills, lines, text, sprites,
`present`). One backend per platform implements it in C (`retro_gfx_mac.c`, `_dos.c`, `_amiga.c`, `_c64.c`,
`_apple2.c`). The engines (`*_engine.h`) hold the rules and are plain C89 with integer arithmetic. The cost is therefore
in three places:

| Place | What it does now | Why it is slow on 8-bit and 68000 machines |
|---|---|---|
| Backend drawing primitives | Mac and DOS keep a one byte per pixel frame buffer of 256 x 192. `tile`, `sprite` and `fill` go pixel by pixel through a `plot` with bounds checks and a dirty flag per pixel. | Roughly 20 to 60 CPU instructions per pixel where a copy needs 1 or 2. A full tile is 64 pixels, so one tile costs thousands of cycles. |
| Backend present | Mac and DOS convert every dirty scanline from one byte per pixel to the native layout (1-bit dither on the Mac Plus, VGA copy, CGA/Hercules packing), then copy it with `CopyBits` (Mac). | The conversion loop runs per pixel. On the Mac Plus each pixel does a dither table lookup and a bit set; `CopyBits` adds its own clipping and mask work. |
| Engine arithmetic | Fixed point with `long` products and divisions in `race_engine.h`, `pinball_engine.h`, `metro_engine.h`, `retro_mesh.c`, `vector_arena_main.c` (for example `* 640L / focal`). | A 32-bit multiply or divide costs tens to hundreds of cycles on a 68000 or 8086 and is a software routine on the 6502. |

The C64 and Apple II backends already work in the native format (cell-based bitmap with colour slots on the C64, HGR rows
with a row table and page flip on the Apple II) and use hardware sprites on the C64 and the blitter on the Amiga. They are
better placed than Mac and DOS, but still draw per pixel in several paths (`put_native`, `sw_draw`, the fill fallback).

Observed (screenshot runs): Mac Plus games run at a few frames per second, Vector Arena at about one, and Bellroot Caravan
and Glass Archive redraw so slowly that short key presses are lost. The full pseudo-3D road ran at about 1 fps on the Mac
Plus and 2 fps on the Amiga, so Sunset Circuit uses a reduced tile renderer there. The C64 shows a few frames per second in
Sunset Circuit. DOS VGA and the Amiga 1200 ran fine for the other games (about 50 fps on the Amiga).

## 2. How to do it without breaking the project

1. **Keep the C code as the reference.** Every assembler routine sits behind `#ifdef RETRO_ASM_<NAME>` with the existing C
   routine as the fallback. The host backend (`retro_gfx_host.c`) and the Game Test panel keep using C, so the ending
   scripts still prove the rules.
2. **Prove equal output.** Add a test that renders the same scene with the C routine and with the native routine in the
   emulator or a cross-compiled harness and compares a frame hash. The existing `.cmtest` scripts and
   `HostGameTestDriver` give the scenes. Speed work must never change a pixel or a game rule.
3. **Measure first.** Add `RETRO_FPS` (a frame counter drawn in the corner, from the tick or the raster line) and use the
   emulator tools: the VICE monitor cycle counter, the WinUAE debugger and its profiler, DOSBox-X `cycles fixed` with the
   debugger, AppleWin's cycle counter, and `TickCount` deltas on the Mac.
4. **Ship it as source.** The generated project is meant to be read and edited, so assembler lives in commented `.s`,
   `.asm` or inline blocks next to the C file it replaces, with the same name plus the platform.
5. **Watch the size.** Hand written code is usually smaller than compiled C, which matters more than speed in some places
   (section 5): several games are *not offered* on the C64 or Apple II, or ship without sound there, only because the
   program does not fit.

## 3. General improvements (help every game on a platform)

These live in the backends and the shared headers, so one change speeds up all 25 games.

| # | Improvement | Platforms | Expected effect | Effort |
|---|---|---|---|---|
| G1 | **Native-format frame buffer.** Stop converting a byte per pixel every frame: store the frame in the screen's own layout (1 bit per pixel on the Mac Plus, packed planes on CGA, linear bytes on VGA) and draw straight into it. | Mac, DOS CGA/Hercules | Removes the whole convert step from `present`. Expected 3 to 8 times faster frames on the Mac Plus. | High, but done once per backend |
| G2 | **Pre-converted tiles.** In `retro_gfx_define_tile` build the native form of each tile once (8 bytes for a 1-bit tile, with the 4 dither phases of the Bayer pattern on the Mac; 8 bytes per plane on CGA; the C64 and Apple II already do this). Then a tile is a few `move.l` or `rep movsb`, not 64 `plot` calls. | Mac, DOS | 10 to 30 times faster tile drawing. | Medium |
| G3 | **Span primitives.** `fill` becomes whole-byte `memset`/`rep stosb`/`move.l` plus a mask for the two edge bytes. `line` uses a Bresenham with an unrolled horizontal and vertical case. `text` draws pre-converted glyph cells. | all | Large for HUDs, roads (Sunset Circuit), arenas (Vector Arena). | Medium |
| G4 | **Masked sprite blits with pre-shifted data.** For each sprite tile keep a mask and, on byte or word based screens, 7 (Apple II HGR) or 8 (1-bit Mac, CGA) pre-shifted copies built at definition time. Draw with `AND mask, OR data`. | Mac, DOS, Apple II, C64 software sprites | A sprite becomes a row loop with 2 to 3 bytes per row. | Medium |
| G5 | **Dirty rectangles per tile, not per scanline.** Today the dirty flag is one per scanline, so a moving ball repaints and re-converts full rows. Track a 32 x 24 bit map of dirty tiles (96 bytes) and flush only those, merged into runs. | all | Big for slow redraw games (Bellroot Caravan, Glass Archive, Floodplain Signals, Metro Planner). | Low |
| G6 | **Games stop redrawing what did not change.** Several engines appear to clear and redraw the whole map every frame (`retro_gfx_clear` then every tile; to be confirmed per game in step 0). They should call `retro_gfx_tile` only for changed cells, or keep one `shown[]` array and diff it. With G5 this costs almost nothing. | all | Often the largest win for turn based games, and needs no assembler. | Low per game |
| G7 | **Multiplication and division tables.** Replace `long` products and divisions in hot loops with: a quarter-square table (`a*b = sq[(a+b)>>1] - sq[(a-b)>>1]`, a 1 KB table of 16-bit values), a reciprocal table (`x/z` becomes `x * recip[z] >> 8`), and a sine/cosine table. Shift instead of dividing wherever the divisor can be a power of two. | all, most on 6502/8086/68000 | 5 to 20 times faster arithmetic in `retro_mesh.c`, race projection, pinball physics. | Low to medium |
| G8 | **Fixed frame budget and time slicing.** Run slow simulation (Metro Planner city growth, Watershed turns, Harbor days) a slice per frame instead of all at once, so input stays responsive. | all | Smooth input instead of a hitch. | Low |
| G9 | **Compiler options and data layout.** 6502: `cc65 -Oirs`, `#pragma staticlocals`, `register` for the two hottest variables, 8-bit loop counters, data tables page aligned, hot variables in zero page. 8086: Open Watcom `-ox -oh -oi -ol+`, 16-bit `int`, near pointers, no `long` in loops. 68000: `-O2 -m68000` with 16-bit `short` loops. | all | 10 to 30 percent for no code change. | Very low |
| G10 | **Compact the data.** RLE or nibble-pack tile and sprite art in ROM and expand once at start; share palettes; drop unused tiles from the sets. | C64, Apple II | Frees 1 to 3 KB, which unlocks sound and games (section 5). | Low |

Priority for the general work: **G5 and G6 first** (cheap, no assembler, large gains on the slowest games), then **G1/G2/G3
on the Mac Plus and DOS CGA/Hercules**, then **G7** across the engines, then the assembler inner loops (G4).

## 4. Platform specific improvements

### 4.1 Macintosh Plus and compact Macs (68000, 7.8 MHz, 512 x 342, 1 bit)

* **Write straight to the screen.** Use the screen base from the low-memory global `ScrnBase` (0x0824) and the row bytes
  (64 on the Mac Plus). Skip the off-screen GWorld, `CopyBits` and its clipping. Keep a VBL synchronised flip with
  `TickCount` or a Vertical Retrace Manager task, and draw during the visible frame only for the dirty tiles.
* **Pre-dithered tiles.** The logical 16 colours become 1-bit dither patterns; build the 4 phase variants once. A tile
  blit is then 8 `move.b` (or 4 `move.w`) writes. Aligned tiles (the map layer) need no shifting; only sprites need the
  8-way pre-shifted copies (G4) and a `movem.l` row loop.
* **Hand-written 68000 inner loops:** `fill` with `move.l`, `movem.l` for scroll copies (a 64 byte row in 4 instructions),
  `lsl`/`ror` byte pairs for sprite shifts, avoiding `muls`/`divs` (about 70 and 140 cycles) with tables or shifts.
* **Colour Macs (Mac II, Color Classic):** use an 8-bit direct pixel map, `memcpy` per row, and the QuickDraw `SetEntries`
  palette; the 4-bit indexed path currently shares the slow per-pixel convert.
* **Expected:** from a few frames per second to 20+ for tile games, and the full Sunset Circuit road at several fps
  instead of 1. Vector Arena is dominated by line drawing: a Bresenham in assembler plus G7 should take it from about 1 fps
  to roughly 8 to 12.

### 4.2 MS-DOS (8086 to 486; VGA, CGA, Hercules)

* **Decide the minimum CPU.** If 386 or better is allowed for the VGA edition, build it with 32-bit moves (`rep movsd`,
  `rep stosd`, `-5r`). Keep an 8086 build for CGA and Hercules.
* **VGA mode 13h:** keep a 64,000 byte back buffer in conventional or extended memory, draw tiles as 8 `movsd` pairs, and
  copy only the dirty tile rows to A000 after waiting for the vertical retrace (port 0x3DA bit 3). Compiled sprites
  (a code stub per sprite tile) make the biggest sprites fast. The palette can change per scanline through ports
  0x3C8/0x3C9 for the Sunset Circuit sky gradient, with no pixel work.
* **CGA 320 x 200 4 colours and 640 x 200:** two interleaved banks (0xB800 and 0xBA00, 80 bytes per row). Use a 256 entry
  table that expands 8 logical pixels to the packed byte, and tiles pre-converted to 2 bytes per row.
* **Hercules 720 x 348:** four interleaved banks of 90 bytes per row, 8 pixels per byte; treat it like the Mac Plus 1-bit
  case (pre-dithered tiles, aligned writes). The mouse mapping already scales 640 x 200 logical to 720 x 348.
* **Timing:** read the PIT for frame timing instead of `delay`; sound already uses the speaker timer, keep it interrupt
  driven so it never stalls the game.
* **Test at a fixed speed** (`cycles fixed 3000` for a 286, `8000` for a 386 class, `30000` for a 486) not `max`.

### 4.3 Amiga (500 and 1200)

* **Use the blitter and copper properly.** Tiles and fills are blitter jobs (`OwnBlitter`, rectangle copy and fill per
  plane, interleaved bitmap so one blit covers all four planes), and sprites use cookie-cut blits with a mask. The CPU
  should only queue the work. Today the backend already keeps an off-screen planar scene and `BltBitMap` to the screen;
  the next step is to avoid the CPU doing per-plane byte loops for sprites (`retro_gfx_amiga.c` writes plane bytes
  one at a time) and to use `BltMaskBitMapRastPort` or direct blitter registers.
* **Copper:** per-scanline colour changes give Sunset Circuit its road stripes and sky for free (no CPU), and a split
  screen for the HUD.
* **Hardware sprites** (8, 16 pixels wide) for the ball, ship and courier. Reuse a sprite channel several times per frame
  with the copper for more objects.
* **A1200 specifics:** compile a `-m68020` variant and use AGA burst fetch (FMODE) for wider, faster bitplane DMA. Chip RAM
  is shared with the bitplanes, so keep the code and the tables in fast RAM.
* **Pseudo-3D and vector games:** Sunset Circuit at 2 fps for the full road is a CPU fill problem. Draw the road as copper
  colour lines plus blitter area fills, and the Vector Arena lines with the blitter line mode (`BLTCON1 LINE`) which
  draws a line per ~50 cycles of DMA.
* **Expected:** the full road at 25 fps or better; most other games are already fast.

### 4.4 Commodore 64 (6510, 1 MHz, VIC-II)

* **Prefer character graphics when the game allows it.** A character mode screen of 1000 bytes plus a redefined character
  set is far cheaper than redrawing a bitmap of 8000 bytes. The grid games (Depot, Cellar Chase, Flip Fields, Twenty-One
  Table, Bellroot, Floodplain, Glass Archive) can run in character mode with up to 256 redefined 8 x 8 tiles and
  need no per-pixel work at all.
* **Hardware scrolling:** the platformer (Comet Courier), pinball and racing use the VIC scroll registers ($D016,
  $D011) with double buffered screen RAM and a colour RAM copy in an unrolled `LDA abs,X / STA abs,X` loop split over
  several frames. That replaces the full-map redraw.
* **Sprite multiplexing:** more than 8 moving objects with a raster interrupt that reuses the sprites per band; enemies
  in Starfall Guard, Canyon Strike and Comet Courier.
* **Replace `put_native`.** The colour slot allocator (`pick_slot`) runs for every pixel. Add fast paths: an aligned tile
  blit that copies 8 bitmap bytes and the cell colours at once, a fill of whole cells (already present for aligned
  rectangles), and a masked sprite blit with pre-shifted data for the software sprites.
* **Arithmetic:** a 16 x 16 multiply by quarter-square tables is about 80 cycles instead of about 500 for the cc65 runtime
  routine. Use zero page for the hot variables and a single IRQ for music and the frame counter.
* **Expected:** Sunset Circuit from a few frames per second to about 10 in the reduced renderer; the grid games become
  instant. The C64 text editions need no change.

### 4.5 Apple II (6502, 1 MHz, HGR)

* **Cell-aligned, byte-aligned drawing.** The HGR byte holds 7 pixels with a colour-palette bit, so tiles are 8 x 8 logical
  pixels over 40 byte columns. Pre-shift sprite art 7 ways (G4) and write only the changed bytes into the hidden page;
  the existing page flip stays.
* **Row table** is present (`rowoff[]`); add an unrolled 8 line tile copy that increments the high address byte by 4
  (HGR rows 8 lines apart are `$0400` apart) instead of indexing the table 8 times.
* **Self-modifying code** in the blitter inner loop (patching the operand addresses) saves about a third of the cycles
  in the copy loop. Keep it behind `RETRO_ASM_A2`.
* **128 KB profile:** use auxiliary memory (`retro_aux.h`) for tile data and tables, which frees the main 48 KB for code
  and may let Comet Courier and the table games keep their sound (section 5).
* **Sound blocks the program** (the speaker has no timer: one click costs the CPU its time). Make each sound call
  cycle-counted to a fixed budget per frame, and interleave it with the game loop; it should never wait for a full tone.
* **Expected:** modest, since the game is limited by the 1 MHz CPU; the real gain is the memory.

## 5. Size is the hidden speed limit: games and features held back by memory

Smaller code means a game is *offered* where it is not now. These are the cases recorded in the progress list:

| Held back | By how much | What would fix it |
|---|---|---|
| Sunset Circuit not offered on Apple II | about 1.7 KB over the 128 KB profile's program memory | hand-written road span routine and tables in auxiliary memory (G10, 4.5) |
| Comet Courier silent on Apple II 128K | 608 bytes over with sound | assembler `move`, packed sound tables |
| Flip Fields, Twenty-One Table, Lucky Reels silent on Apple II | 111 to 357 bytes over | the same, plus the shared sound tables packed |
| Metro Planner, Orbit Pinball not offered on C64 and Apple II | code and 32-bit tables about 27 KB | 16-bit physics with tables, packed maps |
| Several games silent on C64 or Apple II (Watershed, HCM, Breakwater Ledger, Ember Ledges) | small overflows | G10 plus shared routines in assembler |

This is the best argument for assembler on the 6502: not frame rate but fitting more game and sound into 64 KB.

## 6. Game by game

Priority is value divided by effort. *Bottleneck* is the expected cause from reading the code, to be confirmed in step 0.

| Game | Likely bottleneck | Best improvement | Where it pays | Priority |
|---|---|---|---|---|
| Sunset Circuit (racing) | per-scanline `fill` calls for road, kerbs and sky (`race_gfx.h`) | G3 span fill, copper stripes (Amiga), per-scanline palette (VGA), reciprocal table for the projection (G7) | Mac, Amiga, C64: reduced renderer becomes full | High |
| Vector Arena | `retro_gfx_line` per pixel and `* 640L / focal` per vertex (`retro_mesh.c`, `vector_arena_main.c`) | Bresenham in assembler, blitter line (Amiga), reciprocal tables | Mac (1 fps), C64, Apple II | High |
| Orbit Pinball | 32-bit fixed-point physics (`pinball_engine.h`, 78 mul/div sites), full table redraw | 16-bit physics on 8-bit targets, sub-stepping with tables, scroll by dirty tiles (G5) | 68000/8086 speed; C64/Apple II fit | High |
| Metro Planner | whole-map simulation per tick (`metro_engine.h`, 42 mul/div sites) | time slicing (G8), counters instead of rescans, dirty tiles (G5) | all | Medium |
| Comet Courier | full map redraw on scroll (`comet_gfx.h`) | hardware scroll (C64), byte scroll copy with `movem.l` (Mac), dirty columns | all, most on 6502 | High |
| Starfall Guard, Canyon Strike | sprite count and background scroll | sprite multiplexing and hardware sprites (C64), masked pre-shifted blits (G4) | C64, Apple II, Mac | Medium |
| Ember Ledges, Torchlight Crypt | map redraw plus few sprites | G5/G6 only | Mac, Apple II | Low |
| Bellroot Caravan, Floodplain Signals, Glass Archive, Kiln Circuit | full redraw per step; frames so slow the Mac loses short key presses | G5 and G6 (no assembler), then G2 on the Mac | Mac, DOS CGA, C64 | **Highest value for least work** |
| Flip Fields, Twenty-One Table, Lucky Reels | redraw of the whole board; card art tiles | G6, C64 character mode | C64, Apple II | Low |
| Depot Shift, Cellar Chase, Watershed Councils, Touchline Cup, Breakwater Ledger, HCM | turn based, few changes per frame | G6; HCM text paging | none needed beyond G6 | Low |
| Crypt Delve, Pong Duel | generator (`retro_gen.c`, LCG) is fast; Pong Duel redraws the playfield | G6 for Pong Duel (and see the notes below) | Mac, Apple II | Low |

Two side findings from the screenshot runs, not performance work but worth fixing with the same pass: on DOS the Pong Duel
help line (`W/S Arrows O options`) is drawn over the middle of the playfield and key presses after about 3 seconds ended
the DOSBox session in two runs, and on the Amiga pressing Return or Space quit Pong Duel to an AmigaDOS shell.

## 7. Suggested order of work

0. **Measure** with `RETRO_FPS` on every platform and record the numbers per game in `game-progress.md` (new column).
1. **G5 + G6** (dirty tiles and no redundant redraw): all platforms, no assembler, fixes the slowest games first.
2. **G9** compiler options and the 6502 zero-page pass (cheap, 10 to 30 percent).
3. **Mac Plus native 1-bit buffer** (G1 to G4, 68000 assembler for the tile, fill and sprite loops).
4. **G7 tables** in `retro_mesh.c`, `race_engine.h`, `pinball_engine.h`, then the line drawing (Vector Arena).
5. **Amiga blitter and copper** (Sunset Circuit road, sprite blits, hardware sprites).
6. **DOS 386 VGA and CGA/Hercules** native buffers and dirty-rectangle copy.
7. **C64 character mode and hardware scroll** for the grid games and the platformer.
8. **Apple II pre-shifted sprites and auxiliary memory**, then re-enable the games and sounds that did not fit (section 5).

Every step is verified by the host test suite, the frame hash comparison against the C routine, and a screenshot run on the
real emulator, and updates `README.md`, `userManual.md`, `developerManual.md` and the affected game manuals as the
repository rules require.

## 8. What not to do

* Do not rewrite the engines (`*_engine.h`) in assembler. They are the rules the Game Test panel proves, and they are rarely
  the bottleneck once drawing and arithmetic are fixed.
* Do not assume emulator speed is real speed: check C64 and Apple II at 1 MHz, DOS at a fixed cycle count, the Mac Plus in
  an accurate Mini vMac, and ideally once on real hardware.
* Do not use tricks that need a specific chip revision or timing (cycle-exact raster effects, NTSC only artifact colour)
  without a fallback for the other variant (PAL C64, other Apple II clocks).
* Do not bundle third-party routines or ROM code. Write them from the documented hardware behaviour, and record anything
  taken from open sources in `THIRD-PARTY-NOTICES.md`.
