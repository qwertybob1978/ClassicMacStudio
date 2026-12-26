' {name}: hi-res graphics with a text panel below (Commodore 64, C64 Ultimate, C128 in 40 columns).
' SCREEN 1 is 320 x 200 pixels, SCREEN 2 is 160 x 200 in more colours; SPLIT gives the lower rows to PRINT.
OPTION EXPLICIT
DIM i, name$

SCREEN 1, 1
FOR i = 0 TO 4
  CIRCLE (60, 64), 12 + i * 10, 15
NEXT i
LINE (130, 16)-(310, 112), 14, B
LINE (148, 32)-(292, 96), 4, BF
LINE (0, 0)-(119, 128), 15
LINE (0, 128)-(119, 0), 15
DRAWTEXT 2, 24, "Hi-res picture", 15

SPLIT 17
COLOR 14, 0
CLS 2
PRINT "PRINT and INPUT use the panel."
INPUT "Your name"; name$
PRINT "Hello "; name$; "!"
PRINT "A key shows the whole picture."
SLEEP

SPLIT 0
SLEEP
SCREEN 0
PRINT "Back on the text screen."
