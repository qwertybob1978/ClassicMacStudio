# Solutions for chapter 5: Arrays and strings

## Exercise 1

<!-- basic: s05 -->
```basic
INPUT "A word"; word$
vowels = 0
FOR i = 1 TO LEN(word$)
  IF INSTR("AEIOU", UCASE$(MID$(word$, i, 1))) > 0 THEN vowels = vowels + 1
NEXT
PRINT "Vowels:"; vowels
```

<!-- input: s05 -->
```text
Education
```

<!-- output: s05 -->
```text
A word? Education
Vowels: 5
```

## Exercise 2

Print cards 0 to 4 for the first player and 5 to 9 for the second. Each card is in the deck once, so no card repeats.

[Back to the chapter](../05-arrays-and-strings.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
