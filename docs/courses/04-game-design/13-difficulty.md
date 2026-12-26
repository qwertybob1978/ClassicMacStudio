# 13. Difficulty and progression

## Goal

At the end you can plan how your game gets harder.

## Words you need

- **Difficulty**: how much skill or thought the game asks.
- **Progression**: how things change as the player advances.

## Explanation

Difficulty should rise as the player learns. [Starfall Guard](../../games/types/shooter/shoot-em-up/fixed-shooter.md) has ten waves. Each has its own
formation, starts lower, marches and bombs faster, and from the fourth wave some invaders take two hits. The formation
also speeds up as it gets smaller, so each wave ends with its hardest moment.

The `tuning` and `waves` tables of `assets/data/arcade.cmdata` hold these numbers.

## Follow along

Play until you lose. Write down the wave. Make `waves` or `tuning` easier in the **Data** editor and play again.

## Design questions

There is no single right answer. Write your answer and your reason.

1. Draw the difficulty of the ten waves as a line. Where should there be a rest?
2. Difficulty options or a game that adapts: what are the advantages of each?
3. How do you make a game harder without making it unfair?

## Your game

Plan the progression of your game as a table: stage, new element, what the player must do.

## Common mistakes

- Tuning the game for yourself. You are the best player of your own game.
- A sudden jump in difficulty.

## Worked example

[Reasoning for chapter 13](solutions/13-difficulty.md). Try the questions first.

[Previous chapter](12-level-design.md) | [Course index](README.md) | [Next chapter](14-enemies-ai.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
