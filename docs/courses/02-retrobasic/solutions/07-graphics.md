# Solutions for chapter 7: Drawing and moving shapes

## Exercise 1

<!-- basic: s07 -->
```basic
CONST Width = 30, Height = 8
CLS
x = 1 : y = 1
dx = 1 : dy = 1
FOR move = 1 TO 60
  LOCATE y, x : PRINT " ";
  x = x + dx
  y = y + dy
  IF x = Width OR x = 1 THEN dx = -dx
  IF y = Height OR y = 1 THEN dy = -dy
  LOCATE y, x : PRINT "*";
  FOR i = 1 TO 2000 : NEXT
NEXT
LOCATE Height + 1, 1
```

This version has no frame. To keep it inside the frame of the chapter, bounce at 2 and `Width - 1`, `Height - 1`.

## Exercise 2

```basic
FOR row = 0 TO 7
  FOR column = 0 TO 7
    IF (row + column) MOD 2 = 0 THEN PRINT "##"; ELSE PRINT "  ";
  NEXT
  PRINT
NEXT
```

[Back to the chapter](../07-graphics.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
