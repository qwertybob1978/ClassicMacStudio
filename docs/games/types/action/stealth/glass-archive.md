# Glass Archive

Recover one keycard per gallery and reach the lifts in Intake, Stacks, Vault Gallery, Map Room and Night Loft. The archive is a turn-based tile puzzle. Guards move after you act, taking the shortest way round walls when they follow a sight or a noise.

![Glass Archive on the host graphics backend](../../../../images/games/glass-archive.png)

The graphical editions draw the floors with 16 x 16 cells, with the card and alarm lines below the floor. The Game Gear and Lynx keep 8 x 8 cells.

## Play

Use **WASD** or the arrow keys to move, **E** to wait and **Q** to quit. Walk onto the keycard to pick it up and onto the lift to use it. A guard catches you by reaching your tile.

Blue floor marks show current vision. Walls block sight and purple alcoves hide you from vision. Walking across an orange grate makes noise and nearby guards turn toward it. Sight or noise raises the alarm. When you break sight the alarm counts down. Clear all five galleries to win; each later floor has keener hearing and longer alarms.

## Edit, run and test

1. Select **File > New**, choose a graphical hardware profile, then choose **Game > Glass Archive (graphics)**.
2. In Tiles, open **intake**, **stacks**, **gallery**, **maproom** and **loft**. Edit and save the layouts. IDs are floor 0, wall 1, keycard 2, lift 3, alcove 4 and grate 5.
3. Open **guards.cments** in Entities. Edit the waypoint polylines, vision distance and half-angle. Waypoints are in pixels and snap to the 8-pixel grid at build time. Save the file. Open **game.cmdata** in Data, adjust starts, active route masks, hearing distance or alarm duration, then save.
4. Open **cast.cmsprites** to edit the runner and guard art. Use **Save dataset** to apply your changes. Open **glass_archive.cmsound** to edit the quiet gallery loop, UI, hit, card pickup, alarm, victory and defeat cues. Save as **glass_archive**. Save binding and sound changes in **controls.cmcfg**.
5. Use **Build & Run** to regenerate the tables and launch. Open **Window > Editors > Tests** and run the saved **win**, **lose** and **quit** scripts.

The 8-bit machines (C64, Apple II, CP/M, MSX, Atari, Spectrum, NES, Sega, Lynx) keep the first three galleries, with fewer guards.

## Sound

Open `glass_archive.cmsound` in the Music designer to preview or edit the **Glass Footsteps** loop, the effects and the three ending jingles. Save the document under the same name. The next **Build & Run** regenerates `src/game_sound.h`. Keycards, lift transitions, alarms and getting caught each have a cue. Victory, defeat and quitting each play a jingle.

Press **M** in a graphical edition to toggle mute. **Sound** in Config sets the initial state. The Mac, DOS, Amiga and C64 graphical editions play the loop and cues. The Apple II speaker plays the cues.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects; on the Commodore 64 it plays three tune tracks (bass, lead and arpeggio or echo) on the SID, with effects on the shared voice. The Commodore 64 Ultimate may use more SIDs through the song's SID count (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The tunes are original and arranged by the Music designer's arranger; they are not measured on hardware.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Nintendo NES

The pad moves and A waits. Speed on the NES: turn based; not timed. The art and colours are edited as on the other platforms; the four NES palettes are in `assets/data/nes.cmdata`. See the [NES guide](../../../../platforms/nes.md) for what has been tried.

![Glass Archive on the NES](../../../../images/platforms/nes-glass-archive.png)

## Sega Master System and Game Gear

Pad moves, button 1 waits. On a Master System, Start is the Pause button. The game is turn based. The colours are in `assets/palettes/palette.cmspal` (**Palette** editor). See the [Sega guide](../../../../platforms/sega.md).

![Glass Archive on the Master System](../../../../images/platforms/sms-glass-archive.png)

![Glass Archive on the Game Gear](../../../../images/platforms/gamegear-glass-archive.png)

## Sega Mega Drive

Played with the three-button controller; the buttons and what has been tried are in the [Mega Drive guide](../../../../platforms/megadrive.md). The art is shared with the other platforms and the colours are in `assets/data/md.cmdata`.

## Hercules and compact Macintosh

On these screens Glass Archive runs on the whole native 1-bit screen (720 x 348 and 512 x 342) with pictures of its own.
Edit them in **glass_herc.cmsprites** (cells of 22 x 14 pixels) and **glass_mac.cmsprites** (16 x 14); 0 is black,
1 is lit and 2 is transparent.
