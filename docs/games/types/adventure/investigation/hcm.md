# HCM · Where in the Museum is my Home Computer?

Silicon Valley founder Qwertybob left a crypto wallet on a piece of media your M5 Mac and
Windows PC cannot read. Follow the evidence through three decades of home computing and
present the medium and its matching computer at the museum's workbench before closing.
The case is fictional. The exhibit facts are drawn from the HomeComputerMuseum collection.

| Title | 1970s gallery | Recovery |
|---|---|---|
| ![HCM title screen on the C64](../../../../images/games/hcm-c64-title.png) | ![The workbench gallery on the C64](../../../../images/games/hcm-c64-gallery.png) | ![Wallet recovered on the C64](../../../../images/games/hcm-c64-win.png) |

These captures are from the IDE-built C64 workspace running in VICE.

## Play

Choose **Game → HCM** or **HCM (graphics)** in the New Project wizard, then **Build & Run**.
Press **1** or **Space** on the title to start *The Paper Sleeve*. Larger targets also have
*The Orange Label* and *The Silver Shutter*.

| Key | Action | Minutes |
|---|---|---:|
| **1**, **2**, **3** | Travel to the 1970s, 1980s or 1990s gallery | 3 |
| **E** | Examine the exhibit in the current room | 2 |
| **V** | Ask Jo the conservator, Sam the visitor or Lee the curator | 3 |
| **N** | Read the dossier. Choose a page with **1–6** and return with **B** | 0 |
| **A** | Open the attachment bench and choose the medium and computer | 0 |
| **Y** | Confirm the pair at the attachment bench | 2 |
| **R**, **Q** | Return to title or quit | 0 |

You start with 20 minutes. Repeat examinations and interviews also spend time.
The attachment bench accepts one attempt and closes when the clock reaches zero.
Press **B** to revise your selection before you confirm. On the SID and Paula builds,
press **M** on the title to replay the theme.

## Editions

| Machine | Presentation |
|---|---|
| Macintosh | System 7 QuickDraw window with ordered dither on monochrome displays |
| DOS | VGA 256-colour mode, with CGA and Hercules artwork remapping |
| Amiga | 32-colour Intuition screen and Paula title motif |
| C64 | Multicolour bitmap, compact exhibit art and SID title motif |
| C128 | Native text. The 80-column profile gives the exhibit its own column |
| Apple II | Hi-Res graphics with packed 1-bit tiles |
| CP/M | Text with terminal art and ADM-31 cursor control on C128, with an ANSI build option |

## Endings

The Tests pane can run the three `.cmtest` scripts shipped in `assets/tests`.
The following routes use *The Paper Sleeve* and reveal the solution.

| Ending | Route |
|---|---|
| `win` | Examine the 1970s exhibit, visit the 1980s and ask Sam. Attach the 5.25-inch floppy to the Commodore 64. |
| `wrong-pair` | Confirm a different medium or computer with time still on the clock. |
| `closed` | Keep travelling until the clock runs out. |

The game credits the [HomeComputerMuseum](https://www.homecomputermuseum.nl/en/#intro).
The [source and credit note](SOURCES.md) identifies the exhibits behind the game.
