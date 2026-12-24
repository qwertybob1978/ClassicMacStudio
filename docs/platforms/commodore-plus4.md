# Commodore Plus/4 and C16

ClassicStudio builds C programs for the TED machines with cc65 into a `.prg` file and runs them in VICE (`xplus4`).
This is the text stage: character programs, the text editions of the portable games and, on the Plus/4, the
spreadsheet. There is no TED graphics back end; `retro_beep` plays one short TED tone.

| Profile | RAM | Not offered (does not fit) |
|---|---|---|
| Plus/4 | 64 KB | |
| C16 | 16 KB | HCM, Watershed Councils, Crypt Delve, spreadsheet |
| C16 expanded to 32 KB | 32 KB | HCM, spreadsheet |

## Tutorial: build and run a game

1. Install `cc65` and `vice` with the [tool installer](../installing-tools.md), or set `CC65_HOME` and `VICE_HOME`.
2. **File > New**, choose **Commodore Plus/4 and C16**, a machine, then **Game** and **Breakwater Ledger**.
3. **Build & Run**. `build/<name>.prg` is autostarted in `xplus4`.
4. Change prices or cargo in the **Data** editor (`assets/data/harbor.cmdata`); the next build regenerates
   `src/harbor_data.h`.
5. **File > Export disk image** writes a `.d64` with the program.

![Breakwater Ledger on a Plus/4](../images/platforms/plus4-breakwater-ledger.png)
![Flip Fields on a C16](../images/platforms/c16-flip-fields.png)
![The spreadsheet on a Plus/4](../images/platforms/plus4-spreadsheet.png)

## Checked and not checked

Seen on screen in VICE 3.10: Breakwater Ledger and the spreadsheet (Plus/4), Flip Fields (C16). Keyboard play, saving
from the spreadsheet, loading the `.d64` and real hardware have not been tried.
