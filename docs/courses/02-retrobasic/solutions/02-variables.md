# Solutions for chapter 2: Variables, expressions, input and output

## Exercise 1

<!-- basic: s02 -->
```basic
' Guess the number with at most seven tries
CONST Highest = 100, Limit = 7

RANDOMIZE 7
secret = RND(Highest) + 1
tries = 0
found = 0

PRINT "I have a number from 1 to"; Highest
DO UNTIL found OR tries = Limit
  INPUT "Your guess"; guess
  tries = tries + 1
  IF guess < secret THEN
    PRINT "Higher"
  ELSEIF guess > secret THEN
    PRINT "Lower"
  ELSE
    found = -1
  END IF
LOOP

IF found THEN
  PRINT "Correct after"; tries; "tries"
ELSE
  PRINT "No tries left. It was"; secret
END IF
```

<!-- input: s02 -->
```text
1
2
3
4
5
6
7
```

<!-- output: s02 -->
```text
I have a number from 1 to 100
Your guess? 1
Higher
Your guess? 2
Higher
Your guess? 3
Higher
Your guess? 4
Higher
Your guess? 5
Higher
Your guess? 6
Higher
Your guess? 7
Higher
No tries left. It was 34
```

## Exercise 2

` 3  2`: 17 divided by 5 is 3, with 2 left over.

[Back to the chapter](../02-variables.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
