# 7. Drawing and moving shapes

## Goal

At the end you can draw on the text screen and move a shape.

## Words you need

- **Character graphics**: drawing with letters and signs on the text screen.
- **Animation**: showing a picture, erasing it and drawing it a little further on.

## The text screen

`LOCATE row, column` moves the cursor; rows and columns start at 1. `PRINT` with a `;` at the end stays on the line.
`STRING$(n, c)` gives `n` copies of a character. `COLOR` sets colours on a colour screen (the Hercules screen is one
colour).

## A frame and a moving star

<!-- basic: p07 -->
```basic
' Character graphics: a frame and a moving star
CONST Width = 30, Height = 8

CLS
Frame
x = 2
direction = 1
FOR move = 1 TO 40
  LOCATE 4, x
  PRINT " ";
  x = x + direction
  IF x = Width - 1 OR x = 2 THEN direction = -direction
  LOCATE 4, x
  PRINT "*";
  Pause
NEXT
LOCATE Height + 1, 1
PRINT "Done"

SUB Frame
  LOCATE 1, 1
  PRINT "+"; STRING$(Width - 2, "-"); "+";
  FOR row = 2 TO Height - 1
    LOCATE row, 1
    PRINT "|";
    LOCATE row, Width
    PRINT "|";
  NEXT
  LOCATE Height, 1
  PRINT "+"; STRING$(Width - 2, "-"); "+";
END SUB

SUB Pause
  FOR i = 1 TO 2000
  NEXT
END SUB
```

The program erases the old star by printing a space, changes the position and prints the star again. When the star meets
the frame, `direction` changes sign. The subroutine `Pause` wastes a little time; a faster computer makes it quicker.

## Bitmap graphics (Commodore only)

On the Commodore 64 and 128, RetroBASIC can draw points, lines and circles. It needs a project for that machine and the
VICE emulator. On DOS the same program says that there is none:

<!-- basic: g07 c64 -->
```basic
' Commodore 64 and 128 only: bitmap graphics
#IF HAS("graphics")
  SCREEN 1
  LINE (10, 10)-(100, 60), 14, B
  CIRCLE (200, 100), 40, 7
  DRAWTEXT 2, 3, "Shapes", 15
  SLEEP
  SCREEN 0
#ELSE
  PRINT "This machine has no bitmap graphics."
#END IF
```

`HAS("graphics")` is -1 (true) only where these statements work.

## Exercises

1. Make the star move up and down as well, bouncing from all four sides. **Check:** it never overwrites the frame.
2. Draw a chess board of 8 by 8 squares with two characters.

## Common mistakes

- Printing in the last column of the last row can scroll the screen.
- Forgetting to erase the old position: the shape leaves a trail.

## Solutions

[Solutions for chapter 7](solutions/07-graphics.md).

[Previous chapter](06-data-and-files.md) | [Course index](README.md) | [Next chapter](08-keyboard.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
