OPTION BASE 1
DIM a(5) AS INTEGER
DIM grid(1 TO 3, 0 TO 2) AS BYTE
DIM names$(3)
FOR i = 1 TO 5 : a(i) = i * i : NEXT
FOR i = 1 TO 5 : PRINT a(i); : NEXT
PRINT
FOR r = 1 TO 3
  FOR c = 0 TO 2
    grid(r, c) = r * 10 + c
  NEXT
NEXT
PRINT grid(1, 0); grid(3, 2); grid(2, 1)
names$(1) = "ada" : names$(3) = "bob"
PRINT names$(1); "["; names$(2); "]"; names$(3)
SWAP a(1), a(5)
PRINT a(1); a(5)
ERASE a
PRINT a(1); a(3)
DATA 3, apple, "two words", -7
READ n, fruit$, phrase$, m
PRINT n; fruit$; "/"; phrase$; "/"; m
RESTORE
READ n
PRINT n
RESTORE More
READ n, m
PRINT n; m
More:
DATA 100, 200
