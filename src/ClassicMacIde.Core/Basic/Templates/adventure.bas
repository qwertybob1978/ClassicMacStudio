' {name}: a small text adventure in RetroBASIC.
' Type NORTH, SOUTH, EAST, WEST (or N S E W), LOOK, TAKE, INVENTORY or QUIT.
OPTION EXPLICIT
OPTION STRINGSIZE 32

CONST Rooms = 5
' SHARED variables are visible in the SUBs below.
DIM SHARED title$(Rooms) AS STRING * 24
DIM SHARED exits(Rooms, 3) AS BYTE
DIM SHARED things(Rooms) AS BYTE
DIM SHARED room AS BYTE, hasLamp AS BYTE, hasKey AS BYTE
DIM SHARED command$
DIM i AS BYTE, d AS BYTE

' Rooms: title, then the room north, south, east, west (0 = no exit), then what lies there.
DATA "a dusty hall", 2, 0, 3, 4, 0
DATA "a library", 0, 1, 0, 0, 1
DATA "a kitchen", 0, 0, 0, 1, 2
DATA "a dark cellar", 5, 0, 1, 0, 0
DATA "the treasure room", 0, 4, 0, 0, 0

FOR i = 1 TO Rooms
  READ title$(i)
  FOR d = 0 TO 3
    READ exits(i, d)
  NEXT d
  READ things(i)
NEXT i

room = 1
CLS
PRINT "{name}"
PRINT "Find the treasure."
Look

DO
  PRINT
  LINE INPUT "> "; command$
  command$ = UCASE$(LTRIM$(RTRIM$(command$)))
  Obey
LOOP UNTIL command$ = "QUIT" OR room = Rooms
IF room = Rooms THEN PRINT "You found the treasure. Well done!"
END

SUB Obey
  IF command$ = "N" OR command$ = "NORTH" THEN
    Go 0
  ELSEIF command$ = "S" OR command$ = "SOUTH" THEN
    Go 1
  ELSEIF command$ = "E" OR command$ = "EAST" THEN
    Go 2
  ELSEIF command$ = "W" OR command$ = "WEST" THEN
    Go 3
  ELSEIF command$ = "LOOK" THEN
    Look
  ELSEIF command$ = "TAKE" THEN
    Take
  ELSEIF command$ = "INVENTORY" OR command$ = "I" THEN
    Inventory
  ELSEIF command$ <> "QUIT" THEN
    PRINT "I do not understand that."
  END IF
END SUB

SUB Go(direction)
  DIM target AS BYTE
  target = exits(room, direction)
  IF target = 0 THEN
    PRINT "You cannot go that way."
  ELSEIF target = 4 AND hasKey = 0 THEN
    PRINT "The cellar door is locked."
  ELSE
    room = target
    Look
  END IF
END SUB

SUB Look
  IF room = 4 AND hasLamp = 0 THEN
    PRINT "It is pitch dark. You feel your way."
    EXIT SUB
  END IF
  PRINT "You are in "; title$(room); "."
  IF things(room) = 1 THEN PRINT "There is a lamp here."
  IF things(room) = 2 THEN PRINT "There is a key here."
END SUB

SUB Take
  IF things(room) = 0 THEN
    PRINT "Nothing to take."
    EXIT SUB
  END IF
  IF things(room) = 1 THEN hasLamp = 1
  IF things(room) = 2 THEN hasKey = 1
  things(room) = 0
  PRINT "Taken."
END SUB

SUB Inventory
  IF hasLamp THEN PRINT "a lamp"
  IF hasKey THEN PRINT "a key"
  IF hasLamp = 0 AND hasKey = 0 THEN PRINT "Your hands are empty."
END SUB
