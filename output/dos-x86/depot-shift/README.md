# Depot Shift (graphics) (MS-DOS (FreeRTOS + LVGL))

![Depot Shift (graphics)](thumbnail.png)

Push crates onto marked spaces in a warehouse puzzle. Graphical version on the portable graphics layer: tiles and sprites instead of characters.

## Download

- [depot-shift.img](depot-shift.img?raw=true)

## Run

Built for: DOS FreeRTOS — 80386 / VGA + VESA (planned, 16 colors).

The `.img` is a data floppy. Write it to a disk, or in DOSBox: `imgmount a <file>.img -t floppy`, `a:`, then run the `.EXE`.

## Source

In ClassicStudio choose **New Project > MS-DOS (FreeRTOS + LVGL) > Depot Shift (graphics)**. The images hold only what that project builds: no ROMs and no system software of the machine's maker.
