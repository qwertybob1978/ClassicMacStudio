# 12. Final project

## Goal

At the end you have a small adventure game of your own design.

## Words you need

- **Command**: a word that the player types to act.
- **State**: the values that describe the game at one moment: the room, the key, the end.

## Plan before you type

Write down the rooms, the exits, the things and the way to win. Draw the rooms as boxes with arrows.

## The example

<!-- basic: p12 -->
```basic
' Final project: a tiny text adventure with three rooms
OPTION EXPLICIT
CONST Rooms = 3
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
DATA "hall with a locked door", 0, 2
```

<!-- input: p12 -->
```text
north
take
north
open
```

<!-- output: p12 -->
```text
Find the way out. Commands: north, south, take, open, quit.

You are in the cellar.
> north

You are in the kitchen.
A key lies on the floor.
> take
You take the key.

You are in the kitchen.
> north

You are in the hall with a locked door.
> open
The door opens. You are free.
```

The rooms are data: `DATA` gives each room a name, the room to the north and the room to the south (0 means none). The
state is shared by all subroutines.

## Your project

1. Make it yours: your own story, at least five rooms and two things.
2. Add `east` and `west`.
3. Save the game in a file, and load it at the start.
4. Ask another person to play it without help. Write down where they got stuck, and improve the game.

## Exercises

1. Add a fourth room, a garden, to the north of the hall. **Check:** you can walk there and back.
2. Finish your own adventure. **Check:** someone else can finish it.

## Common mistakes

- Exits that lead to a room that does not exist.
- Commands with capital letters: `LCASE$` solves that.

## Solutions

[Solutions for chapter 12](solutions/12-final-project.md).

[Previous chapter](11-generated-c.md) | [Course index](README.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
