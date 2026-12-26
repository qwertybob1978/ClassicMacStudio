# 23. Tables, text and rules as data

## Goal

At the end the numbers and texts of your game are in editable tables.

## Explanation

[Lucky Reels](../../games/types/casino/slot-machine/lucky-reels.md) keeps symbols, reel strips, pay table and tuning in `reels.cmdata`. Card games use a
**Rules** pack (`twentyone.cmrules`: start chips, bets, dealer rule). Mars Conquest keeps even its story in a table, so it
can be changed and translated in the editor.

## Follow along

Open `twentyone.cmrules` in the **Rules** editor of a Twenty-One project. Change `dealer_stands`, press **Validate**,
**Save**, **Export C**, build and play ten hands.

## Design questions

There is no single right answer. Write your answer and your reason.

1. Which rules would you not make editable? Why?
2. What should the program do when a table holds a silly value?
3. Why keep texts out of the code?

## Your game

Move at least five numbers and all texts of your game into a table.

## Common mistakes

- A value that can crash the game when edited.

## Worked example

[Reasoning for chapter 23](solutions/23-data-rules.md). Try the questions first.

[Previous chapter](22-sound.md) | [Course index](README.md) | [Next chapter](24-program.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
