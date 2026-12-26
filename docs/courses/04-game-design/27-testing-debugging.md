# 27. Testing and debugging on the target

## Goal

At the end you can reproduce a fault, find it and keep it from coming back.

## Words you need

- **Fault** (bug): behaviour that differs from what was intended.
- **Reproduce**: make it happen again on purpose.

## Explanation

Write the exact steps. Test where the game will run: an emulator is a good start, a real machine can differ. A test
script that once showed the fault shows if it returns. [Course 5](../05-requirements-testing/README.md) goes deeper into
testing.

## Follow along

Generate the test scripts of a game, then make a level impossible or a tuning value extreme on purpose. Run the tests
again and read which assertion fails.

## Design questions

There is no single right answer. Write your answer and your reason.

1. What is the difference between a fault in the code and a fault in the design?
2. A fault happens once in twenty games. What do you record?
3. Which three checks will you run before every release?

## Your game

Keep a list of faults of your game with steps, expected and actual behaviour.

## Common mistakes

- Fixing by trying changes until the symptom goes.

## Worked example

[Reasoning for chapter 27](solutions/27-testing-debugging.md). Try the questions first.

[Previous chapter](26-playtesting.md) | [Course index](README.md) | [Next chapter](28-performance.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
