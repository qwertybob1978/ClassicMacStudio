# RetroLink plan

RetroLink is the serial link between ClassicStudio and a machine with a UART: identify the machine, send files, run them,
read console and log output, and debug (memory, registers, breakpoints) where the machine allows it. It grew out of the
[MacStudio Serial Agent](serial-agent-manual.md) and keeps its frame format.

**Nothing here has been tested on real hardware.** "Tested" below means a PC build of the agent core or an emulator.
Every wiring drawing is a **draft**: check it against the machine's service manual before you connect anything.

## Status

| Part | State | How it was checked |
|---|---|---|
| Protocol 2 ([specification](serial-agent-protocol.md#protocol-2-retrolink)) | done | the tests below |
| IDE side (`ClassicMacIde.Core/RetroLink`) | done | scripted peer over loopback TCP; the C agent core over pipes |
| Portable agent core ([platforms/retrolink](../platforms/retrolink/README.md)) | done | built with GCC (strict C89), cc65 and Open Watcom |
| Commodore 64 agent (ACIA cartridge) | first version | VICE: memory, EXEC, breakpoints, registers, resume, console, log, file to disk |
| MS-DOS agent | first version | DOSBox: memory, file transfer, RUN, console, log |
| IDE window (**Window > RetroLink**) | first version | driven against the PC reference agent |
| Macintosh Serial Agent (protocol 1) | unchanged | the IDE session can talk protocol 1; only tried against a scripted peer |
| FreeRTOS DOS agent (`platforms/dos/runtime/dos_agent.c`) | transfer mode corrected | not built or run in this step |
| Amiga, Atari ST, Apple II and others | planned | none |
| Real serial hardware | **open (owner)** | none |

## Audit of what existed before

* Macintosh: a System 7 background agent (protocol 1: PUT over XMODEM-CRC with MacBinary II, RUN, STOP, log records),
  verified in part on Basilisk II ([deployment](serial-agent-deployment.md)).
* MS-DOS: a FreeRTOS task in the LVGL runtime (HELLO, PUT, log records). It required transfer mode 0 although the
  protocol says 1, so no host following the specification could send it a file. It now accepts both. It advertises only
  PUT and has never had an IDE-side peer.

## Design

* **One frame format.** Protocol 2 keeps the MSAG framing and only adds message types, negotiated in HELLO. Protocol 1
  peers (the Mac agent) keep working.
* **C first.** The protocol lives in one C89 core; a machine supplies callbacks. A missing callback is simply not
  advertised, so the IDE never offers what a machine cannot do.
* **Cooperative debugging.** These machines run one program. EXEC calls code and the agent regains control when it
  returns or hits a breakpoint. A program that loops forever cannot be stopped from the IDE: reset the machine.
* **Programs as agents.** A C program can link the core, call `rl_agent_feed` from its main loop and use
  `rl_agent_log` and `rl_agent_console_read` for output and input.
* **Trust.** The link has no authentication: whoever is on the cable can write memory and files. The IDE's TCP listener
  binds to 127.0.0.1 only. Run an agent only while you use it.

## Machines

"Emulator link" is how the agent can be tested without hardware.

| Machine | Serial hardware | Levels | Emulator link | Plan |
|---|---|---|---|---|
| MS-DOS PC | 8250/16550, DB9 or DB25 | RS-232 | DOSBox nullmodem (TCP) | agent done |
| Commodore 64, 128 | SwiftLink/Turbo232-type ACIA cartridge; user port | cartridge RS-232; **user port 5 V TTL** | VICE ACIA (TCP) | cartridge agent done for C64; C128 and user port later |
| Commodore VIC-20, PET | user port (VIA); SuperPET has a 6551 | **5 V TTL** | VICE user port | later, small memory |
| Plus/4 | built-in 6551 on the user port; the C16 has none | **TTL** | VICE | later |
| Amiga 500, 1200 | built-in (Paula), DB25 | RS-232 | WinUAE `TCP://` serial port | next (68000 agent) |
| Atari ST, STE | built-in (MFP), DB25 | RS-232 | Hatari reads and writes files or pipes only | next; needs a pipe bridge |
| Macintosh (68k) | built-in SCC, Mini-DIN-8 (DB9 on 128K/512K) | RS-422 | Basilisk II with a virtual COM pair | move the Mac agent onto the core |
| Apple II | Super Serial Card (6551); IIc built-in | RS-232-compatible | AppleWin SSC (TCP) | after the Amiga |
| Atari 8-bit | SIO bus; RS-232 needs an 850 or similar interface | SIO is **5 V TTL** | to be researched | later |
| ZX Spectrum | Interface 1; 128K has a bit-banged port; 48K none | RS-232 via the interface | to be researched | later |
| BBC Micro, Master | built-in 6850, RS423 | RS423 | to be researched | later |
| Archimedes, Risc PC | 6551 RS423 (A300/A400/A3000 option); PC-style port (Risc PC) | RS423 / RS-232 | ArcEm, RPCEmu: to be researched | later |
| MSX | RS-232 cartridge (8251), not standard equipment | RS-232 | openMSX: to be researched | later |
| Amstrad CPC | add-on serial interface | RS-232 | to be researched | later |
| TRS-80 I/III/4 | RS-232 board (option on some models) | RS-232 | trs80gp: to be researched | later |
| CP/M machines, Exidy Sorcerer, Osborne 1, Kaypro | built-in ports, chip differs per machine | RS-232 | MAME: to be researched | one Z80 core build, per-machine drivers |
| Atari Lynx | ComLynx, a shared single-wire UART | **TTL** | none known | research |
| Sega Mega Drive, Game Gear | EXT connector with an asynchronous mode | **5 V TTL** | to be researched | research |
| Nintendo Game Boy | link port is synchronous, not a UART | TTL | - | not applicable without extra hardware |
| NES, Master System | no UART | - | - | not applicable |
| retrogames.biz replicas | USB and HDMI only per their product pages | - | - | not applicable (hardware audit open) |

## Wiring (drafts, not verified on hardware)

**Read this first.** RS-232 swings to about +/-3 V to +/-15 V. TTL pins of a C64 user port, an SIO bus, a console or a
bare microcontroller tolerate only 0 V to 5 V. **An RS-232 port or adapter connected straight to a TTL pin can destroy
the machine.** Connect unknown pins never, and leave power pins open. With power off, check continuity; then measure the
idle levels before you plug in the PC side.

Each machine needs a serial link to the PC running the IDE: a USB-serial adapter of the right kind (RS-232, TTL or
RS-422). The agents use no hardware handshake.

### A. RS-232 machine with a DB9 port (MS-DOS PC, SwiftLink-type cartridge)

Null-modem cable to an RS-232 USB adapter. Cartridges with a DB9 usually copy the PC pinout: confirm in their manual.

```
 Target DB9 (DTE)            PC adapter DB9 (DTE)
   2 RXD  <------------------  3 TXD
   3 TXD  ------------------>  2 RXD
   5 GND  -------------------  5 GND
   1,4,6,7,8,9   leave open (bridge 7-8 and 4-6-1 at each end only if a port insists on handshake)
```

### B. RS-232 machine with a DB25 port (Amiga, Atari ST, DB25 PCs)

```
 Target DB25 (DTE)           PC adapter DB9 (DTE)
   2 TXD  ------------------>  2 RXD
   3 RXD  <------------------  3 TXD
   7 GND  -------------------  5 GND
```

Use only these three wires. **Amiga:** its DB25 also carries supply voltages (+12 V, -12 V and +5 V on some pins,
depending on the model), so a fully wired 25-way cable or a PC-style adapter plug can damage it. Also never confuse the
serial port with the parallel port, which has the same shell of the other gender.

### C. Commodore 64/128 user port (5 V TTL, for a later user-port driver)

The current agent does **not** use the user port. Use a **5 V TTL** USB-serial cable (not RS-232), and do not connect
its supply wire.

```
 User port (look up the edge connector orientation in the service manual)     5 V TTL adapter
   M      PA2   TXD  ------------------------------------------------------>  RXD
   B      FLAG2 RXD  <---------------------------------------------------+--  TXD
   C      PB0   RXD  <---------------------------------------------------+
   A, N   GND        -------------------------------------------------------  GND
```

With a real RS-232 port instead, put a MAX232 (powered with 5 V) between them: user-port M to T1IN (pin 11), T1OUT (14)
to the PC's RXD (DB9 pin 2), PC TXD (DB9 pin 3) to R1IN (13), R1OUT (12) to B and C; GND to pin 15, +5 V to pin 16, and
the capacitors of the part's data sheet on pins 1 to 6 (1 uF for a MAX232, 0.1 uF for a MAX232A). For 3.3 V machines use
a MAX3232.

### D. Macintosh Mini-DIN-8 (RS-422, Plus and later)

The preferred and documented way is a real RS-422 adapter: see the [connection manual](serial-agent-manual.md). The
classic cable to an RS-232 adapter uses only one half of the differential pair and works over short distances only:

```
 Mac Mini-DIN-8                 PC adapter DB9 (RS-232)
   3 TxD-  ------------------->  2 RXD
   5 RxD-  <-------------------  3 TXD
   8 RxD+  --+
   4 GND   --+------------------ 5 GND
   6 TxD+      leave open
```

The Macintosh 128K and 512K have a DB9 connector with a **different** pinout from a PC, including supply pins: take it
from Apple's hardware reference, never use a PC cable.

### E. Other machines

No pinout is given until it has been taken from the machine's service manual (Apple II Super Serial Card jumper block and
IIc DIN-5, Atari SIO, Spectrum Interface 1, BBC and Acorn RS423 connectors, MSX and CPC interfaces, the CP/M machines,
Lynx, Mega Drive and Game Gear). Editable KiCad drawings under `docs/platforms/<platform>/serial/`, as section 15 of the
platform master plan asks, are still to be made, and each needs an independent review before it is called anything but a
draft.

## Phases and gates

| Phase | Content | Gate | State |
|---|---|---|---|
| 1 | Protocol 2, IDE session, agent core, PC reference agent | core compiles as C89; host tests against the core and a scripted peer | done |
| 2 | C64 and MS-DOS agents, IDE window | end-to-end test in VICE and DOSBox | done |
| 3 | Amiga and Atari ST agents; Mac agent on the core; build and deploy of agents from the IDE | emulator test per agent; Mac baseline unchanged | open |
| 4 | Apple II, the other 6502 machines, a Z80 build of the core for CP/M machines, MSX, Spectrum | emulator test per agent | open |
| 5 | Debugger: source symbols, breakpoints in the editor, step, watch view; interrupting a running program | tests per machine | open |
| 6 | Real hardware: cables reviewed, measured and photographed; HELLO, transfer and stress test | owner's equipment | blocked |

## Real hardware checks for the owner

1. MS-DOS PC with cable A: `RLAGENT COM1 9600`, then **Window > RetroLink** on the COM port: connect, read `F000:0000`,
   send a file, run it. Repeat at 19200 on an 8088 to find the fastest safe rate.
2. Commodore 64 with a SwiftLink-type cartridge at $DE00 (NMI) and cable A at 2400 8N1: connect, write and read `$C000`,
   execute, breakpoint, send a file to drive 8.
3. Macintosh with the Serial Agent: connect from the RetroLink window (protocol 1) as well as from the Serial Agent window.

## Open items against section 15 of the master plan

Flow control and cable profile settings in the IDE, a diagnostic log file, a bootstrap tutorial per machine, KiCad
schematics, and the per-platform status fields (`serial-interface-audit` and the others) for every platform.
