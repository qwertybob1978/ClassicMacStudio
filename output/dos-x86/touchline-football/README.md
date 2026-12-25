# Touchline Cup (graphics) (MS-DOS (FreeRTOS + LVGL))

![Touchline Cup (graphics)](thumbnail.png)

Play a short turn-based football match against a CPU club. Graphical version on the portable graphics layer: tiles and sprites instead of characters.

## Download

- [touchline-football.img](touchline-football.img?raw=true)

## Run

Built for: DOS FreeRTOS — 80386 / VGA + VESA (planned, 16 colors).

The `.img` is a data floppy. Write it to a disk, or in DOSBox: `imgmount a <file>.img -t floppy`, `a:`, then run the `.EXE`.

## Source

In ClassicStudio choose **New Project > MS-DOS (FreeRTOS + LVGL) > Touchline Cup (graphics)**. The images hold only what that project builds: no ROMs and no system software of the machine's maker.
