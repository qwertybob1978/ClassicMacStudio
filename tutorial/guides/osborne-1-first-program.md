# Your first Osborne 1 program

This guide builds a text program for the Osborne 1. Building needs only Z88DK. Running it needs MAME, your own Osborne
ROMs and your own CP/M system disk; this run step has not been tried with them yet. The
[Osborne 1 guide](../../docs/platforms/osborne-1.md) lists the profiles and limits. The finished project is in
[samples/osborne-hello](../samples/osborne-hello/).

## 1. Set up

Install the `z88dk` and `mame` components with the [tool installer](../../docs/installing-tools.md). Under
**Tools > Options > Tool directories** set **MAME ROMs** and **Osborne 1 system disk**
(see [ROMs and media](../../docs/roms-and-media.md#osborne-1)).

## 2. Start a project

1. **File > New Project...**
2. Choose the platform **Osborne 1**, the hardware **Osborne 1 (single density)**, **Desktop** and
   **Text screen program**.
3. Name it `Hello`.

## 3. Change the program

Open `src/main.c`. `putchar(26)` clears the screen, `puts` writes a line and the loop around `bdos(CPM_DCIO, 0xFF)`
waits for a key. The screen is 52 columns by 24 rows. Add a line before the `PRESS A KEY` line:

```c
puts("MADE BY ME");
```

## 4. Build

Choose **Build**. It writes `build/hello.com` and the disk `build/hello.imd`. A program that would not fit into the
machine's memory or onto the disk stops the build with a message.

## 5. Run

Choose **Build & Run**. With your system disk set when you built, MAME boots the new disk and Osborne CP/M starts the
program (stored as `AUTOST.COM`). Without it, boot your CP/M disk in drive A, put the built disk in drive B and type
`B:` and then `HELLO`.
