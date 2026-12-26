# 9. Time and sound

## Goal

At the end you can wait for seconds, use the clock and give a beep.

## Words you need

- **Timer**: a count of the seconds since the program started.

## What sound there is

`BEEP` gives one short tone. Tunes and sound effects are not available in RetroBASIC yet. If you need them today, write
that part in C.

`HAS("sound")` tells whether the machine can beep.

## Time

`SLEEP n` waits n seconds or until a key is pressed. `SLEEP` alone waits for a key. `TIMER` gives the seconds since the
start of the program.

## A countdown

<!-- basic: p09 -->
```basic
' A countdown with a beep at the end
INPUT "Seconds (1 to 30)"; seconds
IF seconds < 1 OR seconds > 30 THEN
  PRINT "Please give 1 to 30"
  END
END IF

FOR rest = seconds TO 1 STEP -1
  PRINT rest
  SLEEP 1
NEXT
PRINT "Time is up"
IF HAS("sound") THEN
  FOR i = 1 TO 3
    BEEP
  NEXT
END IF
```

## Follow along

Run it with 5. Press a key while it counts: the wait of that second ends early.

## Exercises

1. Show minutes and seconds in one fixed place on the screen. **Check:** for 90 the first line is 1 min 30 s.
2. Time how long the user needs to type the word `retro`. Use `TIMER` before and after.

## Common mistakes

- Using `SLEEP` for animation: whole seconds are too slow.
- Expecting `TIMER` to be the time of day. It starts at 0 with the program.

## Solutions

[Solutions for chapter 9](solutions/09-time-and-sound.md).

[Previous chapter](08-keyboard.md) | [Course index](README.md) | [Next chapter](10-windows.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
