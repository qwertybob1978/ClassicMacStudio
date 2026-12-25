# Specification: Commodore 64 Ultimate as a new platform (`c64u`)

The Commodore 64 Ultimate (the Ultimate 64 family: U64, U64 Elite and Elite-II, Commodore.net C64 Ultimate) is a Commodore 64 built in an FPGA. It runs original software, but it adds a **programmable CPU clock up to 48 MHz (64 MHz on the Elite-II)**, a **RAM expansion (REU) of up to 16 MB**, cartridge images that run from the device (including large banked types), and a network interface with a REST API. Programs that use these are a different kind of program from an original C64 game, so the IDE treats it as its own platform and not as a variant of `c64`. This document is the platform specification and the plan for the games. Read first: [editor-specs.md](../editor-specs.md) section 1 and 5, [developerManual.md](../developerManual.md), [improvement-manual.md](../improvement-manual.md). Back to the [game progress list](../game-progress.md).

Sources: the Ultimate documentation (<https://1541u-documentation.readthedocs.io/en/latest/>, pages on turbo mode, cartridges, the REST API and the quick guide) and a separate host emulator for the Ultimate in turbo mode, which uses turbo and a 16 MB REU. Items marked **verify on hardware** were not stated in the documentation pages read and must be tested before they are relied on.

## 1. Hardware facts the platform is built on

| Topic | Fact | Source / status |
|---|---|---|
| CPU clock | 1 MHz default, up to **48 MHz** (U64) or **64 MHz** (Elite-II). Speed index is bits 0 to 3 of `$D031`; bit 7 of `$D031` disables badline timing (0 = badlines emulated, 1 = CPU keeps running). Firmware 1.33 or newer. | turbo_mode page |
| Speed tables | **The index means a different speed on each board.** U64: 0=1, 1=2, 2=3, 3=4, 4=5, 5=6, 6=8, 7=10, 8=12, 9=14, 10=16, 11=20, 12=24, 13=32, 14=40, 15=48 MHz. Elite-II: 0=1, 1=2, 2=3, 3=4, 4=6, 5=8, 6=10, 7=12, 8=14, 9=16, 10=20, 11=24, 12=32, 13=40, 14=48, 15=64 MHz. | turbo_mode page |
| Turbo control registers | `$D031` "U64 Turbo Control" is writable only when the firmware's turbo mode is "U64 Turbo Registers" or "TurboEnable Bit"; otherwise it reads `$FF`. `$D030` (bit 0 = turbo enable, 0 = 1 MHz with badlines) is writable only in "TurboEnable Bit" mode. `$D07A`/`$D07B` are SuperCPU-compatible write-only speed registers. No unlock sequence is documented: the user must set the mode in the Ultimate menu. | turbo_mode page |
| Slow paths | Cartridge-port accesses (including SID register access when the SID sockets are used) still run at 1 MHz and still stall on badlines. | turbo_mode page |
| RAM expansion | A CBM 1750/1764 style **REU of up to 16 MB** can be enabled in the menu. Registers: `$DF00` status, `$DF01` command, `$DF02/03` C64 address, `$DF04/05/06` REU address (24 bit), `$DF07/08` length, `$DF09` IRQ mask, `$DF0A` address control. Command `$90` = execute now, C64 to REU (stash); `$91` = execute now, REU to C64 (fetch). A cartridge that uses `$DF00-$DF1F` conflicts with the REU (EasyFlash sub-type 1 keeps it free). | quick guide, cartridges page, project emulator |
| Cartridges | `.crt` images in the VICE format, run from the device (`Run Cartridge`, REST `run_crt`) or installed in `/flash/carts`. Supported types include 0 Normal 8K/16K/Ultimax, 5 Ocean type 1, 8 Super Games, 19 Magic Desk, 32 **EasyFlash**, 60 GMod2 (U2+ and U64), Retro Replay and others. Flash space for installed cartridges is about 3.5 MB on a U64. The pages state **no maximum image size**. | cartridges page; size **verify on hardware** |
| Network | REST API from firmware 3.11, password header `X-Password` from 3.12; also FTP and telnet. | api_calls page |
| SID | A stereo emulated SID is fed from the cartridge slot; writes cannot tell I/O from RAM in `$D400-$D7FF`, so software that uses that RAM region can cause clicks. | quick guide |
| Video, joystick, UltiSID details | not in the pages read | **verify** |
| VIC and CIA timing under turbo | The pages do not say whether the raster counter and CIA timers keep their 1 MHz rate; the platform assumes **frame pacing from the VIC raster, never from counted CPU cycles**. | **verify on hardware** |

## 2. The platform in the IDE

* **Platform id** `c64u`, display name "Commodore 64 Ultimate", family `commodore`. It reuses the VIC-II graphics backend (`retro_gfx_c64.c`, bitmap and sprites) and the SID sound layer of the C64, built with cc65 (`-t c64`), but with its own configuration, runtime modules and deployment.
* **Hardware profiles** (the wizard's hardware choice):

| Profile id | Meaning | Assumed |
|---|---|---|
| `c64u-u64` | Ultimate 64 / Commodore 64 Ultimate | speed table of the U64, REU up to 16 MB, EasyFlash and Magic Desk cartridges |
| `c64u-elite2` | Ultimate 64 Elite-II | speed table of the Elite-II (64 MHz top), same memory |
| `c64u-stock` | the same machine set to 1 MHz with no REU | behaves as a PAL C64 with the Ultimate's deployment; the "compatible" build of an advanced game |

* **Editors:** the same set as `c64` (sprites, tiles, palette, charset, data, sound with SID), plus everything the game profile asks for. The Palette editor keeps the fixed 16 VIC colours, the Sound editor the SID model; there is no change in what the VIC-II can show. What changes is what the **CPU and memory** allow, so the extra capability appears as bigger levels, more units, richer renderers and more sound, not as new graphics modes.
* **Emulator.** VICE (x64sc) with `-reu -reusize 16384` emulates the REU and cartridges, so logic, memory use and banking can be tested on the PC. VICE does **not emulate the Ultimate's turbo registers** (the project's own emulator repository runs VICE in warp mode for that reason): in VICE the turbo calls are accepted and ignored, and speed is tested with warp. Real speed is measured on the device only.
* **Deployment to the device** (the "Run on hardware" command, `UltimateRunner`):
  * Settings: device address (name or IP), password (stored in the credential store, never in the project or in logs), board model (`u64` or `elite2`), the speed index to request, a "test connection" button that calls `GET /v1/info` and shows product and firmware version, and a firmware warning below 3.12 (the password header).
  * Run a program: `POST /v1/runners:run_prg` with the PRG as the body, or `PUT /v1/runners:run_prg?file=<path>` for a file already on the device; a cartridge: `POST /v1/runners:run_crt`. Reset: `PUT /v1/machine:reset`. Header `X-Password: <password>` on every call. The upload form of the POST body is not specified in the documentation: **verify on hardware**, with the PUT route (file on a USB stick or in `/flash`) as the fallback.
  * Writing memory is limited to 128 bytes per call and not to I/O registers; it is not used for deployment.
  * Setting the speed from the IDE (`PUT /v1/configs/<category>/<item>?value=<v>`) is optional; the program sets its own speed through `$D031` (section 4).
* **Toolchain definitions** (`RetroToolchains.cs`, new `c64u` entries): cc65, a linker configuration for each memory model (section 3), the VICE launch with REU, the Ultimate runner, and a cartridge builder (`CrtWriter`, section 3.3) written in C# from the documented CRT format, so no extra tool such as `cartconv` is needed. The CRT writer is tested against the byte layout of the format.

## 3. Memory models and large binaries

The 6510 still addresses 64 KB, so "much larger binaries" means code and data that are **swapped into the 64 KB window** from a cartridge or from the REU.

### 3.1 Models (the game profile chooses one; the Level and Unit editors report the sizes)

| Model | Where the program lives | Size | How code runs |
|---|---|---|---|
| `flat` | one PRG in main RAM | up to about 38 KB | exactly as on the C64 (the existing builds) |
| `reu` | a PRG with a **resident core** plus overlays and assets held in the REU | up to 16 MB of data | the PRG loads, detects the REU, **stashes** its overlays and assets into the REU (from a cartridge bank, a disk file or a data segment of the PRG), then **fetches** what it needs by DMA (`$91`); code overlays are fetched into a fixed overlay area and called through a trampoline (cc65 `ld65` overlays) |
| `crt` | a **cartridge** image of EasyFlash type (banked ROML/ROMH, 16 KB per bank) | up to 1 MB with 64 banks (the maximum the Ultimate accepts is **verify**) | code and data execute in place from the banked ROM at `$8000-$BFFF`; a resident part in RAM switches banks through a small trampoline; assets are streamed to the REU at start when the REU is present |
| `crt+reu` | EasyFlash with sub-type 1 (keeps `$DF00-$DF1F` free) plus the REU | cartridge size plus 16 MB | the fast, large model: the cartridge holds the program and the compressed assets, the REU holds the decompressed working set |

The recommended model for a large game is **`crt+reu`** (EasyFlash type 32, sub-type 1): bank switching is a single register write, the loading time disappears (it runs from the cartridge), and the REU gives random access to megabytes of decompressed art, levels and music. `Magic Desk` (type 19) is the simpler alternative for a game up to about 512 KB without the Flash write interface.

### 3.2 Layout rules

* **Resident core** (always in RAM, about 10 to 16 KB): the VIC backend, the input, the sound player, the DMA and bank routines, the scheduler and the speed management.
* **Overlays** are code or data segments with a name, a load address and a size, produced by the linker configuration (`c64u-reu.cfg`, `c64u-crt.cfg`); the build generates the table of overlays with their REU or bank addresses; `overlay_load(id)` fetches or maps and returns.
* **Assets** (tile sets, sprite frames, maps, mission text, music scores) are packed by the exporter into one **asset file** with a directory (id, offset, length, compression), loaded into the REU at start (or mapped from the cartridge) and read with `asset_fetch(id, dst)`. The Level, Terrain, Unit, Tile and Sound editors' exporters gain a `c64u` output format that writes into this directory instead of C arrays.
* **Compression:** an RLE/LZ decompressor (a small byte-oriented format) so a cartridge holds more; decompression runs at turbo speed.

### 3.3 Cartridge builder

`CrtWriter` (Core) writes the VICE `.crt` format: the 64-byte header (signature `C64 CARTRIDGE   `, version, hardware type 32 for EasyFlash, EXROM and GAME lines, name) and one CHIP packet per 8 KB or 16 KB bank (signature `CHIP`, packet length, chip type, bank number, load address `$8000` or `$A000`, size) with the data. Tests check the header, the packet sequence and the lengths against hand-built examples, and that the image is accepted by VICE (`-cartcrt`) in a test that is skipped without VICE.

## 4. Runtime modules (cc65, shipped like `retro_gfx.h`)

All are small, `static const` friendly, and have no dependency outside cc65.

* `u64_detect.h` / `.c`: `u64_present()` returns the writability test of `$D031` (write `$80`, read back masked with `$8F`, restore; `$FF` readback means "not available"), as the project's emulator does, and never trusts `$D030` bit 0 alone because it reads `$FF` outside "TurboEnable Bit" mode.
* `u64_turbo.h`: `u64_turbo_set(index)`, `u64_turbo_get()`, `u64_turbo_restore()` (called before returning to BASIC or another program), the two speed tables (`U64_MHZ[16]`, `ELITE2_MHZ[16]`) and `u64_turbo_for_mhz(board, mhz)` which maps a requested MHz to the right index for the board named in the profile (an unavailable speed picks the next lower one). `u64_measure_mhz()` **calibrates**: it counts a tight loop over one or more raster frames and returns the effective MHz, so the game adapts its budget without knowing the board.
* `u64_reu.h`: `reu_present()` and `reu_size()` (a non-destructive capacity probe), `reu_stash(c64, reu24, len)`, `reu_fetch(dst, reu24, len)`, `reu_swap`, `reu_verify`, all by the `$DF00` registers with the command values `$90` and `$91` and a wait on the status; a 24-bit address helper; a 64 KB-per-call chunking wrapper for larger blocks.
* `u64_overlay.h`: `overlay_load(id)` (fetch or bank switch) and the trampoline macros; `u64_bank.h`: `bank_select(n)` for EasyFlash (`$DE00`, `$DE02`) and Magic Desk (`$DE00`).
* `u64_frame.h`: frame pacing **from the VIC raster** only (`wait_frame()`), so game speed is the same at every CPU clock; a `work_budget` helper that reports the free cycles in a frame given the measured MHz, used by the games to scale (units updated per tick, renderer detail).
* **Fallback for a plain C64:** when `u64_present()` fails, the game runs at 1 MHz and, if it has the `flat` or compatible profile, takes the original C64 code path; a `crt+reu` game that needs the REU shows "16 MB REU required" and stops cleanly.

## 5. Design rules for games on `c64u`

* **Never count CPU cycles for game time.** Pace from the raster interrupt or the frame wait; all CIA-timer based delays must be removed or rescaled (the existing SID player already follows the frame).
* **Use the speed for work, not for pace:** a higher clock buys more CPU per frame; spend it on simulation size (units, pathfinding), on software rendering (the Sunset Circuit full road, the Ridgefall terrain, the Vector Arena lines) and on decompression, in an adaptive way using `work_budget`.
* **Keep the VIC the limit it is:** resolution and colours are those of the VIC-II (160 x 200 multicolour, 320 x 200 hires, 8 sprites with multiplexing). Do not use cycle-exact raster tricks (FLI, open borders) because the timing assumptions under turbo are not documented.
* **Keep the original sound path** (SID registers) and avoid RAM use in `$D400-$D7FF` (clicks through the cartridge slot SID).
* **Always keep a way back:** call `u64_turbo_restore()` on exit; set turbo only after `u64_present()`.
* **Test twice:** in VICE (logic, REU, banking, warp) and on a real device (speed, firmware differences); results of the hardware checklist (section 9) go into the platform manual.

## 6. Editions of Mars Conquest and Ridgefall on `c64u`

* **Mars Conquest (c64u edition).** The full edition, not the compact one: 48 x 48 maps (64 x 64 does not fit beside the engine in main RAM), up to 48 units and the full tech tree, because the map, unit art, level data and the speech and music scores sit in the REU and the CPU runs at 8 to 20 MHz. Flow-field pathfinding and fog of war run at the desktop rates of the DOS edition (12 units per tick). Art: a 16-colour VIC palette, 2 x 2 tile terrain with edge pieces from the Tiles editor, multicolour sprites for units (8 hardware sprites plus a raster multiplexer; the rest are tile-layer sprites), a bigger sidebar with the minimap. Memory model `crt+reu`; both missions and the test map are assets in the cartridge. Playtime stays about 15 minutes per mission. A `c64u-stock` build offers the compact edition (32 x 32 maps, 20 units) so the game also runs at 1 MHz.
* **Ridgefall (c64u edition).** Playable real time, which the original C64 cannot do. A multicolour 80 x 50 or 160 x 100 column renderer, adaptively sized by `work_budget` (8 to 16 MHz gives about 8 to 12 fps in the estimate; **measure on hardware**), the 128 x 128 terrain and surface tables in the REU or the cartridge, billboards in sprites, distance fog by palette (a 16 colour VIC palette with dither). Memory model `crt+reu`. On `c64u-stock` the game is not offered as real time (the step edition of the Ridgefall spec stays an option).

## 7. Plan: "advanced" editions of the existing games

An advanced edition is the same game, same rules and same ending scripts, recompiled with `-DC64U=1` for the `c64u` platform, using the CPU, memory and cartridge for **more**, never for different rules. Three tiers:

| Tier | What changes | Effort |
|---|---|---|
| **A: parity** | The game builds for `c64u`, runs at the requested speed with raster pacing, and loses every C64 restriction that was only memory: the silent editions get their sound, the games excluded for size are offered | low: build configuration, `Fits` and sound tables |
| **B: enhanced** | Fuller renderers, bigger content from the REU, more of everything the engine already supports | medium: per game |
| **C: extended** | New content that only exists in the advanced edition (extra levels, longer campaigns, bigger maps) as extra assets | content work |

| Game | Tier A | Tier B (enhanced) |
|---|---|---|
| Sunset Circuit | | the **full** road renderer (the reduced tile renderer was needed at 1 MHz), more rival cars, tunnel and weather tiles from the REU |
| Vector Arena | | smooth wireframes with the Bresenham line at turbo, 8 asteroids and a second enemy type |
| Orbit Pinball | **offered** (does not fit the C64: code and tables about 27 KB, cartridge model) | the full 32-bit physics with 4 sub-steps, the long table |
| Metro Planner | **offered** (cartridge model) | a 64 x 64 city, more building types, disasters, a larger event table |
| Comet Courier | sound | a longer world (192 x 24), more foes, parallax backdrop in a second tile layer |
| Canyon Strike, Starfall Guard, Ember Ledges, Torchlight Crypt | | more simultaneous sprites by multiplexing, more levels from the REU |
| Watershed Councils, HCM, Breakwater Ledger | **sound** (silent on the C64) | HCM: the museum photos as larger art banks, more rooms; Watershed: bigger hex maps |
| Bellroot, Floodplain, Kiln Circuit, Glass Archive | | the large expedition maps, more units, longer campaigns |
| Flip Fields, Twenty-One Table, Lucky Reels | | stronger AI search depth (Flip Fields), richer card art |
| Crypt Delve | | the Generator at bigger floors and full-screen map |
| Pong Duel, Depot Shift, Cellar Chase | | extra levels |

Work items, in order: (1) the platform skeleton (section 8, phase 1); (2) tier A for all games, with `Fits` and the sound tables (`GameSoundLibrary.SilentBecause` for `c64u` is empty); (3) tier B for Sunset Circuit, Vector Arena, Orbit Pinball and Metro Planner (the games that were held back by speed and size); (4) the two new games on `c64u`; (5) tier B and C for the rest, with their manuals.

## 8. Implementation phases

1. **Platform skeleton. Implemented** (tested in VICE and against a fake server; the hardware checklist in [hardware-checklist-c64u.md](../hardware-checklist-c64u.md) is open). `c64u` in the platform catalog with its three hardware profiles; `SourceRetroPlatform` for `c64u` reusing the C64 builders; per-profile editors and palette (same as `c64`); the shared C64 linker path with `-DC64U=1`; the VICE runner with the REU options; the `UltimateRunner` (REST client, settings, credential store, test connection) with a fake-server test; `CrtWriter`; the runtime modules of section 4; the hardware checklist document; `PlatformRelevance`, `EditorLayoutTests`, `PlatformEditors` entries; README, user manual, developer manual.
2. **Memory model tooling:** linker configurations for overlays and cartridges, asset directory exporter, overlay table generator, decompressor, the `c64u` output formats of the exporters.
3. **Tier A for the existing games.**
4. **Tier B** for the four held-back games.
5. **Mars Conquest and Ridgefall** `c64u` editions.
6. Remaining tier B and C work.

## 8a. Several SIDs and the voice budget

The Music designer offers 1, 2, 4 or 8 SIDs on `c64u` (`SidLayout`, `SoundEditorAvailability.SidCounts`). Addresses follow the firmware page "Setting up 4 and 8 UltiSIDs":

| SIDs | Addresses | Voices | Notes |
|---|---|---|---|
| 1 | `$D400` | 3 | stock layout |
| 2 | `$D400`, `$D420` | 6 | stereo pair |
| 4 | `$D400`, `$D420`, `$D440`, `$D460` | 12 | address split on A6 |
| 8 | `$D400`, `$D420`, `$D480`, `$D4A0`, `$D500`, `$D520`, `$D580`, `$D5A0` | 24 | split on A7 and A8, automatic mirroring off, 8 filters |

Voice budget: 8 SIDs give 18 music voices and 6 effect-reserved voices (4 SIDs: 9 and 3; 2 SIDs: 4 + 1 shared and 1; 1 SID: 2 + 1 shared). Effects never steal music voices. Each SID has its own filter, so a track can be assigned to a SID in the editor. The N-SID player (`c64sidn.s`) is used above one SID; the original player stays for one SID. The sound layer for games defaults to 1 SID; more SIDs are chosen in the song and need the Game sound re-export.

Not verified (**verify on hardware**): the mixer range of UltiSID 3 to 8 (the documented mixer lists only UltiSID 1 and 2), the 4 and 8 SID address maps on a real device, clicks on voice steals, and the CPU cost of 24 voices at 1 MHz. VICE `-sidextra` was only used to check that the player runs and that write traffic scales; its dump merges chips, so addresses were checked with a 6502 trace in the tests.

## 9. Hardware verification checklist (run on a real device; record results here)

* Detect: `u64_present()` returns true in "U64 Turbo Registers" mode and false in "Off"; `$D030` reading `$FF` is handled.
* Speed: for each index on the U64 and Elite-II, `u64_measure_mhz()` is within 10 percent of the table value; the VIC frame still lasts 20 ms (PAL); CIA timers and raster IRQs behave (the documentation does not say).
* REU: capacity probe of 1, 4 and 16 MB; stash and fetch of 64 KB blocks; DMA speed at 1 MHz and at turbo; the REU together with EasyFlash sub-type 1.
* Cartridge: an EasyFlash image of 64 banks runs from `Run Cartridge` and from REST `run_crt`; bank switching works; the largest image the device accepts (record it; the documentation gives no limit).
* REST: `POST run_prg` and `POST run_crt` upload format and size limit, password header, firmware versions, behaviour of FTP and telnet with the password.
* Sound: SID output with the music player at turbo; clicks from RAM writes in `$D400-$D7FF`.
* VICE comparison: the same build runs in VICE with `-reu -reusize 16384` and gives the same ending scripts.

## 10. Tests

* Platform catalog and layout: `c64u` listed with its hardware profiles; editors shown per profile equal those of `c64`; Mac-only items absent; `EditorLayoutTests` and `PlatformRelevanceTests` entries.
* Toolchain: the cc65 compile of the runtime modules and of one sample per memory model (`flat`, `reu` with a stub, `crt` image); the link map assertions (resident core below `$8800`, overlays in range).
* `CrtWriter`: header and CHIP packet layout, EasyFlash bank order, size limits, a round trip reader in the test.
* `UltimateRunner` against a fake HTTP server: routes, methods, the `X-Password` header, error mapping (403, timeouts), the password never logged.
* Speed and REU modules are tested in VICE (with `-reu`) where the harness exists, and by the hardware checklist otherwise.
* Documentation per the repository rules: README platform list, user manual (setup, deploy, REU, cartridge), developer manual (memory models, modules, formats), `platforms-and-examples.md`.
