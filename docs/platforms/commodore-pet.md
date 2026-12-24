# Commodore PET

ClassicStudio builds C programs for the PET with cc65 into a `.prg` file and runs them in VICE (`xpet`). This is the
text stage: character programs and the text editions of the portable games. There are no graphics or sound back ends.

| Profile | Screen | `xpet -model` |
|---|---|---|
| PET 4032 (32 KB) | 40 x 25 | `4032` |
| PET 8032 (32 KB) | 80 x 25 (programs use the left 40 columns) | `8032` |

The spreadsheet does not fit in 32 KB and is not offered. The PET's speaker is not driven, so the games are silent.

## Tutorial: build and run a game

1. Install `cc65` and `vice` with the [tool installer](../installing-tools.md), or set `CC65_HOME` and `VICE_HOME`.
2. **File > New**, choose **Commodore PET**, **PET 4032**, then **Game** and **Depot Shift**.
3. **Build & Run**. `build/<name>.prg` is autostarted in `xpet`. Move with **W A S D**, undo with **U**, reset with
   **R**, quit with **Q**.
4. Open the **Data** editor, open `assets/data/depot.cmdata`, change a level and save. The next build regenerates
   `src/depot_data.h` from it.
5. **File > Export disk image** writes a `.d64` with the program.

![Depot Shift on a PET 4032 in VICE](../images/platforms/pet-depot-shift.png)

## Editors

A game shows only the editors whose documents its text edition compiles (see the
[user manual](../userManual.md#other-8-bit-machines-text-stage)).

## Checked and not checked

Seen on screen in VICE 3.10: the text program and Depot Shift (PET 4032). Every offered template builds for both
profiles. Keyboard play, the 8032 profile on screen, loading the `.d64` and real hardware have not been tried.
