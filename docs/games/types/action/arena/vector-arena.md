
# Vector Arena

Clear three asteroid waves with a rotating wireframe ship. A hit scores 100 points. You have three lives and a
short recovery period after each collision. The ship, shots and asteroids wrap at the edges.

![Vector Arena running with the host graphics backend](../../../../images/games/vector-arena.png)

## Create and play

1. Choose **New > Game > Vector Arena (graphics)**. The template is available for Mac, DOS, Amiga, C64/C128
   and the enhanced 128 KB Apple IIe. Select the corresponding graphics profile.
2. Use **Build & Run** to start a sortie. A and D rotate, W thrusts, S reverses thrust, and Space fires.
   The arrow keys follow the same directions. P pauses and Q or Esc quits where the backend provides Esc.
3. Clear all three waves to win. Collisions use up lives. In **Window > Tests**, run the win, lose and quit scripts.

## Edit the models

Open ship.cmmesh or asteroid.cmmesh under assets/meshes in the Project tree. Change the outline in Mesh, then
save the document and choose **Export C**. The game uses mesh_ship, mesh_asteroid and mesh_ship_camera from
the generated headers. Rebuild to use your changes.
