# Association football

**Touchline Cup** is an original three-a-side football game. You coach Wharf
FC against Orchard. Win by scoring more goals before full time. Both clubs
have two outfield players and an automatic goalkeeper.

## Play

Choose **Game → Touchline Cup** in the New Project wizard, then **Build & Run**.
Your team attacks right. The CPU responds after each successful move, pass,
tackle, shot, or wait. Switching players and adjusting aim are free.

- **WASD** moves the selected outfield player one square. **G** switches
  between your players. Their numbers are `1` and `2`, and the rivals are
  `A` and `B`. Goalkeepers are `K`.
- **P** passes to your teammate when the selected player has the ball.
  An opponent close to both players can intercept a pass.
- **T** attempts a tackle from an adjacent square. The carrier may shield
  the ball. **E** holds position or distributes from your goalkeeper.
- **I/K** aim at the top, middle, or bottom of goal. **Space** shoots from
  within six squares of the goal line. A shot close to the keeper's
  position is easier to save. On the opening kickoff, move right once,
  aim high with **I**, and press **Space**.
- **R** starts a new match and **Q** quits. A tie stays a draw.

The selected player has a `^` marker, the ball has an `o`, and `@` means
the selected player has the ball.

## Edit the teams

Open the **Data** tab to see `touchline.cmdata`, which loads with the project.
Change club names, player abilities, or match length. Click **Save** for the editable tables, then
**Export C** to update `touchline_data.h` and rebuild. Keep two clubs and six roster rows in order:
two outfield players and a keeper for each club. Each match has one rules row.
The `shoot_range` rating controls how close a CPU player gets before shooting.

## Graphical version

**Touchline Cup (graphics)** plays the same match on a drawn pitch: striped
grass, goal nets, 16×16 sprites for the two clubs and their keepers, a ring
around the selected player and a ball sprite beside the carrier. The rules,
keys and the Data tab are identical to the text version. The 8×8 art lives in
`retro_art.h` and `touchline.cmsprites` (open it in the **Sprites** editor).

![Touchline Cup, kick-off](../../../../../tutorial/games/sports/team/association-football/host/touchline-football_1.png)
![Touchline Cup, after a pass](../../../../../tutorial/games/sports/team/association-football/host/touchline-football_2.png)

## Endings and test scripts

The Tests pane (Window > Editors > Tests) generates one control script per ending of this game and runs it headless on
the host backend (`touchline-football`). Each script is a `.cmtest` file in `assets/tests` with the key steps and an assertion that the
game ended with that ending id.

| Ending | How the generated script reaches it |
|---|---|
| `win` | Step to the right, aim low (`k`), shoot (space) for a goal, then wait out the 24 turns with `e`. |
| `draw` | Wait out the clock without touching the ball (0:0). |
| `lose` | Step up the pitch (`w`) and wait: the rival scores. |

## Sound

A brisk march loop, a referee whistle at kick-off and after a reset, a kick, a pass blip, a tackle crunch, a goal jingle and a full-time jingle.

Sound is on in the graphical editions; **M** mutes and unmutes it. The tune and the effects are the game's sound document `assets/sound/touchline.cmsound`: open it in the Music designer to change the notes, then choose **Game sound** in the export drop-down and press Export, which rewrites `src/game_sound.h` before the next build. Sound is silent on the Game Test host and in text editions. The tempo is counted in screen frames (written for 50 Hz), so a 60 Hz screen plays it about 20 % faster; adjust the document's tempo to taste.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects; on the Commodore 64 it plays three tune tracks (bass, lead and arpeggio or echo) on the SID, with effects on the shared voice. The Commodore 64 Ultimate may use more SIDs through the song's SID count (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The tunes are original and arranged by the Music designer's arranger; they are not measured on hardware.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Hercules and compact Macintosh

On these screens Touchline Cup runs on the whole native 1-bit screen (720 x 348 and 512 x 342) with pictures of its own.
Edit them in **touchline_herc.cmsprites** (cells of 22 x 14 pixels) and **touchline_mac.cmsprites** (16 x 14); 0 is black,
1 is lit and 2 is transparent.

## Commodore 128D and 128DCR, two screens

The dual screen edition shows the game on the 40-column screen and its instructions on the 80-column screen; F5 and F7
turn the pages. It needs a 16 MB REU and runs from its cartridge image. Edit the pages in `assets/manual/manual.cmmanual`
and, for the C128DCR bitmap pages, the pictures in `assets/sprites/manual_art.cmsprites` (see the
[user manual](../../../../userManual.md#dual-screen-c128d-and-c128dcr)).
