# High-resolution editions

For every platform and program: the resolution used today, the native high-resolution target and the status. "Native"
means art and layout made for that resolution, not pixels doubled from a smaller one.

Status: **done** (built and run in an emulator), **built** (compiles, not run), **open**, **none** (the machine has no
higher usable mode), **other** (left to another task).

## Platforms

| Platform | Used today (games) | Native high-resolution target | Status |
|---|---|---|---|
| Amiga (Workbench 3.1) | 320 x 256 full screen; Workbench window with doubled pixels | 640 x 512 interlaced window | done, see below |
| Amiga 500 (Workbench 1.3) | 640 x 256 window with doubled pixels | 640 x 256 native art | open |
| Atari ST/STE, mono monitor | text editions, Mars Conquest; mono window editions with dithered art | 640 x 400, native 1-bit art full screen | done, see below |
| Atari ST/STE, colour | 320 x 200, 16 colours | 640 x 200 has 4 colours only | none |
| Macintosh Plus, SE, Classic | 512 x 342 1-bit native art | (already native) | done earlier |
| Macintosh colour | 256 x 192 scaled by 1 or 2 | 640 x 480 with 16 x 16 cells | done, see below |
| DOS Hercules | 720 x 348 1-bit native art | (already native) | done earlier |
| DOS VGA | mode 13h, 320 x 200 | 640 x 480, 16 colours | done, see below |
| Acorn Risc PC | 320 x 256 class mode | 640 x 480, 256 colours | done, see below |
| Acorn Archimedes | 320 x 256 class mode | 640 x 480, 256 colours, with a VGA monitor (A440) | done, see below |
| Commodore 128, 80 column | VDC text and spreadsheet editions | VDC 640 x 200 games | open (the C128 dual screen work is separate) |
| Commodore 64, C64 Ultimate | VIC-II 320 x 200 (bitmap) | none | none |
| MSX2 | screen 5, 256 x 192 | screen 7, 512 x 212 | open |
| Apple IIe 128 KB | Hi-Res 280 x 192 | double hi-res 560 x 192 | open |
| Atari 8-bit | ANTIC E, 128 x 192 in 4 colours | graphics 8 is 320 x 192 in 2 colours | open |
| Mega Drive | 320 x 224 mode | none | none |
| NES, Master System, Game Gear, Game Boy, Lynx | fixed | none | none |
| ZX Spectrum, VIC-20, PET, Plus/4, BBC, CPC, Oric, TRS-80, Sorcerer, Osborne, CP/M | one usable mode for these programs | not examined | open |

## DOS VGA, 640 x 480

Mode 12h, profile `dos-80386-vga-hires`, with the same colour art as the Amiga editions: all games with native art plus
Vector Arena, Crypt Delve and Pong Duel (22 programs) done. The spreadsheet already used 640 x 480; the word processor is
the 80 column text program. Both were built for this profile and run in DOSBox with some typing. Mars Conquest, HCM, Lantern Reach, Thistle Raid: open, no art at this size; Ridgefall stays
320 x 200. Every game was built with Open Watcom and started in DOSBox 0.74 for one screenshot; none was played, PCem and
sound were not checked.

## Atari ST monochrome, 640 x 400

The games that have 1-bit art (the Macintosh set, 16 x 14 pixel cells), plus Vector Arena, Crypt Delve and Pong Duel
(lines and text) and Mars Conquest (its own art): done. Lantern Reach and Thistle Raid: done (native 1-bit drawing at
640 x 400; Thistle Raid uses its 1-bit art at its real size; started in Hatari ST with a few key presses, not played
through). HCM: open, no 1-bit art. The
word processor, spreadsheet and text games already used 640 x 400. Each graphical edition was run in Hatari (ST, EmuTOS)
for one screenshot; none was played, and the STE profile was not run.

## Risc PC, 640 x 480

Mode 28, profile `riscpc-hires`: the games with native art plus Vector Arena, Crypt Delve and Pong Duel done; the two
applications are offered as Wimp tasks. Mars Conquest, HCM, Lantern Reach and Thistle Raid: open. Every game was built and started
in RPCEmu (RISC OS 5.30, Risc PC 610), with a few key presses; all 23 drew their screen and reacted. None was played
through and sound was not checked. The two Wimp applications and the LVGL form were run too. Touchline Football and
Crypt Delve first hung in every edition (the wait for the vertical blank did not return); that is fixed in the runtime.

## Archimedes, 640 x 480

Mode 28, profile `arc-a440-vga` (ARM3, 4 MB, VGA monitor): the same 23 games as the Risc PC. All were built and started
in ArcEm with the ArcLibre ROM, with a few key presses; none was played through. Mars Conquest, HCM, Lantern Reach and
Thistle Raid: open. A3000 (no VGA) keeps 320 x 256.

## Colour Macintosh, 640 x 480

Profiles Macintosh II (13 and 16 inch) and LC III: the games with native colour art plus Vector Arena, Crypt Delve and
Pong Duel (22 programs) draw 512 x 384 in a window. All 22 were built with Retro68 and started on the LC III profile in
Basilisk II (System 7.5.5) with a few key presses; none was played through, sound was not checked. The Mac II profiles have no emulator here.
Mars Conquest, HCM, Lantern Reach and Thistle Raid keep their old picture (no colour art at this size); Color Classic
and PowerBook 165c screens are too small and keep 256 x 192.

## Amiga, Workbench 3.1 high resolution

| Program | Status | Note |
|---|---|---|
| Depot Shift, Cellar Chase, Starfall Guard, Ember Ledges | done | native 16 x 16 art |
| Canyon Strike, Torchlight Crypt, Comet Courier, Sunset Circuit | done | native 16 x 16 art; the road is filled as blocks |
| Orbit Pinball, Metro Planner, Harbor, Watershed, Touchline | done | native 16 x 16 art |
| Bellroot, Floodplain, Kiln Circuit, Glass Archive | done | native 16 x 16 art |
| Flip Fields, Twenty-One Table, Lucky Reels | done | native 16 x 16 art |
| Vector Arena, Crypt Delve, Pong Duel | done | lines and text only |
| Text games | built | Workbench console window |
| Word processor, spreadsheet | done | full screen height |
| Mars Conquest, HCM, Lantern Reach, Thistle Raid | open | they have no art for this size |
| LVGL form | open | its runtime opens its own window size |
| MOD tracker | none | already a 640 x 256 hires screen |

The layout is the game's 32 x 24 cell grid at 16 pixels a cell (512 x 384); the spare 128 pixels of width are not used
yet. Runs were made with the PUAE core (A1200, Kickstart 3.1), keyboard only; sound, mouse and joystick were not checked.
