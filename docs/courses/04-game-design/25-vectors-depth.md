# 25. Vectors and depth: flight and 3D games

## Goal

At the end you know how the repository makes depth, and what it costs a designer.

## Words you need

- **Wireframe**: a shape drawn with its edges only.
- **Mesh**: the list of points and edges or faces of a 3D shape.
- **Pseudo-3D**: a picture that looks deep but is built from flat lines.

## Explanation

[Sunset Circuit](../../games/types/racing/pseudo-3d/pseudo-3d-racing.md) draws its road line by line from track tables edited in the **Track** editor.
Lantern Reach draws wireframe ships with a shared mesh engine; meshes are edited in the **Mesh** editor. Depth changes the
design: the player sees less of what is coming, so warnings and size carry information.

## Follow along

Make a Sunset Circuit project. Change one segment in the **Track** editor to a sharp curve. Build and drive it.

## Design questions

There is no single right answer. Write your answer and your reason.

1. What must the player see early enough to react?
2. Which idea of yours would not gain anything from 3D?
3. What does 3D cost on a small machine?

## Your game

Decide whether your game needs depth. Write the reason.

## Common mistakes

- Choosing 3D for the look when the game is about planning.

## Worked example

[Reasoning for chapter 25](solutions/25-vectors-depth.md). Try the questions first.

[Previous chapter](24-program.md) | [Course index](README.md) | [Next chapter](26-playtesting.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
