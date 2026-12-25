' Text files: PRINT #, WRITE #, INPUT #, LINE INPUT #, EOF, APPEND, KILL.
OPTION EXPLICIT
DIM n, total, line$ AS STRING * 40, who$ AS STRING * 12
OPEN "rbtest.txt" FOR OUTPUT AS #1
PRINT #1, "first line"
PRINT #1, "n ="; 5
WRITE #1, "Ann", 42
WRITE #1, "Bo, Jr", -7
CLOSE #1
OPEN "rbtest.txt" FOR APPEND AS #2
PRINT #2, "last"
CLOSE
PRINT FILEEXISTS("rbtest.txt"); FILEEXISTS("nothing.txt")
OPEN "rbtest.txt" FOR INPUT AS #1
LINE INPUT #1, line$
PRINT line$
LINE INPUT #1, line$
PRINT line$
INPUT #1, who$, n
PRINT who$; n
INPUT #1, who$, n
PRINT who$; n
DO WHILE NOT EOF(1)
  LINE INPUT #1, line$
  PRINT line$
LOOP
CLOSE #1
KILL "rbtest.txt"
PRINT FILEEXISTS("rbtest.txt")
