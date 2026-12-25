# Word processor (MS-DOS (FreeRTOS + LVGL))

![Word processor](thumbnail.png)

An LVGL word processor with a toolbar, a page view and a status bar, built with Open Watcom. Hercules and CGA 640 profiles.

## Download

- [word-processor.img](word-processor.img?raw=true)

## Run

Built for: DOS FreeRTOS — 8088 / Hercules LVGL 1-bpp (720 × 348).

The `.img` is a data floppy. Write it to a disk, or in DOSBox: `imgmount a <file>.img -t floppy`, `a:`, then run the `.EXE`.

## Source

In ClassicStudio choose **New Project > MS-DOS (FreeRTOS + LVGL) > Word processor**. The images hold only what that project builds: no ROMs and no system software of the machine's maker.
