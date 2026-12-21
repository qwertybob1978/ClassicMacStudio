# Debugging Mac applications (spike findings)

Status: the debug target works end to end from scripts. The IDE panes are not
built yet.

## What works

A Retro68 68k application runs in **MAME's Macintosh Plus** (`macplus`) and is
debugged with `gdb-multiarch` through MAME's built-in **gdb stub**. A
breakpoint in a `user_events.c` handler hits with a correct call stack:

```
#0 NotepadSaveClick  <- DispatchUserControlEvent <- BridgeProcessRequest
   <- MacStudioRunForm <- main <- _start
```

Run it with `scripts/wsl/mame-debug.sh` (see its header). Setup is
`scripts/wsl/mame-prepare.py`.

## Why MAME

| Emulator | Debug stub | Verdict |
|---|---|---|
| Mini vMac, Basilisk II | none | used for Build & Run/Test only |
| QEMU `q800` | gdb stub (`-s`) | needs a 68040 Mac OS install disk, not available here |
| **MAME `macplus`** (0.242) | `-debug -debugger gdbstub` | **works** with the System 7.0.1 volume |

## Setup facts (learned the hard way)

- MAME needs the Plus ROM as two chips: even bytes are `342-0341-c.u6d`, odd
  bytes are `342-0342-b.u8d`. `mame-prepare.py roms` writes them to
  `~/mame/roms/macplus/`, with a 1 KB placeholder `341-0332-a.bin` for the
  keyboard controller (MAME warns about its checksum and runs).
- MAME's SCSI disk needs an Apple partition map with a real driver. A raw HFS
  image (what Mini vMac boots) does not boot. `mame-prepare.py image` prepends
  the 96-block header (driver descriptor, map, `Apple_Driver43`) of an existing
  image to the raw System volume.
- gdb **must** run `set endian big` and `set architecture m68k` before
  `target remote localhost:23946`. Without it the registers look byte-swapped
  (the PC reads `0x2a004000` instead of `0x0040002a`).
- MAME starts halted. Use `continue`, and interrupt gdb (SIGINT) to stop the
  guest; `-nothrottle` makes the boot take about 40 s of wall time.
- MAME's gdb stub takes no memory-map or `file` hints: load symbols yourself.

## Mapping symbols to the loaded code

Retro68 writes `<app>.code.bin.gdb`, an ELF linked at address 0. The Segment
Loader places the code at a run-time address, so:

1. Take the first 12 bytes of a function from `.text` (`objcopy -O binary`).
2. Stop the guest after the app has loaded and run
   `find /b 0x0, 0x400000, <bytes>` in gdb. The hit minus the function's ELF
   offset is the **code base**.
3. Replay with `add-symbol-file <elf> <base>` and set breakpoints by name.

The guest boots identically each run, so the base from run 1 is valid in run 2
(the script relies on this). A product version should replace the search with a
generated `MacStudioDebugAnnounce()` that reports the code base (for example
through the Serial Agent or a known low-memory slot), so no replay is needed.

Known gap: gdb reports `Dwarf Error: DW_FORM_line_strp`, so there are no source
lines yet, only function names. Compiling with `-gdwarf-4` did not help (the
`.debug_line_str` section is lost in Retro68's link step); a newer gdb or a
linker-script change is the next thing to try.

## Next stages (not done)

- **DB1 engine:** a GDB/MI client in `ClassicMacIde.Debug` (breakpoints,
  continue, step, stack, locals), tested with recorded transcripts.
- **DB2 panes:** breakpoint margin, current-line highlight, Call stack,
  Variables and Watch panes.
- **DB3 Mac views:** Pascal strings, `Rect`/`Point`, handles, the A5 world.
- **DB4 hardware:** trace records over the Serial Agent.
