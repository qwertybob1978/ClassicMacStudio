# 5. Arrays and strings

## Goal

At the end you can keep many values in an array, take text apart, and shuffle a deck of cards.

## Words you need

- **Array**: many values under one name, chosen by a number called the **index**.
- **String**: a value of text.

## Arrays

`DIM deck(51) AS BYTE` makes 52 places, numbered 0 to 51. A `BYTE` holds 0 to 255 and takes less memory. An index
outside the array stops the program with error 9.

## Strings

`LEN` gives the length, `MID$(s$, start, n)` a part (positions start at 1), `LEFT$` and `RIGHT$` the ends, and `+` joins
two strings.

## Cards and words

`OPTION EXPLICIT` means that every variable must be declared with `DIM`. It finds spelling mistakes for you.

<!-- basic: p05 -->
```basic
' A shuffled deck of cards, and a word turned round
OPTION EXPLICIT
DIM deck(51) AS BYTE
DIM i, j

RANDOMIZE 5
FOR i = 0 TO 51
  deck(i) = i
NEXT

' Shuffle: swap each card with a card at or before it
FOR i = 51 TO 1 STEP -1
  j = RND(i + 1)
  SWAP deck(i), deck(j)
NEXT

PRINT "Your hand:";
FOR i = 0 TO 4
  PRINT " "; CardName$(deck(i));
NEXT
PRINT

DIM word$, turned$
INPUT "A word"; word$
turned$ = ""
FOR i = LEN(word$) TO 1 STEP -1
  turned$ = turned$ + MID$(word$, i, 1)
NEXT
PRINT "Turned round: "; turned$
IF UCASE$(word$) = UCASE$(turned$) THEN PRINT "It is a palindrome"

FUNCTION CardName$(BYVAL card)
  DIM rank
  rank = card MOD 13
  CardName$ = MID$("A23456789TJQK", rank + 1, 1) + MID$("SHDC", card \ 13 + 1, 1)
END FUNCTION
```

<!-- input: p05 -->
```text
Level
```

<!-- output: p05 -->
```text
Your hand: 5D 7C QS 7H 2D
A word? Level
Turned round: leveL
It is a palindrome
```

The shuffle swaps each place with a random place at or before it. This gives every order the same chance. A
**palindrome** is a word that reads the same backwards.

`CardName$` takes `BYVAL card`: the array holds bytes, and a copy may be of another number type.

## Exercises

1. Count the vowels (A, E, I, O, U) in a word. **Check:** `Education` has 5.
2. Deal two hands of five cards. **Check:** no card appears twice.

## Common mistakes

- Starting `MID$` at 0. Positions start at 1, array indexes start at 0.
- A string longer than its capacity (80 characters unless you say otherwise) stops the program with error 15.

## Solutions

[Solutions for chapter 5](solutions/05-arrays-and-strings.md).

[Previous chapter](04-subroutines-and-functions.md) | [Course index](README.md) | [Next chapter](06-data-and-files.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
