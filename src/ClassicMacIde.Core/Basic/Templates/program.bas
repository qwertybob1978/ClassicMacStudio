' {name}: a RetroBASIC program. F5 builds and runs it; F1 on a word opens the reference.
CLS
PRINT "Hello from {name}!"
PRINT

INPUT "What is your name"; who$
IF who$ = "" THEN who$ = "stranger"
PRINT "Nice to meet you, "; who$; "."

RANDOMIZE TIMER
secret = INT(RND * 100) + 1
tries = 0
PRINT "Guess my number (1 to 100)."
DO
  INPUT "Your guess"; guess
  tries = tries + 1
  IF guess < secret THEN
    PRINT "Higher."
  ELSEIF guess > secret THEN
    PRINT "Lower."
  END IF
LOOP UNTIL guess = secret
PRINT "Right, in"; tries; "tries."
END
