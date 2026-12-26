
# Pong Duel

Play on one screen against the computer or a second player. A player scores when the ball passes the other bat. The computer heads for the place where the ball will reach its side, wall bounces included, and returns to the middle afterwards; from far away it only guesses, so angled shots can still beat it.
The first player to reach the configured point total wins.

![Pong Duel running with the host graphics backend](../../../../images/games/pong-duel.png)

## Create and play

1. Choose **New > Game > Pong Duel**. A text edition is available on Mac, DOS, Amiga, C64/C128, Apple II and
   CP/M. Choose the graphics edition on a compatible display profile for pixel bats and ball.
2. Choose **Build & Run**. Player 1 uses W and S. Player 2 uses Up and Down or I and K. Space and Enter are
   the two fire bindings. The game accepts supported controller inputs when they are present in its target config.
3. Press O for options. Use W/S to select a setting and A/D to change its value. Set **Two players** to On for a
   local match. Press Enter to apply. The game stores options in PONG.CFG and restores defaults if the file is absent
   or invalid. P pauses the match. Esc or Q quits.
4. **Window > Tests** offers endings for each player winning and for quitting. The win scripts use the options
   menu and the configured input layer.

## Sound

A bouncy square-wave march, a tick for the bat, a lower tick for the walls, a falling blip for a point and a jingle for the match. Sound is on in the graphical editions; **M** mutes and unmutes it. The tune and the effects are the game's sound document `assets/sound/pong_duel.cmsound`: open it in the Music designer to change the notes, then choose **Game sound** in the export drop-down and press Export, which rewrites `src/game_sound.h` before the next build. Sound is silent on the Game Test host and in text editions. The tempo is counted in screen frames (written for 50 Hz), so a 60 Hz screen plays it about 20 % faster. No audio was heard when this was written: the data were checked by rendering tests and the code by compiling, not by listening.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects; on the Commodore 64 it plays three tune tracks (bass, lead and arpeggio or echo) on the SID, with effects on the shared voice. The Commodore 64 Ultimate may use more SIDs through the song's SID count (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The tunes are original and arranged by the Music designer's arranger; they are not measured on hardware.

## Edit the controls and settings

Open assets/config/options.cmcfg in ClassicStudio. Use the Config binding matrix to change the physical controls.
Click **Validate**, save and choose **Export C**. Rebuild with the generated cfg_options.c and cfg_options.h.
Keep the up, down and fire action IDs and the speed, points and two_players setting IDs used by the game source.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Commodore 128D and 128DCR, two screens

The dual screen edition shows the game on the 40-column screen and its instructions on the 80-column screen; F5 and F7
turn the pages. It needs a 16 MB REU and runs from its cartridge image. Edit the pages in `assets/manual/manual.cmmanual`
and, for the C128DCR bitmap pages, the pictures in `assets/sprites/manual_art.cmsprites` (see the
[user manual](../../../../userManual.md#dual-screen-c128d-and-c128dcr)).
