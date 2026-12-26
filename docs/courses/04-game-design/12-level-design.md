# 12. Level design: teach, test, surprise

## Goal

At the end you have made three levels in an order that teaches.

## Words you need

- **Level**: one stage of a game with its own layout.

## Explanation

A level can do three jobs. **Teach**: show one new thing in a safe place. **Test**: ask the player to use it. **Surprise**:
combine it with something old in a new way.

[Depot Shift](../../games/types/puzzle/logic-and-spatial/sokoban-puzzle.md) has twelve levels whose shortest solutions grow from 9 moves to more than 60. Each level
is one row of the `levels` table: a name and seven strings of nine characters. `#` is a wall, `$` a crate, `.` a goal and
`@` the worker.

## Follow along

1. Make a Depot Shift project and open `depot.cmdata` in the **Data** editor.
2. Copy level 1 and change it. Press **Validate**: it checks the layout and searches for a solution.
3. Save, press **Export C**, build and play.

## Design questions

There is no single right answer. Write your answer and your reason.

1. What does your first level teach, without any words?
2. A level has one trick. How do you know the player learnt it, and did not just find it by chance?
3. Which of the twelve levels feels like a surprise? Why?

## Your game

Make three levels for your game: one that teaches, one that tests, one that surprises.

## Common mistakes

- Levels that are only larger, not different.
- Never letting anybody else try them. You know the solution.

## Worked example

[Reasoning for chapter 12](solutions/12-level-design.md). Try the questions first.

[Previous chapter](11-controls.md) | [Course index](README.md) | [Next chapter](13-difficulty.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
