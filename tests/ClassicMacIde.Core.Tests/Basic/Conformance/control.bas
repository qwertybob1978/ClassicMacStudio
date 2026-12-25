FOR i = 1 TO 5
  PRINT i;
NEXT i
PRINT
FOR i = 10 TO 1 STEP -3 : PRINT i; : NEXT
PRINT
FOR i = 1 TO 0 : PRINT "never" : NEXT
limit = 3
FOR i = 1 TO limit
  limit = 10
  FOR j = 1 TO 10
    IF j > i THEN EXIT FOR
    PRINT j;
  NEXT j
NEXT i
PRINT
n = 0
WHILE n < 3
  n = n + 1
WEND
PRINT n
DO
  n = n - 1
  IF n = 1 THEN CONTINUE DO
  PRINT "n="; n
LOOP WHILE n > 0
DO UNTIL n >= 2
  n = n + 1
LOOP
PRINT n
FOR k = 1 TO 4
  IF k = 1 THEN
    PRINT "one"
  ELSEIF k = 2 THEN
    PRINT "two"
  ELSEIF k = 3 THEN
    PRINT "three"
  ELSE
    PRINT "many"
  END IF
NEXT
IF n = 2 THEN PRINT "yes" : PRINT "also" ELSE PRINT "no"
FOR i = 32766 TO 32767
  PRINT i;
NEXT
PRINT
