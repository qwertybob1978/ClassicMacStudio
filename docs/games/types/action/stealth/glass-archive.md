# Glass Archive

Recover one keycard per gallery and reach the lifts in Intake, Stacks and Vault Gallery. The archive is a turn-based tile puzzle. Guards move after you act.

![Glass Archive on the host graphics backend](../../../../images/games/glass-archive.png)

## Play

Use **WASD** or the arrow keys to move, **E** to wait and **Q** to quit. Walk onto the keycard to pick it up and onto the lift to use it. A guard catches you by reaching your tile.

Blue floor marks show current vision. Walls block sight and purple alcoves hide you from vision. Walking across an orange grate makes noise and nearby guards turn toward it. Sight or noise raises the alarm. When you break sight the alarm counts down. Clear all three galleries to win.

## Edit, run and test

1. Select **File > New**, choose a graphical hardware profile, then choose **Game > Glass Archive (graphics)**.
2. In Tiles, open **intake**, **stacks**, and **gallery**. Edit and save the layouts. IDs are floor 0, wall 1, keycard 2, lift 3, alcove 4 and grate 5.
3. Open **guards.cments** in Entities. Edit the waypoint polylines, vision distance and half-angle. Waypoints are in pixels and snap to the 8-pixel grid at build time. Save the file. Open **game.cmdata** in Data, adjust starts, active route masks, hearing distance or alarm duration, then save.
4. Open **cast.cmsprites** to edit the runner and guard art. Use **Save dataset** to apply your changes. Open **score.cmsound** to edit the quiet gallery loop, UI, hit, card pickup, alarm, victory and defeat cues. Save as **score**. Save binding and sound changes in **controls.cmcfg**.
5. Use **Build & Run** to regenerate the tables and launch. Open **Window > Editors > Tests** and run the saved **win**, **lose** and **quit** scripts.

The C64 and enhanced Apple IIe editions use one guard per floor. The guest beeper plays the score rhythm and cue timing. The Music designer plays the authored pitches and sweeps.
