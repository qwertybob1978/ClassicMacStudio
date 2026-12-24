DECLARE SUB Show(text$)
total = 0
DIM SHARED counter AS INTEGER
Show "first"
CALL Show("second")
x = 5
Double x
PRINT x
Double BYVAL_TEST(x)
PRINT x
y = 3
Keep y
PRINT y; Fact(5); Sum(2, 3); Greet$("you")
Tick : Tick : Tick
PRINT counter

SUB Show(text$)
  PRINT text$
END SUB

SUB Double(n)
  n = n * 2
END SUB

FUNCTION BYVAL_TEST(n)
  BYVAL_TEST = n
END FUNCTION

SUB Keep(BYVAL n)
  n = 100
END SUB

FUNCTION Fact(n)
  IF n <= 1 THEN
    Fact = 1
  ELSE
    Fact = n * Fact(n - 1)
  END IF
END FUNCTION

FUNCTION Sum(a, b) AS INTEGER
  Sum = a + b
END FUNCTION

FUNCTION Greet$(who$)
  Greet$ = "hello " + who$
END FUNCTION

SUB Tick
  STATIC n
  n = n + 1
  counter = n
END SUB
