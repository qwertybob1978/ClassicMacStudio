# Floodplain Signals

Take control of a relay line across five floodplain battles. Couriers move quickly, wardens hit hard, slingers attack from range and ferriers balance range and movement.

![Floodplain Signals on the host graphics backend](../../../../images/games/floodplain-signals.png)

The graphical editions draw maps up to 8 x 8 cells at 16 x 16 pixels per cell; larger maps use 8 x 8 cells so that the unit panel keeps its place beside them. The Game Gear and Lynx always use 8 x 8 cells.

## Play

Move the cursor with **WASD** or the arrow keys. Press **E** on an ally to select it, on an empty reachable tile to move, or on an enemy in range to attack. A unit can move once and attack once before the enemy turn. It can attack in place. Press **N** to end the turn or **Q** to quit. Enemies that cannot strike yet walk the shortest way round walls towards your nearest unit.

Reed Station and Beacon Weir require moving a unit onto the flag. At Sunken Causeway you must defeat the whole rival squad. Two further battles follow: Silt Barrows (defeat five rivals among walls and banks) and High Lantern (reach a flag behind the rival line). Walls block movement. Reeds and embankments absorb two and one points of damage respectively, to a minimum of one damage. Lose if all allies fall or the turn limit expires. Secure all five objectives to win.

## Edit, run and test

1. Select **File > New**, choose your platform and hardware, then choose **Game > Floodplain Signals**. Select **(graphics)** for the graphical edition.
2. Open **station**, **causeway**, **weir**, **barrows** and **lantern** in Tiles. Paint and save each map. IDs are ground 0, wall 1, reeds 2, embankment 3 and flag 4. Maps can be 8×8 through 16×12.
3. Open **game.cmdata** in Data. Edit unit classes, turn limits and objective types, then adjust the deployment coordinates. Keep the starter table schema and save.
4. Edit the unit art in **cast.cmsprites** and press **Save dataset**. Edit **floodplain.cmsound** in the Music designer for the reed signal loop and UI, strike, objective pickup, alarm, victory and defeat cues. Save it as **floodplain**. Edit and save **controls.cmcfg** for bindings and sound.
5. Use **Build & Run** to regenerate the tables and play. Open **Window > Editors > Tests** and run the saved **win**, **lose** and **quit** scripts.

The 8-bit machines keep the first three battles with fewer units. CP/M uses text.

## Sound

Open `floodplain.cmsound` in the Music designer to preview or edit the **Reed Signals** loop, the effects and the three ending jingles. Save the document under the same name. The next **Build & Run** regenerates `src/game_sound.h`. Unit selection, strikes, securing an objective and reaching the last turn each have a cue. Victory, defeat and quitting each play a jingle.

Press **M** in a graphical edition to toggle mute. **Sound** in Config sets the initial state. The Mac, DOS, Amiga and C64 graphical editions play the loop and cues. The Apple II speaker plays the cues. Text editions include the score for editing and preview in the IDE.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects; on the Commodore 64 it plays three tune tracks (bass, lead and arpeggio or echo) on the SID, with effects on the shared voice. The Commodore 64 Ultimate may use more SIDs through the song's SID count (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The tunes are original and arranged by the Music designer's arranger; they are not measured on hardware.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Nintendo NES

The pad moves the cursor, A selects, moves and attacks, and B ends the turn. Speed on the NES: turn based; not timed. The art and colours are edited as on the other platforms; the four NES palettes are in `assets/data/nes.cmdata`. See the [NES guide](../../../../platforms/nes.md) for what has been tried.

![Floodplain Signals on the NES](../../../../images/platforms/nes-floodplain-signals.png)

## Sega Master System and Game Gear

Pad moves, button 1 selects, moves and attacks, button 2 ends the turn. On a Master System, Start is the Pause button. The game is turn based. The colours are in `assets/palettes/palette.cmspal` (**Palette** editor). See the [Sega guide](../../../../platforms/sega.md).

![Floodplain Signals on the Master System](../../../../images/platforms/sms-floodplain-signals.png)

![Floodplain Signals on the Game Gear](../../../../images/platforms/gamegear-floodplain-signals.png)

## Sega Mega Drive

Played with the three-button controller; the buttons and what has been tried are in the [Mega Drive guide](../../../../platforms/megadrive.md). The art is shared with the other platforms and the colours are in `assets/data/md.cmdata`.

## Hercules and compact Macintosh

On these screens Floodplain Signals runs on the whole native 1-bit screen (720 x 348 and 512 x 342) with pictures of its own.
Edit them in **floodplain_herc.cmsprites** (cells of 22 x 14 pixels) and **floodplain_mac.cmsprites** (16 x 14); 0 is black,
1 is lit and 2 is transparent.
