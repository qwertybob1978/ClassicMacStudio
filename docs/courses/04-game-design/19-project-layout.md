# 19. Project layout: assets apart from code

## Goal

At the end you can follow one asset from the editor into the built game.

## Words you need

- **Asset**: a piece of content: picture, level, sound, table.
- **Export**: turning an asset into a form the program can use, here a C header.

## Explanation

A ClassicStudio project has `src/` (code and generated files), `assets/` (content, one folder per kind), `docs/` and
`build/`. The content is edited with editors and exported to headers when you build. Designers can then change the game
without touching the code. [User manual: the workspace](../../userManual.md#2-the-workspace).

## Follow along

1. Make a Depot Shift project.
2. Open `assets/data/depot.cmdata` as a text file and find the first level.
3. Build, then find the same level in `src/depot_data.h`.

## Design questions

There is no single right answer. Write your answer and your reason.

1. What happens if you edit the generated header by hand?
2. Which content of your game should be an asset?
3. Who profits from this split besides you?

## Your game

Make your project from the closest template and list its asset files. Delete nothing yet.

## Common mistakes

- Editing a generated file. The next export overwrites it.
- Numbers hidden in code.

## Worked example

[Reasoning for chapter 19](solutions/19-project-layout.md). Try the questions first.

[Previous chapter](18-interface.md) | [Course index](README.md) | [Next chapter](20-pictures.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
