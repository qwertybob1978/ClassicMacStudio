name$ = "Retro" + "BASIC"
PRINT name$; LEN(name$)
PRINT LEFT$(name$, 5); "|"; RIGHT$(name$, 5); "|"; MID$(name$, 3, 4); "|"; MID$(name$, 8)
PRINT UCASE$(name$); " "; LCASE$(name$)
PRINT "["; LTRIM$("  x  "); "]["; RTRIM$("  x  "); "]"
PRINT "["; SPACE$(3); "]"; STRING$(4, "*"); CHR$(65); ASC("A")
PRINT STR$(5); STR$(-5); VAL(" 123abc"); VAL("&H1F"); VAL("x"); HEX$(255)
PRINT INSTR(name$, "BAS"); INSTR(3, name$, "R"); INSTR(name$, "zz")
MID$(name$, 1, 2) = "re"
PRINT name$
name$ = name$ + name$
PRINT name$
DIM short AS STRING * 4
short = "abcd"
PRINT short; "apple" < "banana"; "a" = "a"; "ab" > "a"
a$ = "x" : b$ = "y"
SWAP a$, b$
PRINT a$; b$
