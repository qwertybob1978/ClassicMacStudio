# Thistle Raid: specification

An original diagonal-scrolling bomber for ClassicStudio with altitude, a runway, bombing and strafing. Player manual:
[Thistle Raid](../games/types/shooter/shoot-em-up/thistle-raid.md).

## Premise and loop

A crop-duster fitted with a bomb rack flies up an occupied river valley. Take off from the grass strip, destroy a quota
of targets, come back round to the strip, come down slowly and brake to a stop. Stopping short of the quota refuels and
rearms. Two sorties (the lower and the upper valley). The valley wraps, so a missed target comes round again.

## Rules

| Item | Value (editable) |
|---|---|
| Aircraft, hits each | 3, 3 |
| Fuel (1 unit per 8 steps), bombs, rounds | 600, 12, 150 |
| Speed: top, lift-off, highest to land | 6, 4, 3 |
| Ceiling, bomb fall per step, strafing height | 48, 4, 20 |
| Quota | 5, then 7 |

Bombs destroy any target in the cell they hit or beside it. Guns destroy only soft targets (trucks, gun pits) and only
from low down. Flying lower than a building or a wood crashes the aircraft, as does touching the ground anywhere but the
runway, or too fast. Gun pits ahead fire bursts where the aircraft will be; change height or line to avoid them.

## Picture

The ground is a grid of diamonds: along the valley goes up and right, across it down and right. A shadow under the
aircraft and a ladder at the left edge show the height.

## Content files

| File | Editor | Holds |
|---|---|---|
| `mission1.cmlevel`, `mission2.cmlevel` | Level | the valleys, 24 x 128, bottom row first |
| `thistle.cmdata` | Data | rules, what each map symbol is (picture, crash height, score, soft), messages |
| `thistle.cmsprites` | Sprites | colour art: 16 x 8 ground, 16 x 16 buildings |
| `thistle_mono.cmsprites` (1-bit editions) | Sprites | its own art: 32 x 16 ground, 32 x 32 buildings |
| `controls.cmcfg` | Config | keys (Amiga: joystick port 2 as well) |
| `thistle.cmsound` | Music designer | tune, effects, jingles |

## Platforms and displays

DOS (VGA; Hercules natively at 720 x 348 with its own art), Amiga, Macintosh (colour canvas; Plus and SE natively
at 512 x 342 with the 1-bit art). The 8-bit machines are left out: the engine keeps a 3 KB map and redraws a scrolling
diagonal picture every frame, which the portable layer cannot do at a playable rate there. CGA is left out: the scrolling
valley ran at 1 to 2 frames a second even at 3000 DOSBox cycles (about ten times an 8088) and dithered to a blur in
640 x 200. The Hercules edition wants a fast 386.

Later extension: two more sorties (the gorge and the dam country, `mission3.cmlevel` and `mission4.cmlevel`, quotas 7 and
8) and a fresh aircraft for every valley cleared.
