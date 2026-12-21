# Logistics strategy

**Breakwater Ledger** is an original coastal shipping game. You operate one
ship, trade between four ports and fulfil a delivery contract before its
deadline. Each charter requires both its cash goal and all contracted deliveries.

## Play

In the New Project wizard, select **Game** and **Breakwater Ledger**, then
build and run. **1** starts **Supply Run**. **2** starts **Winter Works**.
Either key replaces the current charter. **Q** quits.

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
Saltreach. Budget a refuelling stop before the last leg.

## Edit the economy

The wizard copies `harbor.cmdata` into the project source folder. Load it in
the **Data** tab to edit ports, cargo prices, route durations, and charters.
After editing, export C over `harbor_data.h` and rebuild. Keep the table names,
column names, and row order. The market has three adjacent rows per port in
cargo order, and the routes have four adjacent rows per origin in destination
order. Keep diagonal route times at zero and other route times positive.
Keep each local sale price at or below its purchase price to prevent trading
for a profit without leaving port.
