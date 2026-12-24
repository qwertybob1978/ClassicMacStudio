# Amstrad CPC

ClassicStudio builds C programs for the Amstrad CPC464 and CPC6128 with Z88DK into an AMSDOS disk image (`.dsk`).
This is the text stage: mode 1 (40 x 25) programs, the text editions of the portable games and the spreadsheet. No
bitmap graphics or sound yet.

The program is stored on the disk as `GAME`, so `run"game` starts it. AMSDOS leaves about 38 KB for the program and its
data; the build fails with a message when a program needs more. Games do not keep their options after they end. The
spreadsheet is 8 columns by 20 rows and saves to the disk through AMSDOS (the previous file is kept as `.BAK`).

![The spreadsheet on a CPC6128 after its save and load self-test](../images/platforms/cpc-spreadsheet.png)

## Tutorial: build and run the spreadsheet

1. Install `z88dk` with the [tool installer](../installing-tools.md), or set `Z88DK_HOME`.
2. Install [Caprice32](https://github.com/ColinPitrat/caprice32/releases) with the
   [tool installer](../installing-tools.md) (`-Components caprice32`), or unpack a release into `.local-tools/caprice32`,
   set `CAPRICE32` to `cap32.exe`, or choose its folder under **Tools > Options > Tool directories**. The release
   carries the CPC ROMs.
3. **File > New**, choose **Amstrad CPC**, a profile and **Spreadsheet**.
4. **Build** writes `build/<name>.dsk`.
5. **Build & Run** starts Caprice32 with that disk and types `run"game`.

## Disks

The `.dsk` file is what emulators and floppy emulator devices take. ClassicStudio has **no physical disk writing** for
the CPC: the bundled Greaseweazle tools have no CPC disk definition.

## Checked and not checked

| Checked | Not checked |
|---|---|
| Every offered template builds and fits; in Caprice32 4.6.0 Breakwater Ledger (CPC464), Hockey Club Manager (CPC6128) and the spreadsheet with its save and load self-test (CPC6128, `SELFTEST PASS: SAVED+LOADED`) | Keyboard play, real hardware |
