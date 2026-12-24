# Depot Shift on the Atari ST: change a level and play it

You build a crate-pushing puzzle for the Atari ST, change one of its levels in the Data editor and play the result in
Hatari. Set up the tools first: [Atari ST guide](../../docs/platforms/atari-st.md).

## 1. Create the project

**File > New > Atari ST / STE**, choose **Atari ST, colour monitor**, then **Game > Depot Shift (graphics)**.
Choose a folder and **Finish**.

## 2. Build and run

Choose **Build & Run**. Hatari opens in a window and starts the game.

![Depot Shift on an Atari ST](../../docs/images/overview/depot-shift-atari-st.png)

Push every crate onto a goal. Move with the cursor keys, `W` `A` `S` `D` or a joystick in port 1. `U` takes a move
back, `R` restarts the level and `Q` or `Esc` leaves.

## 3. Change the level

1. Open the project's level data from the Project pane (`assets/data/depot.cmdata`).
2. Move a wall or a crate in the first level, and save.
3. **Build & Run** again. The build exports the data to `src/depot_data.h`, and the game shows your level.

## 4. Change the art

Open `assets/sprites/depot.cmsprites` in the Sprites tab, redraw the crate and save. Build & Run again.

## 5. Put it on a disk

**Home > Disk image** saves a `.st` disk that starts the game when the machine boots. **Home > Write to floppy**
writes it with a Greaseweazle.
