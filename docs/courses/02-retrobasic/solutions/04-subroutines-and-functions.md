# Solutions for chapter 4: Subroutines and functions

## Exercise 1

<!-- basic: s04 -->
```basic
RANDOMIZE 3
FOR i = 1 TO 5
  PRINT Roll(20);
NEXT
PRINT

FUNCTION Roll(BYVAL sides)
  Roll = RND(sides) + 1
END FUNCTION
```

<!-- output: s04 -->
```text
 17  15  11  12  19
```

## Exercise 2

It says `You won 0 rounds`. `Judge` then counts in a local variable of its own, which starts empty on every call.

[Back to the chapter](../04-subroutines-and-functions.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
