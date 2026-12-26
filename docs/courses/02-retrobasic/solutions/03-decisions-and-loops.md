# Solutions for chapter 3: Decisions and loops

## Exercise 1

<!-- basic: s03 -->
```basic
CONST Questions = 4
score = 0

FOR q = 1 TO Questions
  READ question$, answer$
  PRINT question$
  INPUT reply$
  IF UCASE$(reply$) = answer$ THEN score = score + 1
NEXT

PRINT "Score:"; score; "of"; Questions
PRINT "That is"; score * 100 \ Questions; "percent"

DATA "Which company made the 8088?", "INTEL"
DATA "How many bits are in a byte?", "8"
DATA "Which word starts a counting loop?", "FOR"
DATA "Which word ends a SUB?", "END SUB"
```

<!-- input: s03 -->
```text
intel
8
for
stop
```

<!-- output: s03 -->
```text
Which company made the 8088?
? intel
How many bits are in a byte?
? 8
Which word starts a counting loop?
? for
Which word ends a SUB?
? stop
Score: 3 of 4
That is 75 percent
```

## Exercise 2

```basic
FOR i = 10 TO 1 STEP -1
  PRINT i
NEXT
```

[Back to the chapter](../03-decisions-and-loops.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
