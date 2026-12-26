# 15. Economies, numbers and balance

## Goal

At the end you can put the numbers of a game in a table and find a broken one.

## Words you need

- **Economy**: the things that flow in a game: money, time, health, material, and how they change.
- **Balance**: no option is far stronger or weaker than intended.
- **Exploit**: a way to gain without the intended effort.

## Explanation

[Breakwater Ledger](../../games/types/strategy/other/logistics-strategy.md) keeps ports, cargo prices, route durations and contracts in `harbor.cmdata`.
Its manual gives a rule for editors: keep each local selling price at or below the purchase price, so that nobody can
make money without leaving port. That is an exploit prevented by a rule about numbers.

## Follow along

Copy the prices of the four ports into a spreadsheet (your own, or the one of ClassicStudio). For each route, calculate
the profit of a full hold, minus fuel and fees as shown by the route forecast. Find the best route.

## Design questions

There is no single right answer. Write your answer and your reason.

1. Is one route so good that the others are pointless? How would you repair it?
2. The hold grows from 12 to 20 units for 180 credits. After how many trips does it pay back?
3. Which numbers would you never let the player see, and why?

## Your game

Make the balance table of your game: every number, its unit, and why it has this value.

## Common mistakes

- Changing numbers by feeling, without writing them down.
- Balancing one number without looking at what it is connected to.

## Worked example

[Reasoning for chapter 15](solutions/15-economy.md). Try the questions first.

[Previous chapter](14-enemies-ai.md) | [Course index](README.md) | [Next chapter](16-strategy.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
