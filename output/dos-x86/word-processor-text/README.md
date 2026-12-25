# Word processor (text mode) (MS-DOS (FreeRTOS + LVGL))

![Word processor (text mode)](thumbnail.png)

The same word processor in 80-column text mode with a menu bar and toolbar line: it runs on every PC display.

<!-- no capture -->
No screenshot of this edition yet.

## Download

- [word-processor-text.img](word-processor-text.img?raw=true)

## Run

Built for: DOS FreeRTOS — 8088 / Hercules LVGL 1-bpp (720 × 348).

The `.img` is a data floppy. Write it to a disk, or in DOSBox: `imgmount a <file>.img -t floppy`, `a:`, then run the `.EXE`.

## Source

In ClassicStudio choose **New Project > MS-DOS (FreeRTOS + LVGL) > Word processor (text mode)**. The images hold only what that project builds: no ROMs and no system software of the machine's maker.
