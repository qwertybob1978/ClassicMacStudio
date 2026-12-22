
# Pong Duel

Play on one screen against the computer or a second player. A player scores when the ball passes the other bat.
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

## Edit the controls and settings

Open assets/config/options.cmcfg in ClassicStudio. Use the Config binding matrix to change the physical controls.
Click **Validate**, save and choose **Export C**. Rebuild with the generated cfg_options.c and cfg_options.h.
Keep the up, down and fire action IDs and the speed, points and two_players setting IDs used by the game source.
