# Solutions for chapter 8: The keyboard: a paddle game

## Exercise 1

<!-- basic: s08 -->
```basic
' Catch the ball with the paddle. Keys: left and right arrows, q to stop.
CONST Width = 20, Bottom = 10

RANDOMIZE 4
paddle = 9
ballX = RND(Width) + 1
ballY = 1
caught = 0
lives = 3

CLS
DO
  k$ = INKEY$
  IF k$ = "q" THEN EXIT DO
  LOCATE Bottom, paddle : PRINT "   ";
  IF k$ = CHR$(130) AND paddle > 1 THEN paddle = paddle - 1
  IF k$ = CHR$(131) AND paddle < Width - 2 THEN paddle = paddle + 1
  LOCATE Bottom, paddle : PRINT "===";

  LOCATE ballY, ballX : PRINT " ";
  ballY = ballY + 1
  IF ballY = Bottom THEN
    IF ballX >= paddle AND ballX <= paddle + 2 THEN
      caught = caught + 1
    ELSE
      lives = lives - 1
    END IF
    ballY = 1
    ballX = RND(Width) + 1
  END IF
  LOCATE ballY, ballX : PRINT "o";
  FOR i = 1 TO 3000 : NEXT
LOOP UNTIL lives = 0

LOCATE Bottom + 2, 1
PRINT "Caught"; caught
```

## Exercise 2

There is no single right answer. You can move two columns for each key, or read `INKEY$` several times in one round.
Keyboard repeat of the computer also plays a part.

[Back to the chapter](../08-keyboard.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
