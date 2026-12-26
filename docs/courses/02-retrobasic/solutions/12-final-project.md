# Solutions for chapter 12: Final project

## Exercise 1

<!-- basic: s12 -->
```basic
' Final project: a tiny text adventure with three rooms
OPTION EXPLICIT
CONST Rooms = 4
DIM roomName$(Rooms)
DIM SHARED north(Rooms) AS BYTE
DIM SHARED south(Rooms) AS BYTE
DIM SHARED room, hasKey, finished
DIM i
DIM command$

FOR i = 1 TO Rooms
  READ roomName$(i), north(i), south(i)
NEXT

room = 1
hasKey = 0
finished = 0
PRINT "Find the way out. Commands: north, south, take, open, quit."

DO UNTIL finished
  PRINT
  PRINT "You are in the "; roomName$(room); "."
  IF room = 2 AND NOT hasKey THEN PRINT "A key lies on the floor."
  LINE INPUT "> "; command$
  Obey LCASE$(command$)
LOOP

SUB Obey(word$)
  SELECT CASE word$
    CASE "north"
      Go north(room)
    CASE "south"
      Go south(room)
    CASE "take"
      IF room = 2 AND NOT hasKey THEN
        hasKey = -1
        PRINT "You take the key."
      ELSE
        PRINT "There is nothing to take."
      END IF
    CASE "open"
      IF room = 3 AND hasKey THEN
        PRINT "The door opens. You are free."
        finished = -1
      ELSE
        PRINT "You cannot open anything here."
      END IF
    CASE "quit"
      finished = -1
    CASE ELSE
      PRINT "I do not know that word."
  END SELECT
END SUB

SUB Go(BYVAL target)
  IF target = 0 THEN
    PRINT "You cannot go that way."
  ELSE
    room = target
  END IF
END SUB

DATA "cellar", 2, 0
DATA "kitchen", 3, 1
DATA "hall with a locked door", 4, 2
DATA "garden", 0, 3
```

<!-- input: s12 -->
```text
north
north
north
quit
```

<!-- output: s12 -->
```text
Find the way out. Commands: north, south, take, open, quit.

You are in the cellar.
> north

You are in the kitchen.
A key lies on the floor.
> north

You are in the hall with a locked door.
> north

You are in the garden.
> quit
```

The door is open to the north here although it is called locked. Change the name, or block the way until the player has
used the key: that is a good next step.

[Back to the chapter](../12-final-project.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
