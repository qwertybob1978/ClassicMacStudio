' Text helpers shipped with ClassicStudio: #INCLUDE <text.bas>
' Built using ClassicStudio; licensed like the RetroBASIC runtime (GPLv3 with the linking exception).

' Writes a text in the middle of a row (from 1) of a screen with this many columns.
SUB PrintCentre(row AS INTEGER, columns AS INTEGER, message$)
  LOCATE row, MAX(1, (columns - LEN(message$)) \ 2 + 1)
  PRINT message$;
END SUB

' A text padded with spaces to a width, for columns of a table.
FUNCTION PadRight$(message$, width AS INTEGER) AS STRING * 80
  IF LEN(message$) >= width THEN
    PadRight$ = LEFT$(message$, width)
  ELSE
    PadRight$ = message$ + SPACE$(width - LEN(message$))
  END IF
END FUNCTION
