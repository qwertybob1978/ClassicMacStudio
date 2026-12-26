# 7. Constraints as a design tool

## Goal

At the end you can use the limits of a machine to make better decisions.

## Words you need

- **Constraint**: a limit you must work within: memory, screen, colours, keys, time.

## Explanation

Limits remove choices, which makes the remaining choices easier. The repository shows real limits. The manual of
[Orbit Pinball](../../games/types/action/pinball/scrolling-pinball.md) says that the game is not offered on the Commodore 64 because its code and tables do
not fit. [Sunset Circuit](../../games/types/racing/pseudo-3d/pseudo-3d-racing.md) has a reduced road renderer for slower machines: no hills and fewer rivals.
The Hercules screen has one colour, so its editions use art drawn for one colour.

## Follow along

Build the same game, for example Depot Shift, for two or three targets that you can run: MS-DOS with Hercules, the
Commodore 64 (VICE) or the Amiga. Note every difference you see.

## Design questions

There is no single right answer. Write your answer and your reason.

1. What information does colour carry in one edition that another must carry by shape?
2. Which part of your game would you cut first if memory ran out? Why that part?
3. Which limit would improve your design if you imposed it yourself?

## Your game

Choose your target platform and write its limits for your game: screen size, colours, keys, sound.

## Common mistakes

- Designing on a fast machine and discovering the limit at the end.
- Treating the small screen as a smaller copy of the large one.

## Further reading

Robert Nystrom, *Game Programming Patterns* ([gameprogrammingpatterns.com](https://gameprogrammingpatterns.com)), for how programs meet such limits. Check that you have a current edition.

## Worked example

[Reasoning for chapter 7](solutions/07-constraints.md). Try the questions first.

[Previous chapter](06-concept.md) | [Course index](README.md) | [Next chapter](08-scope.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
