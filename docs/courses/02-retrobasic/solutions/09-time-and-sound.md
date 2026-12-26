# Solutions for chapter 9: Time and sound

## Exercise 1

<!-- basic: s09 -->
```basic
INPUT "Seconds (1 to 600)"; seconds
FOR rest = seconds TO 1 STEP -1
  LOCATE 3, 1
  PRINT rest \ 60; "min"; rest MOD 60; "s   "
  SLEEP 1
NEXT
PRINT "Time is up"
```

## Exercise 2

```basic
start = TIMER
INPUT "Type retro"; word$
IF word$ = "retro" THEN PRINT "Seconds:"; TIMER - start
```

[Back to the chapter](../09-time-and-sound.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
