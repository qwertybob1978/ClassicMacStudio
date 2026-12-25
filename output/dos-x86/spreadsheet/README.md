# Spreadsheet (MS-DOS (FreeRTOS + LVGL))

![Spreadsheet](thumbnail.png)

A working spreadsheet for 640x480 VGA: toolbar, formula bar, mouse selection and a bar chart. 26 x 100 cells, double precision.

## Download

- [spreadsheet.img](spreadsheet.img?raw=true)

## Run

Built for: DOS FreeRTOS — 80386 / VGA + VESA (planned, 16 colors).

The `.img` is a data floppy. Write it to a disk, or in DOSBox: `imgmount a <file>.img -t floppy`, `a:`, then run the `.EXE`.

## Source

In ClassicStudio choose **New Project > MS-DOS (FreeRTOS + LVGL) > Spreadsheet**. The images hold only what that project builds: no ROMs and no system software of the machine's maker.
