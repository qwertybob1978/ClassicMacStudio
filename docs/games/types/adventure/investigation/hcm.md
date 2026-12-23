# HCM · Where in the Museum is my Home Computer?

Silicon Valley founder Bob left a crypto wallet on a piece of media that your M5 Mac and Windows PC
cannot read. The museum has the machine that can. Walk the galleries, the shop, the library, the repair
area and the café, ask people, read the notice boards, test the media on the workbench and look at the
computers on show. Then attach the right medium to the right computer before the museum closes.
The case is fictional. The game is a fan homage to the [HomeComputerMuseum](https://www.homecomputermuseum.nl/en/)
in Helmond. The exhibit facts are short, independently worded notes about machines in its collection,
and the pictures are heavily reduced studies of its photographs (see the [source and credit note](SOURCES.md)).

One build shows what each machine does best. The same investigation runs on every target, and each
edition uses its own hardware strengths instead of the lowest common denominator.

| Amiga 1200 (32 colours, Paula) | DOS VGA (256 colours) | Macintosh Plus (1-bit dither) |
|---|---|---|
| ![HCM title on the Amiga 1200](../../../../images/games/hcm-amiga-title.png) | ![HCM 1970s gallery in VGA 256 colours](../../../../images/games/hcm-dos-vga-gallery.png) | ![HCM title on a Macintosh Plus](../../../../images/games/hcm-mac-title.png) |
| ![The shop on the Amiga 1200](../../../../images/games/hcm-amiga-shop.png) | ![The library in VGA 256 colours](../../../../images/games/hcm-dos-vga-library.png) | ![The shop on a Macintosh Plus](../../../../images/games/hcm-mac-shop.png) |
| ![Wallet recovered on the Amiga 1200](../../../../images/games/hcm-amiga-win.png) | ![Wallet recovered in VGA 256 colours](../../../../images/games/hcm-dos-vga-win.png) | ![Wallet recovered on a Macintosh Plus](../../../../images/games/hcm-mac-win.png) |

| Commodore 64 (multicolour, SID) | Apple IIe (text edition) | Commodore 128 (80 columns) |
|---|---|---|
| ![HCM title on the C64](../../../../images/games/hcm-c64-title.png) | ![HCM on an Apple IIe](../../../../images/games/hcm-apple2-text.png) | ![HCM title on the C128 80-column screen](../../../../images/games/hcm-c128-80col.png) |
| ![The shop on the C64](../../../../images/games/hcm-c64-gallery.png) | | |

All captures are from workspaces built by the IDE and running in WinUAE, DOSBox-X, Mini vMac, VICE and AppleWin.

## Play

Choose **Game → HCM (graphics)** in the New Project wizard for a graphical machine, or **HCM** for a text
project, then **Build & Run**. On the title press **1** to **5** for a case, or **Space** for a random one.
You have **80 minutes** of museum time. Every action spends some of it, and a complete investigation of
a case takes about 15 minutes of real play.

| Key | Action | Minutes |
|---|---|---:|
| **1**–**9** | Pick the numbered topic in the room (an exhibit to examine or a person to talk to) | 2 or 3 |
| **C** | List the computers on show in this gallery, then **1**–**3** to open one | 0 |
| in a computer | **1** specs and year, **2** media it takes, **3** ports, sound and video | 1 per new answer |
| **G** | Map: travel to another room with the number | 2 |
| **N** | Notebook: every clue you found. **1**–**6** reads, **N** and **P** page, **C** computer notes, **B** back | 0 |
| **A** | Attach bench: choose the medium, then the computer | 0 |
| **Y** | Confirm the pair. One attempt only; **B** backs out first | 2 |
| **R**, **Q** | Return to the title, quit | 0 |
| **M** | On the title: replay the theme (SID and Paula builds) | 0 |

Repeating a clue is free of charge only in the notebook. Re-reading a topic in the room charges again.
Some topics are locked until you have spoken to a person first (the grey entries in the list). The
status line shows the notes found and the minutes left.

## Rooms

| Room | Person | What you can do there |
|---|---|---|
| 1970s Gallery | Jo, conservator | Wall panels, sleeve display, Jo; computers: Apple II, IBM 5110, Atari 800 |
| 1980s Gallery | Sam, club visitor | Program wall, joystick table, Sam; computers: Commodore 64, ZX Spectrum, Osborne 1 |
| 1990s Gallery | Lee, curator | Disc wall, console corner, Lee; computers: Amiga 1200, iMac G3, Amiga CD32 |
| The Shop | Mira at the till | Catalogue rack, bargain bin, Mira, Bob's order slip (after Mira) |
| Museum Library | Ines, librarian | Format chart, magazines, Ines, Bob's loan card (after Ines) |
| Repair Area | Ruud, technician | Drive shelf, a package under the loupe, Ruud, a bench test (after the loupe) |
| The Café | Noor and a visitor | Notice board, a chat with a visitor, Noor, the guest book (after the visitor) |

## Clues

Every case has 16 case-specific clues spread over the seven rooms, on top of nine neutral ones.
Each case can be solved from several independent directions, so you can skip rooms that are far away.

| Question | Where to look |
|---|---|
| What is the medium? | Sleeve display, bargain bin, format chart, the loupe, Ruud, Mira |
| What is the computer? | Sam, Lee, Ines, the order slip, a café visitor, the guest book |
| Which year? | Noor, the loan card, the guest book |
| What does a computer take? | The computers on show: specs, media and ports for each |

Every case can be proved by at least three independent clues for the medium and three for the computer.
Hints without spoilers:

- A medium is described by its shape, its size and what reads it. Look for a person who talks about a
  physical detail instead of a name.
- The machine is rarely named. People mention its chips, its keys, its ports or what it did not have.
- The computers on show tell you what each machine accepts. A wrong guess costs the case, so check that
  the medium really fits the machine before you attach.
- Time is the real puzzle. Do not read every topic: after a few agreeing clues, test your idea.

## Cases and endings

| Case | Variant |
|---|---|
| 1 | The Paper Sleeve |
| 2 | The Orange Label |
| 3 | The Silver Shutter |
| 4 | The Fat Eight |
| 5 | The Silver Disc |

| Ending | When |
|---|---|
| `win` | The medium and the computer are both right: the wallet key glows on screen |
| `wrong-pair` | Both are wrong |
| `wrong-media` | The computer is right but the medium does not fit the case |
| `wrong-machine` | The medium is right but the computer is not the one |
| `closed` | The clock reaches zero before you attach |

The Tests pane (**Window → Editors → Tests**) holds one `.cmtest` per ending and case
(`hcm-win.cmtest`, `hcm-win-2.cmtest` ... `hcm-closed-5.cmtest`). Each script plays the real engine headless
and checks minutes, notes and the ending. The compact C64 edition has the five scripts for its single case.

## What each machine shows

| Target | Presentation | Content |
|---|---|---|
| Amiga 500, 1200 | 32 pens of 12 bits, error-diffused photographs on an Intuition screen, Paula theme | All 7 rooms, 25 topics, 5 cases, 9 computers, 6 media pictures |
| DOS 80386 VGA | 256-colour palette from the photographs, no dithering | All 7 rooms, 25 topics, 5 cases, all pictures |
| DOS 8088 CGA, Hercules | The same art remapped to 4 colours or 1 bit | All 7 rooms, 25 topics, 5 cases |
| Macintosh (System 7) | QuickDraw window, ordered dither on the 1-bit screen | All 7 rooms, 25 topics, 5 cases, all pictures |
| Commodore 64 | Multicolour bitmap with per-cell colour limits, SID theme | Compact: 7 rooms, 12 lead topics, 1 case, 8 small pictures |
| Commodore 128 | Native text. The 80-column profile adds ASCII art in a second column | 7 rooms, 25 topics, 5 cases |
| Apple II | ProDOS text, ASCII-shaded pictures | 7 rooms, 25 topics, 5 cases (no graphics edition) |
| CP/M (C128 Z80) | Terminal text with ASCII art on wide screens | 7 rooms, 25 topics, 5 cases |

Why the C64 edition is compact: the program and all its tables must end below `$8800`, where the VIC-II
bank holds screen and bitmap data. The graphical Apple II edition would need more space than the Hi-Res
page leaves, so that machine plays the text edition. Screens on the C64 take a few seconds to paint.

## Edit the game

- `assets/data/hcm.cmdata` holds the media, machines, places, cases, per-case clue rows (`leads`) and the
  `tuning` row (80 minutes, travel 2, examine 2, talk 3, ask 1, attach 2).
- `assets/scenes/hcm_rooms.cmscene` holds the rooms, their hotspots (key, topic, gate) and the 25 topics.
- `assets/sprites/hcm.cmsprites` holds the pictures converted for your target. The master art lives in the
  IDE source (`hcm_art.cmsprites`) and is regenerated with `tools/HcmArt`.
- `assets/sound/hcm.cmsound` holds the tune and the effects (see Sound).

The [tutorial](../../../../../tutorial/games/adventure/investigation/hcm/README.md) edits one case step by step.

## Solutions

*Spoilers.* All five cases and their answers.

| Case | Medium | Computer |
|---|---|---|
| The Paper Sleeve | 5.25-inch floppy | Commodore 64 |
| The Orange Label | Cassette | ZX Spectrum |
| The Silver Shutter | 3.5-inch floppy | Amiga 1200 |
| The Fat Eight | 8-inch floppy | IBM 5110 |
| The Silver Disc | CD-ROM | iMac G3 |

The game credits the [HomeComputerMuseum](https://www.homecomputermuseum.nl/en/).

## Sound

A gallery-bell nocturne in D that loops from the title screen on, a click for every action, a rising clue sound for a new fact, a low sound for a wrong answer, a solved jingle and a closing-time jingle. The Commodore 64 and Amiga editions used to play a short motif on the title; M now mutes the tune. The Commodore 64 edition is silent (no room).

Sound is on in the graphical editions; **M** mutes and unmutes it. The tune and the effects are the game's sound document `assets/sound/hcm.cmsound`: open it in the Music designer to change the notes, then choose **Game sound** in the export drop-down and press Export, which rewrites `src/game_sound.h` before the next build. Sound is silent on the Game Test host and in text editions. The tempo is counted in screen frames (written for 50 Hz), so a 60 Hz screen plays it about 20 % faster; adjust the document's tempo to taste.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The Commodore 64 edition keeps the classic single-voice tune because the program has too little room left below `$8800` (or the game is silent there). Original tunes only; not measured on hardware.
