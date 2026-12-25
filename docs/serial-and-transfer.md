# Serial and transfer components

Serial port, terminal, XMODEM and ZMODEM support for the Macintosh target.

The Serial Port component uses the Macintosh Modem or Printer serial driver.
Mini vMac does not provide serial-device passthrough; test transfers with
real serial hardware or an emulator backend that exposes a serial connection.
The IDE's **Window → Serial Terminal** opens a Windows COM port as an ASCII
8-N-1 terminal. It also configures Basilisk II's `--seriala` (Modem) or
`--serialb` (Printer) endpoint for the next run. A virtual null-modem pair is
required to connect the two endpoints; this IDE does not install or create a
virtual COM driver. On Windows, [com0com](https://com0com.sourceforge.net/)
can provide the paired virtual serial ports; configure one endpoint for the IDE
terminal and its partner for Basilisk II. If com0com is unsupported on your
Windows version, [Eterlogic Virtual Serial Ports Emulator
(VSPE)](https://eterlogic.com/Products.VSPE_Download.html) is another option;
check its current Windows support and licensing. The configured VSPE pair
COM30 (IDE) and COM31 (Basilisk II Serial A / Modem) has been verified at
9600 baud, 8-N-1, with successful traffic in both directions. This validates
the Basilisk II emulator path only, not a physical Macintosh connection.

Open [the Serial Terminal demo project](../tutorial/samples/serial-terminal/SerialTerminal.cmideproj)
to inspect and build the Color Classic sample. Configure Basilisk's COM port
and its paired IDE COM port in the terminal window, apply the Basilisk
settings, connect the IDE endpoint, then choose **Run → Basilisk II** and
**Build & Run**. The guest application opens its Modem component at 9600 baud,
8-N-1, and sends/receives ASCII lines. The COM30/COM31 pair has been verified
with successful host-to-guest and guest-to-host exchanges.

The generated XMODEM implementation supports checksum, CRC, and 1K variants;
the ZMODEM implementation supports CRC-16/CRC-32 negotiated transfers and
bounded memory-buffer receive. See the [Macintosh guide](platforms/macintosh.md#ide-serial-terminal-and-demo-project)
for APIs, limits and protocol notes.

## RetroLink

Transfer, run and debug over a serial line for machines with a UART (Commodore 64 and MS-DOS so far): see the
[RetroLink plan](retrolink-plan.md).
