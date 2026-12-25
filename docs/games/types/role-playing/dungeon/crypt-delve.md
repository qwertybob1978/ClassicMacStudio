
# Crypt Delve

Each floor starts with a seed and an ordered generator recipe. Find the stairs on eight floors to escape. Enemies
block movement and hit you on contact. Items recover one hit point up to three. A lost expedition starts fresh.

![Crypt Delve running with the host graphics backend](../../../../images/games/crypt-delve.png)

![Crypt Delve's first generated floor on a C64 in VICE](../../../../images/games/crypt-delve-c64.png)

## Create and play

1. Choose **New > Game > Crypt Delve**. Text editions are available on Mac, DOS, Amiga, C64/C128, Apple II and
   CP/M. Where a compatible display profile is available, choose the graphics edition for the full map in one view.
   On the Commodore 64 the graphics edition uses the two-colour high resolution screen, so that the characters stay readable.
2. Choose **Build & Run**. Move with WASD, and press Space when next to an enemy to strike. The map uses @
   for you, E for an enemy, * for a healing item, + for a door and > for stairs. Press Q or Esc to end the expedition.
3. **Window > Tests** has win, death and quit scripts. The route to the stairs is computed from the checked-in
   template recipe or your saved recipe.

## Sound

A slow dark tune in D minor, a blade strike, a hurt sound when a foe wounds you, a pickup, the stairs and the two jingles for the escape and the fall. Sound is on in the graphical editions; **M** mutes and unmutes it. The tune and the effects are the game's sound document `assets/sound/crypt_delve.cmsound`: open it in the Music designer to change the notes, then choose **Game sound** in the export drop-down and press Export, which rewrites `src/game_sound.h` before the next build. Sound is silent on the Game Test host and in text editions. The tempo is counted in screen frames (written for 50 Hz), so a 60 Hz screen plays it about 20 % faster. No audio was heard when this was written: the data were checked by rendering tests and the code by compiling, not by listening.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects; on the Commodore 64 it plays three tune tracks (bass, lead and arpeggio or echo) on the SID, with effects on the shared voice. The Commodore 64 Ultimate may use more SIDs through the song's SID count (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The tunes are original and arranged by the Music designer's arranger; they are not measured on hardware.

## Edit the levels

Open assets/generators/crypt.cmgen in the Project tree. Change the rooms, corridors, scatter or object steps.
Preview seeds and check that stairs remain reachable. Save and export the C recipe as gen_crypt. For a reduced
target, this example uses the portable subset of operations. The game source allocates its map from the generated
width and height, and its layout is designed for 30 × 20.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Sega Mega Drive

Played with the three-button controller; the buttons and what has been tried are in the [Mega Drive guide](../../../../platforms/megadrive.md). The art is shared with the other platforms and the colours are in `assets/data/md.cmdata`.
