# Kiln Circuit (graphics) (MS-DOS (FreeRTOS + LVGL))

![Kiln Circuit (graphics)](thumbnail.png)

Box, kick and guard in a best-of-three match against a CPU or a friend. Graphical version on the portable graphics layer: tiles and sprites instead of characters.

## Download

- [kiln-circuit.img](kiln-circuit.img?raw=true)

## Run

Built for: DOS FreeRTOS — 80386 / VGA + VESA (planned, 16 colors).

The `.img` is a data floppy. Write it to a disk, or in DOSBox: `imgmount a <file>.img -t floppy`, `a:`, then run the `.EXE`.

## Source

In ClassicStudio choose **New Project > MS-DOS (FreeRTOS + LVGL) > Kiln Circuit (graphics)**. The images hold only what that project builds: no ROMs and no system software of the machine's maker.
