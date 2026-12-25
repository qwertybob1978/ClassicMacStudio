' Comparisons used as values and chosen by conditions: cc65 has miscompiled chained conditional expressions.
TYPEOFKEY "a" : TYPEOFKEY "b" : TYPEOFKEY "z"
k$ = "b"
PRINT (k$ = "a") + (k$ = "b") * 2 + (k$ = "c") * 3
PRINT (k$ = "a") = (k$ = "c"); (1 = 2) <> (3 > 2)
DIM codes(3) AS BYTE
codes(1) = ASC("x") : codes(2) = ASC("y")
FOR i = 1 TO 3
  PRINT codes(i) = ASC("x"); codes(i) = ASC("y");
NEXT
PRINT
FOR s = -1 TO 1 STEP 2
  FOR i = -s * 2 TO s * 2 STEP s : PRINT i; : NEXT
  PRINT
NEXT
FOR s = -2 TO 2 STEP 4
  FOR i = 32766 TO 32767 STEP s : PRINT i; : NEXT
NEXT
PRINT
PRINT SGN(-9); SGN(0); SGN(9)

SUB TYPEOFKEY(key$)
  IF key$ = "a" THEN
    PRINT "first"
  ELSEIF key$ = "b" THEN
    PRINT "second"
  ELSE
    PRINT "other"
  END IF
END SUB
