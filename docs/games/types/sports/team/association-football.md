# Association football

**Touchline Cup** is an original three-a-side football game. You coach Wharf
FC against Orchard. Win by scoring more goals before full time. Both clubs
have two outfield players and an automatic goalkeeper.

## Play

Choose **Game → Touchline Cup** in the New Project wizard, then **Build & Run**.
Your team attacks right. The CPU responds after each successful move, pass,
tackle, shot, or wait. Switching players and adjusting aim are free.

- **WASD** moves the selected outfield player one square. **G** switches
  between your players. Their numbers are `1` and `2`, and the rivals are
  `A` and `B`. Goalkeepers are `K`.
- **P** passes to your teammate when the selected player has the ball.
  An opponent close to both players can intercept a pass.
- **T** attempts a tackle from an adjacent square. The carrier may shield
  the ball. **E** holds position or distributes from your goalkeeper.
- **I/K** aim at the top, middle, or bottom of goal. **Space** shoots from
  within six squares of the goal line. A shot close to the keeper's
  position is easier to save. On the opening kickoff, move right once,
  aim high with **I**, and press **Space**.
- **R** starts a new match and **Q** quits. A tie stays a draw.

The selected player has a `^` marker, the ball has an `o`, and `@` means
the selected player has the ball.

## Edit the teams

Open the **Data** tab to see `touchline.cmdata`, which loads with the project.
Change club names, player abilities, or match length. Click **Save** for the editable tables, then
**Export C** to update `touchline_data.h` and rebuild. Keep two clubs and six roster rows in order:
two outfield players and a keeper for each club. Each match has one rules row.
The `shoot_range` rating controls how close a CPU player gets before shooting.
