# 28. Performance on small machines

## Goal

At the end you know where the time goes and what a designer can do about it.

## Explanation

Small machines draw slowly. Programs here often redraw only what changed (Starfall Guard redraws invader tiles only where
the formation moved). A designer helps: fewer moving things, stable backgrounds, turn-based play where speed is not the
point. Measure on the target with the emulator set to its real speed.

## Follow along

Run a game in DOSBox and lower the speed with Ctrl+F11 (raise it with Ctrl+F12). Note when the play suffers.

## Design questions

There is no single right answer. Write your answer and your reason.

1. Which part of your screen changes every frame? Must it?
2. A slower machine plays the same race more slowly. Is that fair?
3. What would you cut first?

## Your game

Set a speed goal for your game and test it at a low emulator speed.

## Common mistakes

- Judging speed on a fast emulator setting.

## Worked example

[Reasoning for chapter 28](solutions/28-performance.md). Try the questions first.

[Previous chapter](27-testing-debugging.md) | [Course index](README.md) | [Next chapter](29-release.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
