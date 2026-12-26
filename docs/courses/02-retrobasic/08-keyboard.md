# 8. The keyboard: a paddle game

## Goal

At the end you can read keys without waiting and have made a paddle game.

## Words you need

- **Game loop**: a loop that reads input, changes the game and shows the result, many times each second.

## Keys without waiting

`INPUT` waits for Enter. `INKEY$` returns at once: the key that was pressed, or an empty string. The arrow keys are
`CHR$(130)` (left) and `CHR$(131)` (right), `CHR$(128)` (up) and `CHR$(129)` (down).

Joystick and mouse input are not available in this release of RetroBASIC.

## Catch the ball

<!-- basic: p08 -->
```basic
' Catch the ball with the paddle. Keys: left and right arrows, q to stop.
CONST Width = 20, Bottom = 10

RANDOMIZE 4
paddle = 9
ballX = RND(Width) + 1
ballY = 1
caught = 0
missed = 0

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
      missed = missed + 1
    END IF
    ballY = 1
    ballX = RND(Width) + 1
  END IF
  LOCATE ballY, ballX : PRINT "o";
  FOR i = 1 TO 3000 : NEXT
LOOP UNTIL caught + missed = 5

LOCATE Bottom + 2, 1
PRINT "Caught"; caught; " missed"; missed
```

Each round of the loop: read a key, move the paddle, move the ball down, check whether it reached the bottom, draw.
The two loops with `FOR i` set the speed.

## Follow along

Run it in the IDE. Change the delay `3000` until the speed feels right. Then add a score line above the board.

## Exercises

1. Give the player three lives: each missed ball takes one. The game ends at 0. **Check:** miss three balls.
2. The paddle moves only one column each step. Make a key held down feel faster. Describe what you tried.

## Common mistakes

- Not erasing the old paddle.
- Comparing `k$` with `"Q"` only: the user may type `q`. Use `LCASE$(k$)`.

## Solutions

[Solutions for chapter 8](solutions/08-keyboard.md).

[Previous chapter](07-graphics.md) | [Course index](README.md) | [Next chapter](09-time-and-sound.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
