# 11. Controls and feel

## Goal

At the end you can tune a jump and explain what changed.

## Words you need

- **Feel**: how the game responds to the hands of the player.
- **Tuning**: changing numbers until the behaviour is right.

## Explanation

Feel comes from numbers. In [Ember Ledges](../../games/types/action/platform/single-screen-platformer.md) the table `tuning` of `assets/data/ledge.cmdata` holds
`lives`, `walk_speed`, `jump_speed`, `gravity` and `foe_pace`. A higher `jump_speed` or a lower `gravity` gives a higher,
floatier jump. The levels are built for a jump of about 30 pixels, with ledges three rows apart and gaps of at most two
squares. Change the jump and you change the levels too.

## Follow along

1. Make an Ember Ledges project and run it. Jump ten times.
2. Open `assets/data/ledge.cmdata` in the **Data** editor. Change `jump_speed`. Save and build.
3. Change `gravity` instead. Compare.

## Design questions

There is no single right answer. Write your answer and your reason.

1. Which setting made the jump feel heavy? Which made it feel uncontrolled?
2. Why does a change of one number sometimes make a level impossible?
3. Your keyboard sends a repeated key after a delay. How can controls work well despite that?

## Your game

Write the controls of your game and try them on paper: every action, one key, no two actions on one key.

## Common mistakes

- Changing two numbers at once.
- Testing only your own habits. Let another person try.

## Further reading

Steve Swink, *Game Feel*. Check that you have a current edition.

## Worked example

[Reasoning for chapter 11](solutions/11-controls.md). Try the questions first.

[Previous chapter](10-paper-prototype.md) | [Course index](README.md) | [Next chapter](12-level-design.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
