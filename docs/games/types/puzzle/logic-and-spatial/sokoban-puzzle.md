# Sokoban puzzle

**Depot Shift** is an original crate-pushing game. Push each crate onto a
marked goal. You can push one crate at a time and cannot pull it. A crate
against a wall or in a corner can leave the puzzle unsolvable.

Choose **Game → Depot Shift** in New Project, then **Build & Run**.

- **WASD** moves the worker. **U** undoes a move or push, up to 64 moves back.
- **R** resets the current level. **N** advances after all crates are on goals.
- **Q** quits. The HUD counts moves and pushes separately.

The pack has three original levels: **Crosswind**, **Side Door**, and
**Fork Lift**. Text-mode targets use `@` for the worker, `$` for a crate,
`.` for a goal, and `*` for a crate on a goal. The native graphics backends
draw the same board with tile and worker sprites.

## Edit and validate levels

The project opens `depot.cmdata` in the **Data** tab. Each level is one row of
the `levels` table. Name the level and enter seven strings of nine characters in
`r0` through `r6`. Use spaces for empty floor, `#` for walls, the glyphs above,
and `+` for a worker on a goal. Each level needs one worker and equal,
nonzero numbers of crates and goals.

Click **Validate** to check the board layout and run the bounded puzzle
solver. If the search limit is reached, the check reports an inconclusive
result. Click **Save** for the editable pack, then **Export C** to update
`depot_data.h` before rebuilding.
