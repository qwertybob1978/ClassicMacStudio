#INCLUDE <text.bas>
#INCLUDE <text.bas>
#IF HAS("color") AND NOT PLATFORM("c64")
PRINT "color"
#ELSEIF PLATFORM("c64")
PRINT "c64"
#ELSE
PRINT "plain"
#END IF
PrintCentre 2, 20, "mid"
PRINT "["; PadRight$("ab", 5); "]"
IF HAS("timer") THEN PRINT "timer" ELSE PRINT "no timer"
