# Solutions for chapter 6: Data and files

## Exercise 1

Change `CONST Places = 3` to `CONST Places = 5`.

## Exercise 2

<!-- basic: s06 -->
```basic
IF FILEEXISTS("SCORES.TXT") THEN
  IF CONFIRM("Remove all scores?") THEN
    KILL "SCORES.TXT"
    PRINT "Removed"
  ELSE
    PRINT "Kept"
  END IF
ELSE
  PRINT "There are no scores"
END IF
```

`KILL` on a missing file is error 53, so the program tests `FILEEXISTS` first.

[Back to the chapter](../06-data-and-files.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
