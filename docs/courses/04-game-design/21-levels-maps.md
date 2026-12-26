# 21. Levels and maps

## Goal

At the end you have built your levels in an editor and checked them.

## Explanation

Different games use different editors: the **Data** editor for tables of rows (Depot Shift), the **Level** editor for
tile maps with objects (Cellar Chase: walls, the keeper **P** and the ghosts **A** and **B**), the **Map** editor for
strategy maps (Watershed). The Level editor of Cellar Chase has **Validate**, which reports dots that the keeper cannot
reach. A tool that checks content saves many hours. See [editing a level](../../userManual.md#editing-a-level).

## Follow along

Make a Cellar Chase project, open `assets/levels/maze.cmlevel`, close a corridor so that a dot cannot be reached, and
press **Validate**. Read the report. Repair the level.

## Design questions

There is no single right answer. Write your answer and your reason.

1. Which checks would an editor for your levels need?
2. What should the editor allow even though it is unusual?
3. How do you name and order your levels?

## Your game

Enter your three levels in your project and play them in the order of chapter 12.

## Common mistakes

- Testing only the levels you changed last.

## Worked example

[Reasoning for chapter 21](solutions/21-levels-maps.md). Try the questions first.

[Previous chapter](20-pictures.md) | [Course index](README.md) | [Next chapter](22-sound.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
