# 24. The program: states, loop, input and collision

## Goal

At the end you can find the main parts of a game program and change one.

## Words you need

- **Game state**: which part of the game is running: title, play, win, loss.
- **Game loop**: read input, update, draw, many times each second.
- **Collision**: two things meeting.

## Explanation

Most games here keep the rules in an **engine** file and the drawing in another. In Cellar Chase, `maze_engine.h` advances
the world by one frame and the drawing code reads the result. This split makes it possible to test the rules without a
screen. If programming is new to you, take [course 1](../01-c/README.md) first, or ask a programmer to help with this part.

## Follow along

Open `src/maze_engine.h` of a Cellar Chase project. Find where a dot is eaten. Do not change anything yet. Then follow
chapter 12 of course 1, [the game loop](../01-c/12-game-loop.md).

## Design questions

There is no single right answer. Write your answer and your reason.

1. Which states does your game have, and how does it move between them?
2. What happens first in your loop when two things meet at the same moment?
3. Why are rules and drawing apart?

## Your game

Draw your state diagram. Then make one rule of your game work in your project.

## Common mistakes

- Changing many things before building once.

## Further reading

Robert Nystrom, *Game Programming Patterns* ([gameprogrammingpatterns.com](https://gameprogrammingpatterns.com)). Check that you have a current edition.

## Worked example

[Reasoning for chapter 24](solutions/24-program.md). Try the questions first.

[Previous chapter](23-data-rules.md) | [Course index](README.md) | [Next chapter](25-vectors-depth.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
