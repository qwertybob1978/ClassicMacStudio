# 6. Data and files

## Goal

At the end you can keep a high score table in a file.

## Words you need

- **File**: data on a disk that stays after the program ends.
- **Record**: the data about one thing, here a name and its points.

## Records with two arrays

RetroBASIC has no record type yet. Use one array for each field, with the same index: `who$(2)` and `points(2)` belong
together.

## Files

`OPEN name$ FOR OUTPUT|INPUT|APPEND AS #n` opens a text file. `WRITE #` writes a line that `INPUT #` can read back.
`EOF(n)` is true at the end. Always `CLOSE`. `FILEEXISTS` avoids an error when the file is not there yet.

## The table

<!-- basic: p06 -->
```basic
' A high score table with three places, kept in a file
CONST Places = 3
DIM SHARED who$(Places)
DIM SHARED points(Places)

LoadTable
ShowTable
INPUT "Your name"; newName$
INPUT "Your points"; newPoints
Add newName$, newPoints
ShowTable
SaveTable

SUB LoadTable
  FOR i = 1 TO Places
    who$(i) = "---"
    points(i) = 0
  NEXT
  IF FILEEXISTS("SCORES.TXT") THEN
    OPEN "SCORES.TXT" FOR INPUT AS #1
    i = 1
    DO WHILE i <= Places
      IF EOF(1) THEN EXIT DO
      INPUT #1, who$(i), points(i)
      i = i + 1
    LOOP
    CLOSE #1
  END IF
END SUB

SUB SaveTable
  OPEN "SCORES.TXT" FOR OUTPUT AS #1
  FOR i = 1 TO Places
    WRITE #1, who$(i), points(i)
  NEXT
  CLOSE #1
END SUB

SUB Add(n$, p)
  FOR i = 1 TO Places
    IF p > points(i) THEN
      FOR j = Places TO i + 1 STEP -1
        who$(j) = who$(j - 1)
        points(j) = points(j - 1)
      NEXT
      who$(i) = n$
      points(i) = p
      EXIT FOR
    END IF
  NEXT
END SUB

SUB ShowTable
  PRINT "Best players"
  FOR i = 1 TO Places
    PRINT i; " "; who$(i); TAB(20); points(i)
  NEXT
END SUB
```

On the first run you see:

<!-- input: p06 -->
```text
Ann
40
```

<!-- output: p06 -->
```text
Best players
 1  ---             0
 2  ---             0
 3  ---             0
Your name? Ann
Your points? 40
Best players
 1  Ann             40
 2  ---             0
 3  ---             0
```

`Add` finds the first place with fewer points, moves the lower places down and puts the new record there.

## Follow along

Run it twice. The second time the table is read from `SCORES.TXT`. Add a player with fewer points than Ann and check the
order. Delete the file to start again.

## Exercises

1. Make the table five places long. **Check:** you only change the constant.
2. Write a small program that asks "Remove all scores?" and deletes the file only after Yes. Use `CONFIRM` and `KILL`.

## Common mistakes

- Forgetting `CLOSE` after writing: the end of the file may be lost.
- `INPUT #` past the end of the file: error 62. Test `EOF` first.

## Solutions

[Solutions for chapter 6](solutions/06-data-and-files.md).

[Previous chapter](05-arrays-and-strings.md) | [Course index](README.md) | [Next chapter](07-graphics.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
