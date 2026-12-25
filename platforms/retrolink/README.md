# RetroLink agent

The target side of the [RetroLink](../../docs/retrolink-plan.md) serial link, written in C so that C programs can use it
too. **Not tested on real hardware.**

| Path | What |
|---|---|
| `include/retrolink.h`, `src/retrolink.c` | portable agent core (C89, no heap) |
| `c64/` | Commodore 64 with a SwiftLink-type ACIA cartridge at $DE00 (cc65) |
| `dos/` | MS-DOS with an 8250/16550 port (Open Watcom) |
| `host/` | reference agent for the PC (standard input and output), used by the tests |
| `build.ps1` | `-Target c64`, `dos` or `host` |

## Run an agent

* **C64:** `build.ps1 -Target c64` makes `build\rlagent.prg`. Load and `RUN` it. Settings: 2400 8N1, cartridge
  interrupt NMI. In VICE: enable the ACIA at $DE00 with NMI, plain 6551 mode, and point RS232 device 1 to
  `127.0.0.1:25232` at 2400 baud; then in the IDE choose **Wait for an emulator** and connect.
* **MS-DOS:** `build.ps1 -Target dos` makes `build\RLAGENT.EXE`. Run `RLAGENT [COM1|COM2] [baud]`; Esc quits. In DOSBox:
  `serial1=nullmodem server:127.0.0.1 port:25232 transparent:1`, start the IDE's wait first.

## C64 limits

Code started with EXEC must end with `RTS`, must not use zero page `$02-$1F`, and cannot be interrupted from the IDE.
The agent refuses writes to `$0000-$001F`, to itself (from `$0801` to the end of its data) and to its C stack
(`$C800-$CFFF`); `$4000-$7FFF` and `$C000-$C7FF` are free. Up to four breakpoints, in RAM only, removed when hit.
Files are written to drive 8 as PRG files.

## Put the agent into your own C program

```c
static rl_platform platform;      /* set write, and only the callbacks you offer */
static rl_agent agent;

platform.write = my_serial_write;
rl_agent_init(&agent, &platform, "My machine", 0x6502);
for (;;) {
    while (my_serial_has_byte()) rl_agent_feed(&agent, my_serial_read());
    /* your program; rl_agent_log(&agent, 1, "text") sends a line to the IDE */
}
```

A platform with a slow processor should receive by interrupt into a buffer: polled reception loses bytes while a frame is
being checked. Define `RL_MAX_PAYLOAD` (at least 64) to save memory.
