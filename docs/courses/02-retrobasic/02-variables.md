# 2. Variables, expressions, input and output

## Goal

At the end you can keep values in variables, calculate, and write a number guessing game.

## Words you need

- **Variable**: a named place for a value.
- **Expression**: values and operators that give a new value, for example `tries + 1`.
- **Integer**: a whole number. In RetroBASIC it is from -32768 to 32767.
- **Constant**: a named value that never changes.

## Variables

A variable exists as soon as you use it. A name that ends in `$` holds text; any other name holds an integer. There are
no decimal numbers: `7 \ 2` is 3 and `7 MOD 2` is 1 (the remainder).

## Random numbers

`RND(100)` gives a number from 0 to 99. `RANDOMIZE` sets where the series starts. With a fixed number, such as 7, the
game is the same every time, which helps you test. With `RANDOMIZE TIMER` it is different each time.

## The guessing game

<!-- basic: p02 -->
```basic
' Guess the number
CONST Highest = 100

RANDOMIZE 7                 ' use RANDOMIZE TIMER for a new number each time
secret = RND(Highest) + 1
tries = 0

PRINT "I have a number from 1 to"; Highest
DO
  INPUT "Your guess"; guess
  tries = tries + 1
  IF guess < secret THEN
    PRINT "Higher"
  ELSEIF guess > secret THEN
    PRINT "Lower"
  END IF
LOOP UNTIL guess = secret

PRINT "Correct after"; tries; "tries"
```

<!-- input: p02 -->
```text
50
25
37
31
34
```

<!-- output: p02 -->
```text
I have a number from 1 to 100
Your guess? 50
Lower
Your guess? 25
Higher
Your guess? 37
Lower
Your guess? 31
Higher
Your guess? 34
Correct after 5 tries
```

`DO ... LOOP UNTIL` repeats the lines between them until the condition is true. You learn loops in chapter 3.

## Follow along

Run the game. Then change `Highest` to 1000. Notice that you only change one line: that is why constants are useful.

## Exercises

1. Allow only seven tries. After the seventh wrong guess the program says the number. **Check:** type 1 to 7.
2. Predict the output of `PRINT 17 \ 5; 17 MOD 5` and run it.

## Common mistakes

- Using `=` to compare is correct in BASIC, but remember it also stores a value: `a = b` on its own line changes `a`.
- A number too large for an integer wraps around to a negative number, with no error.

## Solutions

[Solutions for chapter 2](solutions/02-variables.md).

[Previous chapter](01-first-program.md) | [Course index](README.md) | [Next chapter](03-decisions-and-loops.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
