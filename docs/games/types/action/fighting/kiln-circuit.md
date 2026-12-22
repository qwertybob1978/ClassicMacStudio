# Kiln Circuit

Ochre and Basalt compete on a brick furnace floor. Win two heats to take the circuit. At the end of a heat, a knockout or the higher remaining health wins. A tie replays the heat.

![Kiln Circuit on the host graphics backend](../../../../images/games/kiln-circuit.png)

## Play

On the opening screen **M** switches between one player against the CPU and two local players. **H** changes CPU difficulty and **E** starts. **Q** quits from either screen.

| Action | Ochre | Basalt |
|---|---|---|
| Move left or right | A / D | J / L |
| Punch | E | U |
| Kick | F | I |
| Block | G | O |
| Spark | R | P |

The punch starts quickly, the kick reaches farther and each fighter gets two sparks per heat. Blocks absorb part of an incoming strike. Attack boxes can connect once per move. Health and heat counts appear above the stage.

## Edit, run and test

1. Select **File > New**, choose a graphical hardware profile, then choose **Game > Kiln Circuit (graphics)**.
2. Open **game.cmdata** in Data to adjust competitor health, move bonuses, block strength and CPU cadence and guard rates. Save the table. The stage tiles and both fighters' poses are in **cast.cmsprites**. Pick a sprite and frame, paint, then choose **Save dataset**.
3. Open **rig.cmanim** in Animation. Edit the duration and boxes of the idle, punch, kick, block and special states. Save to apply the boxes and timings to both fighters. Each fighter mirrors the same authored rig.
4. Open **score.cmsound** in the Music designer to change the furnace loop and the UI, hit and ending cues. Save as **score**. Save changes to default CPU difficulty, mode, bindings and sound in **controls.cmcfg**.
5. Use **Build & Run** to compile and play. Open **Window > Editors > Tests** and run **win**, **lose** and **quit**.

The C64 and enhanced Apple IIe use the same collision rules with hardware-dependent colour rendering. The guest beeper plays the score rhythm and cue timing. The Music designer plays the authored pitches and sweeps.
