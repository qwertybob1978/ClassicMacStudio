# Bellroot Caravan

Moss, Tern and Flint escort a village bell across the moor. Clear two briar knots to open the cistern and defeat the Root Warden.

![Bellroot Caravan battle on the host graphics backend](../../../../images/games/bellroot-caravan.png)

## Play

- Walk onto the keeper and press **E** to accept the errand. Use **E** on the shop to buy a tonic or on a gate to enter the next map.
- Use **WASD** or the arrow keys to move. The moor's marked knots start fights when you step onto them. Press **F** on an arrival square to return to the previous map.
- In battle, **E** attacks, **K** spends one of two skill charges, **I** uses a tonic, **N** changes the acting party member and **F** attempts to flee. Each tonic restores the party, including fallen members. The higher speed acts first, with ties going to the party.
- Victories grant coins and experience. A new level restores the party and raises its health and power. Defeating the Root Warden wins. Losing all three party members ends the expedition. **Q** quits.

## Edit, run and test

1. Select **File > New**, choose your platform and hardware, then choose **Game > Bellroot Caravan**. Select **(graphics)** for the graphical edition.
2. Open **village**, **moor** and **cistern** from **Project > assets/tiles**. Paint the maps in Tiles and use **Save** for each. Tile IDs are floor 0, wall 1, brush 2, keeper 3, shop 4, gate 5, encounter 6 and warden 7.
3. Edit **game.cmdata** in Data to tune the party, three ordinary enemies, boss, shop and level thresholds. Edit the three hotspot Use messages in **bell_story.cmscene**. Save both documents.
4. Edit actors in **cast.cmsprites**, or edit **palette.cmspal** where the platform supports palettes. Use **Save dataset** in Sprites. Open **score.cmsound** in the Music designer to preview or change the rolling bell motif and the UI, hit, pickup, battle alert, victory and defeat cues. Save with the name **score**. Save binding and sound changes in **controls.cmcfg**.
5. Use **Build & Run** to generate C tables and start the game. Open **Window > Editors > Tests** and run the saved **win**, **lose** and **quit** scripts.

The C64 and Apple II editions use two moor encounters. CP/M uses the compact text edition. The fallback guest player uses the score's rhythm and cue timing through the platform beeper. The Music designer plays the authored pitches and sweeps.
