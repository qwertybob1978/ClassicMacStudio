10 n = 0
20 n = n + 1
30 IF n < 4 THEN 20
40 PRINT "n ="; n
50 GOSUB Twice : GOSUB Twice
60 ON 2 GOTO 70, 80
70 PRINT "wrong"
80 ON 1 GOSUB Twice, Never
90 ON 9 GOTO 70
100 PRINT "done"
110 END
Twice:
  PRINT "sub"; n
  n = n * 2
  RETURN
Never:
  PRINT "never"
  RETURN
