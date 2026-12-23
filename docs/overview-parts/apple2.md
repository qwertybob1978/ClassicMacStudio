# Apple II (AppleWin, cc65)

Graphics games: enhanced IIe, 128 KB profile (`apple-iiee-128k`, file suffix `apple2`). Shots from AppleWin at normal speed, built through the IDE build pipeline, with keys injected to play. Where a 64 KB (`apple-iie`) shot exists it carries the suffix `apple2-64k`.

| Game | Screenshot | What the shot shows | Status |
|---|---|---|---|
| Breakwater Ledger (Harbor) | images/overview/harbor-management-apple2.png, images/overview/harbor-management-apple2-64k.png | Day 1 after buying grain, route and hold status, command menu | ok (128 KB and 64 KB) |
| Watershed Councils | images/overview/watershed-strategy-apple2.png | River basin map with the guard and a founded town | ok (128 KB only) |
| Touchline Cup | images/overview/touchline-football-apple2.png | Pitch with players, kick-off moves made | ok |
| Depot Shift | images/overview/depot-shift-apple2.png, images/overview/depot-shift-apple2-64k.png | Level 1 warehouse, worker has moved | ok (128 KB and 64 KB) |
| Cellar Chase | images/overview/cellar-chase-apple2.png | Maze with ghosts and the player, dots eaten | ok (sprites flicker, see notes) |
| Starfall Guard | images/overview/starfall-guard-apple2.png | Invader formation, shields, cannon and a shot | ok (flicker, see notes) |
| Ember Ledges | images/overview/ember-ledges-apple2.png | Ledge screen with hero and a cinder | ok (flicker) |
| Canyon Strike | images/overview/canyon-strike-apple2.png | Ship in the canyon with enemies, score 50 | ok (128 KB only) |
| Torchlight Crypt | images/overview/torchlight-crypt-apple2.png | Crypt room with enemies | ok (128 KB only) |
| Comet Courier | images/overview/comet-courier-apple2.png | Scrolling level, hero, gems, score 50 | ok (128 KB only) |
| Vector Arena | images/overview/vector-arena-apple2.png | Wireframe ship and asteroid | ok (128 KB only) |
| Crypt Delve | images/overview/crypt-delve-apple2.png | Generated floor 1 map, hero moved | ok (graphics, 128 KB only) |
| Pong Duel | images/overview/pong-duel-apple2.png | Rally in progress, score 1:0 | ok (128 KB only) |
| Bellroot Caravan | images/overview/bellroot-caravan-apple2.png | Village map with the party and HUD | ok (hero barely moved) |
| Floodplain Signals | images/overview/floodplain-signals-apple2.png | Reed Station map, unit panel, turn 1 | ok |
| Kiln Circuit | images/overview/kiln-circuit-apple2.png | Two fighters in the ring, health bars, move menu | ok |
| Glass Archive | images/overview/glass-archive-apple2.png | Intake gallery map with HUD | ok |
| Flip Fields | images/overview/flip-fields-apple2.png | 8 x 8 board with discs and cursor | ok |
| Twenty-One Table | images/overview/twentyone-table-apple2.png | Hand in progress, dealer and player cards | ok |
| Lucky Reels | images/overview/lucky-reels-apple2.png | Three reels after a spin, credits, pay prompt | ok |
| HCM | images/overview/hcm-apple2.png | Gallery room with topics and notes | text edition (no graphical HCM on the Apple II) |
| Sunset Circuit | none | | not offered (needs about 1.7 KB more than the 128 KB profile has) |
| Orbit Pinball | none | | not offered (overflows the Apple II memory) |
| Metro Planner | none | | not offered (code and tables exceed the Apple II memory) |
| Portable puzzle | none | | not part of the list; the text edition exists but was not shot |

Not offered on the 64 KB profile (hidden by `Fits`): Watershed (graphics), Canyon Strike, Torchlight Crypt, Comet Courier, Vector Arena, Crypt Delve, Pong Duel (and the graphical Orbit Pinball, HCM).

## Notes

- Graphics editions run slowly in AppleWin at 1 MHz: the READY / GET READY phase of Cellar Chase, Starfall Guard and Ember Ledges lasts a minute or more of wall time, and full redraws of Flip Fields, Twenty-One Table and the Depot take several seconds. Playable but sluggish for the real-time games.
- Software sprites flicker: in Cellar Chase, Starfall Guard and Ember Ledges the player and enemies are visible in only some captured frames (the sprite is restored and redrawn each present). The chosen shots are frames in which they are visible. In Starfall Guard the formation never advanced during a 4 minute run (lives showed 2 with score 0), which may be a real defect worth a look.
- Turn-based games draw slowly, so captures taken too early show half-drawn boards (Flip Fields, Twenty-One Table, Depot).
- Shots are taken from the emulator window (PrintWindow), cropped to the screen and scaled to 842 x 577.
