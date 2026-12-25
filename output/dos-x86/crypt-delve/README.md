# Crypt Delve (graphics) (MS-DOS (FreeRTOS + LVGL))

![Crypt Delve (graphics)](thumbnail.png)

Descend five seeded floors and find a way out of the crypt. Graphical version on the portable graphics layer: tiles and sprites instead of characters.

## Download

- [crypt-delve.img](crypt-delve.img?raw=true)

## Run

Built for: DOS FreeRTOS — 80386 / VGA + VESA (planned, 16 colors).

The `.img` is a data floppy. Write it to a disk, or in DOSBox: `imgmount a <file>.img -t floppy`, `a:`, then run the `.EXE`.

## Source

In ClassicStudio choose **New Project > MS-DOS (FreeRTOS + LVGL) > Crypt Delve (graphics)**. The images hold only what that project builds: no ROMs and no system software of the machine's maker.
