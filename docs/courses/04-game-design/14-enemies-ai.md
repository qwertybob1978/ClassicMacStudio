# 14. Enemies and simple artificial intelligence

## Goal

At the end you can describe an enemy behaviour as rules and predict it.

## Words you need

- **AI** (artificial intelligence): in games, the rules that decide what a computer-controlled thing does.
- **Behaviour**: what it does in a given situation.

## Explanation

A good enemy is understandable and not perfect. In [Cellar Chase](../../games/types/maze/maze/maze-chase.md) the pink ghost heads for you and
the cyan ghost for a point four squares ahead of you. Together they often trap you from two sides. Both are slower than
you and never turn back except in a dead end, so you can plan.

The computer player of [Flip Fields](../../games/types/board/reversi/flip-fields.md) shows another kind. On easy it takes the move that flips the most
discs. On medium and hard it looks several moves ahead and values corners highly. The easy rule is simple and plays
badly, which is useful.

## Follow along

Play Flip Fields on easy and on hard. In Cellar Chase, stand still in one place and watch the two ghosts.

## Design questions

There is no single right answer. Write your answer and your reason.

1. Why is "take the most discs now" a weak strategy?
2. What would happen if the ghosts could turn back at any time?
3. Design an enemy with two rules that looks cleverer than it is.

## Your game

Describe each enemy or obstacle of your game in two or three "if ... then" rules.

## Common mistakes

- An enemy that knows things the player cannot.
- So much cleverness that the player cannot see it; it looks like chance.

## Worked example

[Reasoning for chapter 14](solutions/14-enemies-ai.md). Try the questions first.

[Previous chapter](13-difficulty.md) | [Course index](README.md) | [Next chapter](15-economy.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
