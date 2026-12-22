# Floodplain Signals

Take control of a relay line across three floodplain battles. Couriers move quickly, wardens hit hard, slingers attack from range and ferriers balance range and movement.

![Floodplain Signals on the host graphics backend](../../../../images/games/floodplain-signals.png)

## Play

Move the cursor with **WASD** or the arrow keys. Press **E** on an ally to select it, on an empty reachable tile to move, or on an enemy in range to attack. A unit can move once and attack once before the enemy turn. It can attack in place. Press **N** to end the turn or **Q** to quit.

Reed Station and Beacon Weir require moving a unit onto the flag. At Sunken Causeway you must defeat the whole rival squad. Walls block movement. Reeds and embankments absorb two and one points of damage respectively, to a minimum of one damage. Lose if all allies fall or the turn limit expires. Secure all three objectives to win.

## Edit, run and test

1. Select **File > New**, choose your platform and hardware, then choose **Game > Floodplain Signals**. Select **(graphics)** for the graphical edition.
2. Open **station**, **causeway**, and **weir** in Tiles. Paint and save each map. IDs are ground 0, wall 1, reeds 2, embankment 3 and flag 4. Maps can be 8×8 through 16×12.
3. Open **game.cmdata** in Data. Edit unit classes, turn limits and objective types, then adjust the deployment coordinates. Keep the starter table schema and save.
4. Edit the unit art in **cast.cmsprites** and press **Save dataset**. Edit **score.cmsound** in the Music designer for the reed signal loop and UI, strike, objective pickup, alarm, victory and defeat cues. Save it as **score**. Edit and save **controls.cmcfg** for bindings and sound.
5. Use **Build & Run** to regenerate the tables and play. Open **Window > Editors > Tests** and run the saved **win**, **lose** and **quit** scripts.

The C64, Apple II and CP/M use fewer rival units per map. CP/M uses text. The guest beeper follows the authored rhythm and cue timing. The Music designer plays the full pitches and sweeps.
