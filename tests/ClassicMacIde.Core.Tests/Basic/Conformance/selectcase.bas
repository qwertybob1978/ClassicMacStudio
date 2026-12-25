' SELECT CASE with values, ranges and comparisons.
OPTION EXPLICIT
DIM i, k$ AS STRING * 4
FOR i = -2 TO 12 STEP 2
  SELECT CASE i
    CASE IS < 0
      PRINT i; "negative"
    CASE 0, 2
      PRINT i; "small"
    CASE 4 TO 8
      PRINT i; "middle"
    CASE Twice(5)
      PRINT i; "ten"
    CASE ELSE
      PRINT i; "large"
  END SELECT
NEXT
k$ = "b"
SELECT CASE k$
  CASE "a"
    PRINT "first"
  CASE "b" TO "d", "x"
    PRINT "range"
END SELECT
SELECT CASE k$
  CASE "z"
    PRINT "never"
END SELECT
DO
  SELECT CASE i
    CASE IS > 0
      i = i - 1
    CASE ELSE
      EXIT DO
  END SELECT
LOOP
PRINT "i"; i

FUNCTION Twice(n)
  PRINT "(twice)"
  Twice = n * 2
END FUNCTION
