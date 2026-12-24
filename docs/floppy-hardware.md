# Floppy hardware

Build the project and choose **Home > Disk image** to export it. Choose **Home > Write to floppy** to use a physical
drive. Both commands also appear in the **Run** menu. Insert a writable disk of the appropriate type. A floppy
write overwrites its contents.

Run the tool installer with `-Components greaseweazle,xum1541` to install both interfaces. Use
`-InstallXum1541Driver` if a connected XUM1541 or ZoomFloppy needs WinUSB setup. Windows 10 and 11 provide the
USB serial driver for Greaseweazle. [Installing tools](installing-tools.md)

| Target | Image made by the IDE | Physical interface and disk |
|---|---|---|
| Macintosh | Raw 400 KB, 800 KB or 1.44 MB HFS `.dsk` containing the application | Greaseweazle, compatible 3.5-inch DD or HD drive and disk |
| MS-DOS | 360 KB, 720 KB, 1.2 MB or 1.44 MB FAT12 `.img` containing `FRTOSGUI.EXE` | Greaseweazle, PC drive matching the selected format |
| Amiga | 880 KB OFS `.adf` with a startup sequence | Greaseweazle, 3.5-inch DD drive and disk |
| Commodore 64 / 128 and C64 Ultimate | `.d64`, `.d71` or `.d81` containing the compiled PRG | XUM1541 / ZoomFloppy with a 1541-compatible, 1571 or 1581 drive as appropriate, or Greaseweazle with a compatible PC drive |
| Apple II | 140 KB ProDOS-order `.po` from the build | Greaseweazle, compatible 5.25-inch drive and disk |
| C128 CP/M | 800 KB `.d81` containing the compiled `.COM` | Greaseweazle with a compatible 3.5-inch DD drive, or XUM1541 / ZoomFloppy with a 1581 and OpenCBM `imgcopy` |

Boot the target OS separately for Macintosh, DOS and C128 CP/M data disks. The Apple II build uses your own ProDOS
template. The Amiga image starts the program from its own startup sequence on a compatible Kickstart machine.
[Installing tools and supplying system media](installing-tools.md)

For Macintosh, use 400 KB or 800 KB with double-density media. The 1.44 MB format needs high-density media and a
SuperDrive or compatible drive on the Macintosh. The 400 KB image uses HFS and needs a Macintosh that can mount HFS
volumes. The 1.44 MB export uses Retro68's HFS utilities.
[Apple SuperDrive format guide](https://savagetaylor.com/TIL/TIL04545.pdf)

![Macintosh floppy format picker](images/apps/floppy-mac-format.png)

For DOS, select 360 KB for a 5.25-inch DD drive, 1.2 MB for a 5.25-inch HD drive, 720 KB for 3.5-inch DD, or
1.44 MB for 3.5-inch HD. The boot sector identifies the FAT12 geometry and the disk opens from an existing DOS
installation. [Greaseweazle IBM media definitions](https://github.com/keirf/greaseweazle/blob/master/src/greaseweazle/data/diskdefs_ibm.cfg)

![DOS floppy format picker](images/apps/floppy-format.png)

For Commodore disk images, choose D64 for a 1541-compatible drive, D71 for a double-sided 1571 disk, or D81 for
a 1581 disk. Edit the volume name and two-character disk ID to identify the floppy.
[VICE disk image format reference](https://vice-emu.sourceforge.io/vice_17.html)

![Commodore disk format and label settings](images/apps/floppy-commodore-format.png)

## Setup wizard

Choose **Tools > Floppy Setup Wizard** to set up an interface step by step. The wizard also opens the first time you
choose **Write to floppy** while no floppy tool is found; cancel it to prepare an image without hardware.

1. **Interface.** Commodore disks offer XUM1541 / ZoomFloppy or Greaseweazle. Other disks use Greaseweazle.
2. **Tool.** The IDE shows the folder it found. Browse to another one, or run the tool installer and choose
   **Check again**.
3. **Hardware.** Select **Detect**. Greaseweazle reports its board and firmware. XUM1541 reports the drive at the IEC
   device number and checks that it can write the disk format.
4. **Drive test.** For Greaseweazle, set the drive select, drive type and speed, then **Measure speed**. **Write test
   track** overwrites and verifies the first track of a scratch disk. For XUM1541, **Read disk directory** changes
   nothing, and **Format test disk** (D64 only) erases a scratch disk. Both destructive tests need a successful
   detection and ask before they run.
5. **Save.** Review the results and choose **Finish**. You can finish with tests failed or not run.

A failed check says what to try. The wizard never updates firmware.

![Floppy setup wizard, choosing the interface](images/apps/floppy-setup.png)

## Greaseweazle

1. Install the Windows tools through the IDE installer or the [Greaseweazle releases](https://github.com/keirf/greaseweazle/releases). Use
   version 1.17 or later for ProDOS-order Apple II images.
2. Use a PC-style drive with the correct data cable, drive-select jumper and power supply. On a twisted PC cable,
   match A or B to the drive's connector. For a straight Shugart cable, match the numbered selection to the jumper.
   Check the pinout before connecting a 26-pin drive or any drive with a proprietary connector.
3. In **Tools > Options > Greaseweazle**, choose the folder containing `gw.exe`. Leave the serial port blank for
   automatic detection, or use **Refresh ports** and select its COM port. Select **Detect** to run `gw info` and see
   the detected board and firmware.
4. Select the drive and set its type for that slot. An incompatible configured drive blocks writing. The dialog
   warns when using an HD drive on DD media or an 80-track 5.25-inch drive on 40-track media. Set the density-select
   pin only if the drive requires a specific level.
5. Select verification retries and expected spindle speed. Most drives run at 300 RPM and some
   5.25-inch HD drives run at 360 RPM. Insert a disk and use **Check speed**. The write dialog can repeat the
   measurement and asks for confirmation if the result differs by more than 3 RPM.
6. Enable double-stepping only when using a compatible 80-track drive for short-format media. Enable track
   pre-erasing if your drive or media needs it. Save the settings and use the density indicated in the table.

The IDE uses `gw write --format=… --drive=… --retries=…`. Verification is enabled by default. If detection or writing
fails, check the USB cable, drive power, select jumper, ribbon orientation and disk write-protect tab.
[Greaseweazle setup and documentation](https://github.com/keirf/greaseweazle/wiki)

## XUM1541 and ZoomFloppy

1. Install OpenCBM with its XUM1541 plugin and the USB driver recommended for your adapter. Connect the powered
   Commodore drive to the adapter's IEC port. [OpenCBM installation guide](https://opencbm.trikaliotis.net/)
2. In **Tools > Options > XUM1541**, choose the folder containing `cbmctrl.exe` and the copy program for your disk.
   Select **Detect** to run `cbmctrl --adapter=xum1541 detect`.
3. Select the drive's IEC device number (8–11). Use **auto** transfer for D64 unless your setup needs another mode.
   D81 uses the original transfer mode on a 1581. Save the settings.
4. Insert a writable disk. Blank 1541 disks can be formatted from the write dialog if `cbmformat.exe` is installed.
   Format double-sided 1571 and 1581 disks on the Commodore first. For D64 and D71 the IDE sends the image to the selected device with `d64copy`; for D81 it
   uses `imgcopy`. When verification is enabled, it reads the disk back to a temporary file and compares the bytes.
   [d64copy reference](https://opencbm.trikaliotis.net/opencbm-21.html) · [imgcopy reference](https://www.gsp.com/cgi-bin/man.cgi?section=1&topic=imgcopy)

## Prepare, write and verify

- **Prepare only…** saves the image and displays the planned commands and image SHA-256 without starting the tools.
- **Write floppy** shows the interface, drive, format and image size before starting. The dialog flags source changes
  newer than the compiled file. If you cancel a write, rebuild if needed and write the entire image again.
- On the XUM1541 route, the confirmation shows the detected drive and the existing Commodore disk label when readable.
  The optional reset affects every device on that IEC bus. The IDE waits for a successful formatter status if you
  selected 1541 formatting. [OpenCBM drive commands](https://opencbm.trikaliotis.net/opencbm-18.html) · [1541 formatter](https://opencbm.trikaliotis.net/opencbm-19.html)
- **Configure…** opens the selected interface's settings. **Tools > Floppy Hardware** opens the same settings from the IDE.
- **Copy diagnostics** copies the progress and tool output. **Open log** opens the saved report. Completed, failed
  and cancelled writes save a log under
  `%LOCALAPPDATA%\ClassicStudio\floppy-logs` by default.

![ClassicStudio write dialog and interface selection](images/apps/floppy-write.png)

## Atari 8-bit and ZX Spectrum +3 disks

| Platform | Image | Written as | Drive |
|---|---|---|---|
| Atari 8-bit | `.atr`, 90 KB, FM, 40 tracks x 18 sectors x 128 bytes | `atari.90` | 5.25-inch, 40 tracks |
| ZX Spectrum +3 | `.dsk`, 180 KB, MFM, 40 tracks x 9 sectors x 512 bytes | `zx.3dos.ss40` | the +3's 3-inch drive or a 3.5-inch replacement |

Greaseweazle is given the bare sector data (`.img`), without the `.atr` header or the `.dsk` track headers; **Prepare
image** saves that file beside the image. Neither has been written to physical media yet.

## Atari ST disks

| Image | Written as | Drive |
|---|---|---|
| `.st`, 720 KB FAT12, 80 tracks x 2 sides x 9 sectors (an `.msa` choice writes the same disk) | `atarist.720` | 3.5-inch |

TOS programs and games are placed in `AUTO` and start at boot. Writing to a physical disk has not been tried.

## MSX disks

MSX builds give a `.dsk` in FAT12: 720 KB double sided (`msx.2dd`) or 360 KB single sided (`msx.1dd`), written to a
3.5-inch drive. It holds the program and `AUTOEXEC.BAT`, and MSX-DOS only when you provide it (see the
[MSX guide](platforms/msx.md#disk-programs)). The 720 KB image has been read back with openMSX's disk manipulator and
converted by Greaseweazle without hardware; nothing has been written to physical media.

## Verification status

Image export, command construction and process handling are covered by the software tests.

| Hardware checklist | Status |
|---|---|
| Greaseweazle host tools launch | Verified with version 1.23 |
| OpenCBM and XUM1541 plugin load | Verified with version 0.4.99.104 |
| USB device detection and Greaseweazle spindle speed on the connected drive | Pending |
| Physical DOS, Amiga, Macintosh, Apple II and C128 CP/M writes and read-back | Pending |
| XUM1541 D64 format and write on a 1541, D71 write on a 1571 and D81 write on a 1581 | Pending |
| Launch from written disks on real machines and hardware failure cases | Pending |
