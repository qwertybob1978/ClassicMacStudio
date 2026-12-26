# 4. Subroutines and functions

## Goal

At the end you can split a program into named parts and write a dice game.

## Words you need

- **Subroutine** (`SUB`): a named group of lines that you can run by its name.
- **Function**: like a subroutine, but it gives back a value.
- **Parameter**: a value that you hand over to a subroutine or function.
- **Local** variable: one that only exists inside the subroutine.

## Why split a program

A long program is hard to read. Give each job a name. You can then test and change one job at a time.

## The dice game

<!-- basic: p04 -->
```basic
' Dice game: you and the computer each roll two dice
RANDOMIZE 3

DIM SHARED wins

FOR round = 1 TO 3
  you = Roll + Roll
  computer = Roll + Roll
  PRINT "Round"; round; " you:"; you; " computer:"; computer
  Judge you, computer
NEXT
PRINT "You won"; wins; "rounds"

FUNCTION Roll
  Roll = RND(6) + 1
END FUNCTION

SUB Judge(a, b)
  IF a > b THEN
    PRINT "  You win"
    wins = wins + 1
  ELSEIF a < b THEN
    PRINT "  The computer wins"
  ELSE
    PRINT "  Draw"
  END IF
END SUB
```

<!-- output: p04 -->
```text
Round 1  you: 6  computer: 9
  The computer wins
Round 2  you: 6  computer: 3
  You win
Round 3  you: 5  computer: 3
  You win
You won 2 rounds
```

`Roll` is a function: it sets its own name to the result. `Judge` is a subroutine. `DIM SHARED wins` makes the variable
visible inside subroutines too; without `SHARED`, `Judge` would have its own `wins`.

Parameters are passed **by reference**: the subroutine works on the caller's variable and can change it. Write `BYVAL`
before a parameter to pass a copy.

## Follow along

Run the game. Change the seed in `RANDOMIZE 3` to `TIMER`.

## Exercises

1. Change `Roll` to `Roll(BYVAL sides)` and print five rolls of a 20-sided die. **Check:** all numbers are from 1 to 20.
2. Remove `SHARED` and run. Explain the last line.

## Common mistakes

- Forgetting `SHARED` for a value that a subroutine must change.
- Changing a parameter by accident: it also changes the caller's variable. Use `BYVAL`.

## Solutions

[Solutions for chapter 4](solutions/04-subroutines-and-functions.md).

[Previous chapter](03-decisions-and-loops.md) | [Course index](README.md) | [Next chapter](05-arrays-and-strings.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
