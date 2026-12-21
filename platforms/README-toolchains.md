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

## C128 CP/M status

Z88DK builds the CP/M `.com`. Use `z88dk-ticks` as a separate headless check with scripted input for interactive programs. When the owner's CP/M 3 system disk is available (`CPM128_SYSTEM_DISK`, or any `.d71` in `.local-tools/cpm128`; it is never shipped), Build & Run also writes the program onto a generated 1581 data disk (`build/<name>.d81`) and starts VICE `x128` in 80 columns at normal speed with the system disk in drive A (true 1571) and the data disk in drive B. At the `A>` prompt type `B:` and then the program name; Hello World was verified this way. The 1581 CP/M layout (found by letting CP/M write a file onto a blank disk and diffing the image) is: 1 KB records, 5 per CP/M track, 2 KB blocks, 128 directory entries, 8-bit block pointers, and the CP/M area starts 4 tracks (20,480 bytes) into the image even though `SHOW` reports 0 reserved tracks. `Cpm1581DataDisk` writes exactly that. Writing onto the system `.d71` itself is not supported: its zoned GCR layout uses a CP/M-specific interleave that was not reproduced.

## Graphics hardware catalogs

Every platform lists all regular graphics hardware, taken from the emulator that is authoritative for it:

- **x86 / DOS (PCem):** all 47 graphics adapters PCem emulates (MDA, Hercules, InColor, CGA variants, EGA, VGA, ISA SVGA, VLB/PCI accelerators, 3dfx), with the display modes each family can do. Each card and mode is a selectable profile (`dos-pcem-<card>-<w>x<h>x<bpp>`). The FreeRTOS runtime has two display backends: Hercules 720x348 (`hgc.asm`) and CGA 640x200 1-bpp (`cga640.c`, chosen with `FREERTOSX86_DISPLAY=cga640`). Cards without a runtime display backend are design-only. Build & Run writes `build/pcem.cfg` with the card and a suitable machine (XT, AT or Pentium PCI board) unless the project has its own `pcem.cfg`. The list is checked against PCem's own `video.c` in the tests.
- **Amiga (WinUAE / Cloanto):** native chipsets per machine (A500 OCS, A500 Plus, A600, A2000 and A3000 ECS, A1200 and A4000 AGA) with Lores, Hires, interlaced, EHB, HAM6/HAM8, Super-Hires and Productivity modes, plus every RTG board WinUAE lists (Zorro II/III, PCI, DraCo, Ateo, GVP, UAE graphics). RTG profiles are design-only: they need Picasso96 or CyberGraphX in the guest system. The board ids are checked against the installed WinUAE.
- A500 (Kickstart 1.3) boots Workbench 1.3 from the Cloanto floppy; type `Project:amidemo` at the CLI to run the program. Kickstart 2.0 and newer machines run it from the mounted project folder automatically (verified on the A4000 profile).
- **Commodore 64 (VICE):** all seven VIC-II revisions VICE emulates (6569, 6569R1, 8565, 6567, 6567R56A, 8562, 6572: C64, C64C, old PAL/NTSC and the PAL-N Drean) in standard text, multicolor text, extended-color text, hires bitmap and multicolor bitmap modes. Build & Run starts `x64sc -VICIImodel <model>`; the model ids are checked against the installed VICE.
- **Apple II (AppleWin):** every machine type AppleWin lists (Apple ][, ][+, ][ J-Plus, //e original and enhanced, TK3000 //e, Base64A, Pravets 82/8M/8A) in the modes it can do: text, Lo-Res, Hi-Res, 80-column text, Double Lo-Res, Double Hi-Res (//e) and the VidHD card's Super Hi-Res. The five machines with a `-model` command-line value run directly; the clones are design-only until selected in AppleWin's own configuration.
- **Commodore 128 (VICE x128, CP/M profile):** the C128 and C128 DCR, each with a 16 KB or 64 KB VDC, PAL or NTSC, in the VDC 80-column text, monochrome bitmap, 16-color bitmap and interlaced 640 x 400 bitmap modes (colors need 64 KB of VDC memory) and the 40-column VIC-IIe display. Build & Run starts `x128 -model <c128|c128dcr> -pal|-ntsc -VDC16KB|-VDC64KB`.


## Amiga LVGL runtime

`platforms/amiga/runtime` brings LVGL v8.3 (the copy under `platforms/dos/runtime/third_party/lvgl-v8.3` is used by reference, not duplicated) to the Amiga:

- `amiga_gui.c`: opens an Intuition custom screen (320x256 PAL lores) with a borderless backdrop window for input. LVGL renders 8-bit RGB332 into a full-frame chunky buffer (direct mode); the flush callback converts the dirty rows to bitplanes (`c2p.c`) straight into the screen bitmap. Mouse and keyboard come from IDCMP (Esc quits), the tick comes from `DateStamp`, and LVGL's heap is `AllocMem` (`amiga_mem.c`). The program asks for a 256-colour (8 bitplane) screen only when Kickstart 3.0+ reports the AGA chip set, otherwise 5 bitplanes / 32 colours (OCS/ECS), where every RGB332 value is mapped to the nearest entry of a fixed 32-colour palette.
- `c2p.c`/`c2p.h`: plain C chunky-to-planar, palette and RGB332 helpers; unit-tested on the host with gcc (`AmigaC2pTests`, skipped when gcc is missing).
- `build.sh`: builds LVGL (objects cached in the project's `build` folder), the runtime and the project's `src/*.c` with amiga-gcc in WSL (`CPU=68000` default, `CPU=68020` optional). `SourceBuildPlan` uses it automatically for Amiga projects whose sources include `lvgl.h`; Build & Run then starts the existing WinUAE profile.
- A project provides `void form_create(lv_obj_t *screen)`. The "LVGL form" template of the Amiga platform designs it in the IDE: the Amiga designer has the same LVGL widget catalogue and ribbon groups as DOS (shared code in `FreeRTOSx86WidgetCatalog` / `FreeRTOSx86GuiCodeGenerator.GenerateFormFunction`) and writes `src/form.c` on build.
- Examples: `examples/lvgl-form` (hand-written widget sample) and `examples/lvgl-form-generated` (output of the designer template), each with a WinUAE screenshot.

Verified live in WinUAE (Cloanto Kickstart files read in place): both forms run on an A500 Plus (ECS, Kickstart 2.04, 32 colours) and on an A1200 configuration; the screenshots show the running forms. Not verified: the 256-colour AGA path. On this machine WinUAE's A1200 hardware reports Alice 0x23 / Lisa 0xF8, but Kickstart 3.1 leaves the AA bits of `ChipRevBits0` clear and refuses an 8-plane screen (OSERR_TOODEEP), so the runtime falls back to 32 colours there; the AGA branch is implemented and untested. Colours in the WinUAE window look more saturated than the palette values (blue appears cyan); the palette registers read back correctly (`GetRGB4`), so this looks like the emulator's display rather than the program, but it was not tracked down. The runtime and sample builds use `-m68000`, so they also run on an A500.

## Widget kinds (ribbon gallery)

The Widgets ribbon tab shows only the widgets of the current project's platform, one ribbon group per `WidgetKind` in the fixed order of `WidgetKinds.Order` (Buttons and toggles, Text and input, Selection, Values and indicators, Containers and layout, Menus and dialogs, Data and charts, Graphics, Platform-specific). Empty kinds are hidden; a platform without widgets hides the tab.

To adopt it in a new widget registry (Amiga LVGL, C64/C128 PETSCII, ...) set the one property on the definition: `new DesignerWidgetDefinition(...) { Kind = WidgetKind.Selection }`. When `Kind` is not set it is inferred from the widget id (after an `lvgl-` prefix) and the toolbox category by `WidgetKinds.Infer`; ids that infer nothing land in Platform-specific. Use `WidgetKind.PlatformSpecific` for widgets that exist on one platform only. The tests (`WidgetKindTests`) require that every widget of the Mac and DOS registries has an explicit non-fallback kind; add your platform to the list there.
