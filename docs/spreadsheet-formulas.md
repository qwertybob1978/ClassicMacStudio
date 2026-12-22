# Spreadsheet formula language and file format

The Spreadsheet example (New Project, Desktop application, "Spreadsheet") is the same portable C engine
(`sheet.c` / `sheet.h`) on every platform. This page describes what you can type into a cell and how a sheet is saved.

## Cells

A cell holds one of:

| You type | The cell is |
| --- | --- |
| `12`, `-3.5`, `.25`, `1.5E3` | a number |
| `=...` | a formula |
| `'007` | text (the apostrophe forces text and is not shown) |
| anything else | text |

Cells are named by column letter and row number: `A1` is the top left cell. Columns run A to Z (fewer on small
machines, see the table below) and rows from 1.

## Formulas

* Operators: `+ - * / ^` (power, right associative), unary minus, parentheses. Precedence from high to low:
  `^`, unary minus is lower than `^` (so `-2^2` is `-4`), `* /`, `+ -`, then the comparisons `= <> < > <= >=`
  (result 1 or 0).
* References: `B3`, absolute parts with `$` (`$A$1`, `A$1`, `$A1`). A reference outside the grid is `#REF!`.
* Ranges: `A1:B10` (used by the functions below).
* Functions (case insensitive): `SUM`, `AVERAGE` (or `AVG`), `MIN`, `MAX`, `COUNT`, `IF(test, then, else)`, `ABS`,
  `ROUND(value, digits)`, `SQRT`, `INT`, `MOD`. Text cells inside a range are ignored by `SUM`, `AVERAGE`,
  `MIN`, `MAX` and `COUNT`.
* Recalculation follows the dependencies: a cell is always calculated after the cells it uses, whatever the order
  they were typed in.

## Errors

| Shown | Meaning |
| --- | --- |
| `#DIV/0!` | division by zero |
| `#REF!` | a reference outside the grid (for example after replicating a formula off the edge) |
| `#CIRC!` | the formula depends on itself, directly or through other cells |
| `#NAME?` | unknown function name or cell-like name |
| `#VALUE!` | text used where a number is needed |
| `#NUM!` | a result that is not a number or is too large |
| `#ERR!` | a formula that cannot be parsed |
| `#DEPTH!` | the formula is nested too deeply |

An error in one cell is passed on to every formula that uses it.

## Showing numbers

A number is always shown completely when it fits the column. When it does not, the display is reduced step by step:
fewer decimals, then (double precision builds) scientific notation such as `1.23E+06`. Only when even that cannot
fit does the cell show `###`. Text is cut off at the column border (the formula bar always shows the full content).
Narrow columns show errors as `#ERR`.

Formats: `Gen` (general, up to the column width) or a fixed number of decimals 0 to 9 (the `.0-` and `.0+` tools).

## What each platform offers

| Platform | Grid (columns x rows) | Numbers |
| --- | --- | --- |
| Macintosh (System 6/7, Retro68) | 26 x 100 | double |
| MS-DOS (VGA 640x480, Open Watcom) | 26 x 100 | double |
| Amiga (Intuition, amiga-gcc) | 26 x 100 | double (IEEE math library) |
| Commodore 128 (cc65) | 20 x 26 | 32-bit fixed point, 2 decimals |
| Commodore 64 (cc65) | 10 x 30 | 32-bit fixed point, 2 decimals |
| Apple II (cc65, enhanced //e, 80 columns) | 8 x 20 | 32-bit fixed point, 2 decimals |
| CP/M (Z88DK) | 16 x 50 | 32-bit fixed point, 2 decimals |

The limits come from the memory of each machine, not from the engine: the engine takes its sizes from the
macros `SS_COLS`, `SS_ROWS`, `SS_POOL` (bytes for cell text and formulas) and `SS_STACK` (evaluation depth), and
`SS_FIXED` selects the fixed point number type. The defaults are chosen in `sheet.h` per compiler.

## File format

Sheets are saved as plain text, one line each:

```
SHEET 1
W <column letter> <width>            (only columns whose width is not the default)
<cell> <kind> <format> <content>
```

* `kind` is `N` number, `T` text, `F` formula, `E` error cell (stored as its formula).
* `format` is `g` (general) or a digit 0 to 9 (decimals).
* The content is the text as typed; a formula starts with `=`. Text that would be read as a number or formula is
  saved with a leading apostrophe.

Example:

```
SHEET 1
W A 14
A1 T g Item
B1 T g Price
A2 T g Pens
B2 N 2 3.25
B3 F 2 =SUM(B2:B2)*2
```

## Commands

On the Mac the commands are in the menus and the toolbar. On DOS and the Amiga the toolbar is clickable and the keys
are F2 (edit), F5 (go to), F9 (chart on or off), Ctrl-S / Ctrl-O (Amiga-S / Amiga-O) for save and open, Esc to quit.
On the 8-bit machines (C64, C128, Apple II) and CP/M the commands follow the VisiCalc style: type `/` and a letter:
`/S` save, `/L` load, `/B` blank a cell, `/C` clear all, `/F` format, `/R` replicate, `/W` width, `/G` go to,
`/V` bar chart, `/Q` quit. Typing starts editing the active cell; `=` starts a formula; Enter commits and moves down.
