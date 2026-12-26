# 3. Decisions and loops

## Goal

At the end you can use `IF`, `SELECT CASE` and `FOR`, and write a quiz.

## Words you need

- **Condition**: a test that is true or false, for example `guess < secret`.
- **Loop**: lines that run more than once.

## Decisions

`IF ... THEN ... ELSEIF ... ELSE ... END IF` chooses between lines. `SELECT CASE` compares one value with several
possibilities, which is easier to read than many `IF` lines.

## Loops

- `FOR i = 1 TO 3 ... NEXT` repeats a known number of times.
- `DO WHILE condition ... LOOP` and `DO ... LOOP UNTIL condition` repeat as long as needed.
- `WHILE condition ... WEND` is the older form.

## The quiz

The questions are kept in `DATA` lines at the end. `READ` takes the next items.

<!-- basic: p03 -->
```basic
' A quiz with three questions
score = 0

FOR q = 1 TO 3
  READ question$, answer$
  PRINT question$
  INPUT reply$
  SELECT CASE UCASE$(reply$)
    CASE answer$
      PRINT "Correct"
      score = score + 1
    CASE ""
      PRINT "No answer"
    CASE ELSE
      PRINT "The answer is "; answer$
  END SELECT
NEXT

PRINT "Score:"; score; "of 3"

DATA "Which company made the 8088?", "INTEL"
DATA "How many bits are in a byte?", "8"
DATA "Which word starts a counting loop?", "FOR"
```

<!-- input: p03 -->
```text
intel
4
for
```

<!-- output: p03 -->
```text
Which company made the 8088?
? intel
Correct
How many bits are in a byte?
? 4
The answer is 8
Which word starts a counting loop?
? for
Correct
Score: 2 of 3
```

`UCASE$` makes capital letters, so `intel` and `INTEL` are both right.

## Follow along

Add your own question: one `DATA` line, and change `3` in two places. Exercise 1 shows a better way.

## Exercises

1. Use a constant `Questions`, add a fourth question and print the score in percent. **Check:** three right of four gives
   75 percent.
2. Write a loop that counts down from 10 to 1. **Check:** you need `STEP -1`.

## Common mistakes

- Forgetting `END IF` or `NEXT`. The IDE names the line.
- Fewer `DATA` items than `READ` needs: the program stops with error 4.

## Solutions

[Solutions for chapter 3](solutions/03-decisions-and-loops.md).

[Previous chapter](02-variables.md) | [Course index](README.md) | [Next chapter](04-subroutines-and-functions.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
