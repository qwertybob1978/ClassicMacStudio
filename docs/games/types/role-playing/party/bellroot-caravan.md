# Bellroot Caravan

Moss, Tern and Flint escort a village bell across the moor. Clear two briar knots, cross the fen and defeat the Root Warden in the cistern.

![Bellroot Caravan village on the host graphics backend](../../../../images/games/bellroot-caravan.png)

The graphical editions draw the maps with 16 x 16 cells; the messages and the party figures sit below the map. The Game Gear and Lynx keep 8 x 8 cells.

## Play

- Walk onto the keeper and press **E** to accept the errand. Use **E** on the shop to buy a tonic or on a gate to enter the next map.
- Use **WASD** or the arrow keys to move. The moor's marked knots start fights when you step onto them. Press **F** on an arrival square to return to the previous map.
- In battle, **E** attacks, **K** spends one of two skill charges, **I** uses a tonic, **N** changes the acting party member and **F** attempts to flee. Each tonic restores the party, including fallen members. The higher speed acts first, with ties going to the party.
- Victories grant coins and experience. A new level restores the party and raises its health and power. Defeating the Root Warden wins. Losing all three party members ends the expedition. **Q** quits.

## Edit, run and test

1. Select **File > New**, choose your platform and hardware, then choose **Game > Bellroot Caravan**. Select **(graphics)** for the graphical edition.
2. Open **village**, **moor**, **fen** and **cistern** from **Project > assets/tiles**. Paint the maps in Tiles and use **Save** for each. Tile IDs are floor 0, wall 1, brush 2, keeper 3, shop 4, gate 5, encounter 6 and warden 7.
3. Edit **game.cmdata** in Data to tune the party, three ordinary enemies, boss, shop and level thresholds. Edit the three hotspot Use messages in **bell_story.cmscene**. Save both documents.
4. Edit actors in **cast.cmsprites**, or edit **palette.cmspal** where the platform supports palettes. Use **Save dataset** in Sprites. Open **bellroot.cmsound** in the Music designer to preview or change the rolling bell motif and the UI, hit, pickup, battle alert, victory and defeat cues. Save with the name **bellroot**. Save binding and sound changes in **controls.cmcfg**.
5. Use **Build & Run** to generate C tables and start the game. Open **Window > Editors > Tests** and run the saved **win**, **lose** and **quit** scripts.

The full edition has a third moor encounter and a fen road between the moor and the cistern, with four more knots to fight or walk round and a shop. The 8-bit machines go from the moor, with two encounters, straight to the cistern. CP/M uses the compact text edition.

## Sound

Open `bellroot.cmsound` in the Music designer to preview or edit the **Bell Road** loop, the effects and the three ending jingles. Save the document under the same name. The next **Build & Run** regenerates `src/game_sound.h`. Menu and gate use, strikes, tonic purchases, levelling and the battle alert have cues. Victory, defeat and quitting each play a jingle.

Press **M** in a graphical edition to toggle mute. **Sound** in Config sets the initial state. The Mac, DOS, Amiga and C64 graphical editions play the loop and cues. The Apple II speaker plays the cues. Text editions include the score for editing and preview in the IDE.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects; on the Commodore 64 it plays three tune tracks (bass, lead and arpeggio or echo) on the SID, with effects on the shared voice. The Commodore 64 Ultimate may use more SIDs through the song's SID count (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The tunes are original and arranged by the Music designer's arranger; they are not measured on hardware.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Nintendo NES

The pad walks, A uses or hits, B uses a skill, Start takes a tonic, Select+A goes back or flees and Select+B picks the next hero. Speed on the NES: turn based; not timed. The art and colours are edited as on the other platforms; the four NES palettes are in `assets/data/nes.cmdata`. See the [NES guide](../../../../platforms/nes.md) for what has been tried.

![Bellroot Caravan on the NES](../../../../images/platforms/nes-bellroot-caravan.png)

## Sega Master System and Game Gear

Pad walks, button 1 acts, button 2 uses a skill, Start a tonic, button 1 with Start goes back or flees, button 2 with Start picks the next hero. On a Master System, Start is the Pause button. The game is turn based. The colours are in `assets/palettes/palette.cmspal` (**Palette** editor). See the [Sega guide](../../../../platforms/sega.md).

![Bellroot Caravan on the Master System](../../../../images/platforms/sms-bellroot-caravan.png)

![Bellroot Caravan on the Game Gear](../../../../images/platforms/gamegear-bellroot-caravan.png)

## Sega Mega Drive

Played with the three-button controller; the buttons and what has been tried are in the [Mega Drive guide](../../../../platforms/megadrive.md). The art is shared with the other platforms and the colours are in `assets/data/md.cmdata`.

## Hercules and compact Macintosh

On these screens Bellroot Caravan runs on the whole native 1-bit screen (720 x 348 and 512 x 342) with pictures of its own.
Edit them in **bellroot_herc.cmsprites** (cells of 22 x 14 pixels) and **bellroot_mac.cmsprites** (16 x 14); 0 is black,
1 is lit and 2 is transparent.
