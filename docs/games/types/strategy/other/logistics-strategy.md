# Logistics strategy

**Breakwater Ledger** is an original coastal shipping game. You operate one
ship, trade between four ports and fulfil a delivery contract before its
deadline. Each charter requires both its cash goal and all contracted deliveries.

## Play

In the New Project wizard, select **Game** and **Breakwater Ledger**, then
build and run. **1** starts **Supply Run**. **2** starts **Winter Works**, **3** **Spice Run** and **4**
**Storm Season**. Each key replaces the current charter. **Q** quits.

- **G** changes the selected cargo. **B** buys one lot and **S** sells one.
- **D** picks your next port. The route forecast shows days, fuel, hull wear,
  fees, and the sale price on arrival for the selected cargo. Rough seas can
  increase a trip's time, fuel use, and wear. **V** sails the displayed route.
- **F** buys up to five units of fuel. **M** repairs up to 12 hull points.
  Both charges are based on the amount supplied. **U** raises hold capacity
  from 12 to 20 lots for 180 credits.
- **L** delivers one lot of the contracted cargo at its named port. The
  contract pays the local sale price plus the displayed bonus.

For the first charter, buy eight lots of grain at Merewick, sail to Alderbay,
and deliver all eight lots. In Winter Works, source tools at Cinder for
Saltreach. Budget a refuelling stop before the last leg. Spice Run asks for more timber at Cinder with a larger cash
goal; Storm Season ships tools back to Merewick on a bigger bonus and a bigger target.

## Edit the economy

The wizard copies `harbor.cmdata` into the project source folder. Load it in
the **Data** tab to edit ports, cargo prices, route durations, and charters.
After editing, export C over `harbor_data.h` and rebuild. Keep the table names,
column names, and row order. The market has three adjacent rows per port in
cargo order, and the routes have four adjacent rows per origin in destination
order. Keep diagonal route times at zero and other route times positive.
Keep each local sale price at or below its purchase price to prevent trading
for a profit without leaving port.

## Graphical version

**Breakwater Ledger (graphics)** keeps the rules and replaces the text panels
with icons beside each figure (port, cash, fuel, hull, cargo, route, charter),
two progress bars (cash against the goal, days against the deadline) and a
ship sprite that sails along the quay as the deadline nears. The icons are in
`retro_art.h` and `harbor.cmsprites`.

![Breakwater Ledger, opening day](../../../../../tutorial/games/strategy/other/logistics-strategy/host/harbor-management_1.png)
![Breakwater Ledger, after a delivery](../../../../../tutorial/games/strategy/other/logistics-strategy/host/harbor-management_2.png)

## Endings and test scripts

The Tests pane (Window > Editors > Tests) generates one control script per ending of this game and runs it headless on
the host backend (`harbor-management`). Each script is a `.cmtest` file in `assets/tests` with the key steps and an assertion that the
game ended with that ending id.

| Ending | How the generated script reaches it |
|---|---|
| `win` | Supply Run: buy 12 grain (`b`), sail to Alderbay (`v`) and deliver 8 tons (`l`) for the contract bonus and the cash goal. |
| `deadline` | Winter Works (`2`): keep sailing and refuelling without trading until the day passes the deadline. |

## Sound

A calm rolling tune in A minor, a coin sound for buying and selling, a confirmation, a sailing swell, a low alert when an order is refused and a chime when the charter is complete. M repairs the hull here, so the mute key is **X**. The Apple II edition is silent (no room).

Sound is on in the graphical editions; **X** mutes and unmutes it. The tune and the effects are the game's sound document `assets/sound/harbor.cmsound`: open it in the Music designer to change the notes, then choose **Game sound** in the export drop-down and press Export, which rewrites `src/game_sound.h` before the next build. Sound is silent on the Game Test host and in text editions. The tempo is counted in screen frames (written for 50 Hz), so a 60 Hz screen plays it about 20 % faster; adjust the document's tempo to taste.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The Commodore 64 edition keeps the classic single-voice tune because the program has too little room left below `$8800` (or the game is silent there). Original tunes only; not measured on hardware.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Hercules and compact Macintosh

On these screens Breakwater Ledger runs on the whole native 1-bit screen (720 x 348 and 512 x 342) with pictures of its own.
Edit them in **harbor_herc.cmsprites** (cells of 22 x 14 pixels) and **harbor_mac.cmsprites** (16 x 14); 0 is black,
1 is lit and 2 is transparent.

## Commodore 128D and 128DCR, two screens

The dual screen edition shows the game on the 40-column screen and its instructions on the 80-column screen; F5 and F7
turn the pages. It needs a 16 MB REU and runs from its cartridge image. Edit the pages in `assets/manual/manual.cmmanual`
and, for the C128DCR bitmap pages, the pictures in `assets/sprites/manual_art.cmsprites` (see the
[user manual](../../../../userManual.md#dual-screen-c128d-and-c128dcr)).
