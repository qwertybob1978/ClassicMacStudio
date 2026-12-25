# RetroBASIC reference

RetroBASIC is the BASIC of ClassicStudio. A BASIC project is translated to C and built with the compiler of the target
machine; you never see the C. This reference has one entry for every keyword, function and directive. In the editor,
press F1 on a word to open its entry. The examples are compiled and run by the automated tests.

Where RetroBASIC differs from GW-BASIC or QuickBASIC: variables without a suffix are INTEGER, there are no
floating point numbers yet, strings have a fixed capacity, and lines run in the order written.

## Errors while a program runs

The program stops with `Error N in line L (file)`: 3 RETURN without GOSUB, 4 out of DATA, 5 illegal function call,
6 overflow (a READ value too large for a BYTE), 7 out of memory (too many GOSUBs or recursion), 9 subscript out of
range, 11 division by zero, 13 type mismatch, 15 string too long.

## Not available yet

Graphics, sprites, sound and music statements, joystick and mouse, windows and forms, files, floating point, LONG,
TYPE, SELECT CASE, ON ERROR, PEEK, POKE, ports and platform libraries are planned for later releases. Using one of
their words gives a message that says so.

## Program text

### REM

A comment. An apostrophe does the same.

**Syntax**

```text
REM text
' text
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Notes:** A comment may follow a statement. A line that ends in ` _` continues on the next one.

**Example**

```basic
REM The whole line is a comment
PRINT "ok"   ' and so is this
```

**Related:** DATA

### LET

Stores a value in a variable. The word LET may be left out.

**Syntax**

```text
[LET] variable = expression
```

**Arguments:** `variable`: a variable or array element. `expression`: a value of the same kind (number or string).

**Returns:** Nothing.

**Machines:** All.

**Notes:** Without `OPTION EXPLICIT` a variable exists from its first use. A name ending in `$` is a string, any other name an INTEGER.

**Example**

```basic
LET a = 2
b = a * 21
name$ = "Ann"
PRINT b; name$
```

**Related:** DIM, CONST, SWAP

## Declarations and types

### DIM, AS, SHARED

Declares variables and arrays.

**Syntax**

```text
DIM [SHARED] name[(bounds)] [AS type] [, ...]
```

**Arguments:** `bounds`: `upper` or `lower TO upper`, up to three dimensions, separated by commas. `type`: INTEGER, BYTE or STRING [* n].

`SHARED` makes a variable of the main program visible in every SUB and FUNCTION.

**Returns:** Nothing.

**Machines:** All.

**Notes:** Bounds are constants. Without a lower bound an array starts at 0 (see `OPTION BASE`). Array indexes are checked while the program runs (error 9).

**Example**

```basic
DIM SHARED score
DIM board(1 TO 8, 1 TO 8) AS BYTE
DIM names$(3) AS STRING * 12
board(1, 1) = 5
names$(0) = "Ann"
PRINT board(1, 1); names$(0)
```

**Related:** ERASE, OPTION, CONST

### STATIC

A variable of a SUB or FUNCTION that keeps its value between calls.

**Syntax**

```text
STATIC name [AS type] [, ...]
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Notes:** Other local variables start empty on every call.

**Example**

```basic
Count : Count : Count
SUB Count
  STATIC n
  n = n + 1
  PRINT n
END SUB
```

**Related:** SUB, DIM

### INTEGER

The default type: a whole number from -32768 to 32767.

**Syntax**

```text
DIM name AS INTEGER
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Notes:** Arithmetic wraps around past the ends of the range on every machine; there is no overflow error.

**Example**

```basic
DIM n AS INTEGER
n = 32767
n = n + 1
PRINT n
```

**Related:** BYTE, DEFINT

### BYTE

A small whole number from 0 to 255, for large tables.

**Syntax**

```text
DIM name AS BYTE
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Notes:** A value outside the range keeps its low 8 bits.

**Example**

```basic
DIM lives AS BYTE
lives = 3
PRINT lives
```

**Related:** INTEGER, DEFBYT

### STRING

Text of up to a fixed number of characters.

**Syntax**

```text
DIM name AS STRING [* n]
```

**Arguments:** `n`: the capacity, 1 to 255. Without it the capacity is `OPTION STRINGSIZE` (80).

**Returns:** Nothing.

**Machines:** All.

**Notes:** Nothing is cut silently: a longer value stops the program with error 15.

**Example**

```basic
DIM code AS STRING * 4
code = "AB12"
PRINT code; LEN(code)
```

**Related:** OPTION, LEN

### CONST

A named value fixed when the program is built.

**Syntax**

```text
CONST name = expression [, ...]
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Example**

```basic
CONST Width = 40, Half = Width \ 2
PRINT Half
```

**Related:** DIM

### DEFINT, DEFBYT, DEFSTR

Sets the type of variables without a suffix by their first letter.

**Syntax**

```text
DEFINT a-z
DEFBYT letters
DEFSTR letters
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Example**

```basic
DEFSTR n
name = "Ann"
PRINT name
```

**Related:** DIM, OPTION

### OPTION

Settings of the whole program.

**Syntax**

```text
OPTION BASE 0|1
OPTION EXPLICIT
OPTION STRINGSIZE n
OPTION GOSUBDEPTH n
OPTION CHECKS ON|OFF
OPTION ACCEPT "colors"
```

**Arguments:** `BASE`: the lower bound of arrays. `EXPLICIT`: every variable must be declared. `STRINGSIZE`: the capacity of strings. `GOSUBDEPTH`: how many GOSUBs may be open (16). `CHECKS OFF`: no array index checks. `ACCEPT "colors"`: no warning for COLOR on a one-colour machine.

**Returns:** Nothing.

**Machines:** All.

**Example**

```basic
OPTION BASE 1
OPTION EXPLICIT
DIM a(3) AS INTEGER
a(1) = 1
PRINT a(1)
```

**Related:** DIM

### SWAP

Exchanges two variables of the same kind.

**Syntax**

```text
SWAP a, b
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Example**

```basic
a = 1 : b = 2
SWAP a, b
PRINT a; b
```

**Related:** LET

### ERASE

Sets every element of an array to 0 or the empty string.

**Syntax**

```text
ERASE array [, ...]
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Example**

```basic
DIM a(3)
a(1) = 5
ERASE a
PRINT a(1)
```

**Related:** DIM

## Decisions and loops

### IF, THEN, ELSE, ELSEIF, END IF

Runs statements when a condition holds.

**Syntax**

```text
IF condition THEN statements [ELSE statements]

IF condition THEN
  statements
[ELSEIF condition THEN
  statements]
[ELSE
  statements]
END IF
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Notes:** A condition is true when it is not 0. Comparisons give -1 (true) or 0.

**Example**

```basic
n = 2
IF n = 1 THEN PRINT "one" ELSE PRINT "other"
IF n > 1 THEN
  PRINT "big"
ELSEIF n < 0 THEN
  PRINT "negative"
END IF
```

**Related:** #IF

### FOR, TO, STEP, NEXT

Repeats with a counter.

**Syntax**

```text
FOR counter = from TO to [STEP step]
  statements
NEXT [counter]
```

**Arguments:** The bounds and the step are read once, before the first round.

**Returns:** Nothing.

**Machines:** All.

**Notes:** The loop body does not run when `from` is already past `to`. The counter never wraps at the end of its range. A BYTE counter counts upward only.

**Example**

```basic
FOR i = 10 TO 2 STEP -2 : PRINT i; : NEXT i
PRINT
```

**Related:** EXIT, CONTINUE, WHILE, DO

### WHILE, WEND

Repeats while a condition holds.

**Syntax**

```text
WHILE condition
  statements
WEND
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Example**

```basic
n = 0
WHILE n < 3
  n = n + 1
WEND
PRINT n
```

**Related:** DO

### DO, LOOP, UNTIL

Repeats, testing at the start or at the end.

**Syntax**

```text
DO [WHILE|UNTIL condition]
  statements
LOOP [WHILE|UNTIL condition]
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Example**

```basic
n = 0
DO
  n = n + 1
LOOP UNTIL n = 3
PRINT n
```

**Related:** WHILE, EXIT

### EXIT

Leaves a loop, SUB or FUNCTION.

**Syntax**

```text
EXIT FOR | DO | WHILE | SUB | FUNCTION
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Example**

```basic
FOR i = 1 TO 10
  IF i = 4 THEN EXIT FOR
NEXT
PRINT i
```

**Related:** CONTINUE

### CONTINUE

Starts the next round of a loop.

**Syntax**

```text
CONTINUE FOR | DO | WHILE
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Example**

```basic
FOR i = 1 TO 4
  IF i = 2 THEN CONTINUE FOR
  PRINT i;
NEXT
PRINT
```

**Related:** EXIT

### END

Ends the program.

**Syntax**

```text
END
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Notes:** `END IF`, `END SUB` and `END FUNCTION` close blocks.

**Example**

```basic
PRINT "bye"
END
```

**Related:** STOP

### STOP

Ends the program and names the line.

**Syntax**

```text
STOP
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Example**

```basic
PRINT "check"
STOP
```

**Related:** END

## Jumps and subroutines

### GOTO

Continues at a label or line number.

**Syntax**

```text
GOTO label
```

**Arguments:** `label`: a line number at the start of a line, or `name:`.

**Returns:** Nothing.

**Machines:** All.

**Notes:** A jump may leave blocks but not enter one. Lines run in the order written; line numbers do not sort them.

**Example**

```basic
10 n = n + 1
20 IF n < 3 THEN GOTO 10
PRINT n
```

**Related:** GOSUB, ON

### GOSUB, RETURN

Calls the lines at a label and comes back.

**Syntax**

```text
GOSUB label
...
label:
  statements
  RETURN [label]
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Notes:** More than `OPTION GOSUBDEPTH` open calls stop with error 7.

**Example**

```basic
GOSUB Hello
END
Hello:
  PRINT "hello"
  RETURN
```

**Related:** SUB, ON

### ON

Jumps to the n-th label of a list.

**Syntax**

```text
ON n GOTO label, label, ...
ON n GOSUB label, label, ...
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Notes:** When `n` is below 1 or past the list, execution goes on with the next statement.

**Example**

```basic
ON 2 GOTO A, B
A:
PRINT "a"
B:
PRINT "b"
```

**Related:** GOTO, GOSUB

### SUB, BYVAL

A procedure with its own variables.

**Syntax**

```text
SUB name [(parameter [AS type], ...)]
  statements
END SUB
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Notes:** Arguments are passed by reference: the procedure can change the caller's variable. `BYVAL` passes a copy. Array parameters are not supported yet. Recursion is limited (error 7).

**Example**

```basic
x = 2
Double x
PRINT x
SUB Double(n)
  n = n * 2
END SUB
```

**Related:** FUNCTION, CALL, DECLARE

### FUNCTION

A procedure that returns a value.

**Syntax**

```text
FUNCTION name[$] [(parameters)] [AS type]
  statements
  name = result
END FUNCTION
```

**Arguments:** None.

**Returns:** The value assigned to the function's name.

**Machines:** All.

**Example**

```basic
PRINT Square(4)
FUNCTION Square(n)
  Square = n * n
END FUNCTION
```

**Related:** SUB

### CALL

Calls a SUB. The word may be left out.

**Syntax**

```text
CALL name(arguments)
name arguments
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Example**

```basic
CALL Hi("you")
Hi "me"
SUB Hi(who$)
  PRINT "hi "; who$
END SUB
```

**Related:** SUB

### DECLARE

Announces a SUB or FUNCTION, as older BASICs require. It may be left out.

**Syntax**

```text
DECLARE SUB name (parameters)
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Example**

```basic
DECLARE SUB Hi()
Hi
SUB Hi
  PRINT "hi"
END SUB
```

**Related:** SUB

## Data in the program

### DATA

Constants the program reads in order.

**Syntax**

```text
DATA item, item, ...
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Notes:** Text may be quoted; a quoted item may contain commas.

**Example**

```basic
READ n, word$
PRINT n; word$
DATA 3, apple
```

**Related:** READ, RESTORE

### READ

Takes the next DATA items.

**Syntax**

```text
READ variable [, ...]
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Notes:** Error 4 when no items are left, error 13 when an item is not a number.

**Example**

```basic
FOR i = 1 TO 3 : READ n : PRINT n; : NEXT
PRINT
DATA 1, 2, 3
```

**Related:** DATA, RESTORE

### RESTORE

Makes READ start again.

**Syntax**

```text
RESTORE [label]
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Example**

```basic
READ a
RESTORE
READ b
PRINT a; b
DATA 7
```

**Related:** READ

## Screen and keyboard

### PRINT

Writes text and numbers.

**Syntax**

```text
PRINT [item [; | ,] ...]
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Notes:** `;` writes the next item directly after, `,` moves to the next zone of 14 columns. A number has a space or minus sign in front and a space behind. Without a separator at the end a new line starts.

**Example**

```basic
PRINT "a", "b"
PRINT "n ="; 5
PRINT "same ";
PRINT "line"
```

**Related:** TAB, SPC, LOCATE

### TAB

In PRINT: moves to a column (from 1).

**Syntax**

```text
PRINT TAB(column); item
```

**Arguments:** `column`: 1 to the screen width.

**Returns:** Nothing.

**Machines:** All.

**Example**

```basic
PRINT "a"; TAB(10); "b"
```

**Related:** SPC

### SPC

In PRINT: writes spaces.

**Syntax**

```text
PRINT SPC(n); item
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Example**

```basic
PRINT "a"; SPC(3); "b"
```

**Related:** TAB

### CLS

Clears the screen.

**Syntax**

```text
CLS
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Notes:** On a plain output stream (tests) it writes `<cls>`.

**Example**

```basic
CLS
```

**Related:** LOCATE

### LOCATE

Moves the cursor.

**Syntax**

```text
LOCATE [row] [, column]
```

**Arguments:** Rows and columns count from 1; a missing value stays.

**Returns:** Nothing.

**Machines:** All.

**Example**

```basic
CLS
LOCATE 3, 5
PRINT "here"
```

**Related:** CSRLIN, POS

### COLOR

Sets the text and background colour.

**Syntax**

```text
COLOR [foreground] [, background]
```

**Arguments:** The sixteen CGA colours: 0 black, 1 blue, 2 green, 3 cyan, 4 red, 5 magenta, 6 brown, 7 grey, 8 to 15 bright.

**Returns:** Nothing.

**Machines:** Colour on the Commodore 64, VIC-20, Plus/4, ZX Spectrum and MS-DOS; ignored elsewhere.

**Notes:** A one-colour machine gives a warning; `OPTION ACCEPT "colors"` silences it.

**Example**

```basic
COLOR 14, 1
PRINT "yellow on blue"
```

**Related:** CLS, HAS

### BEEP

A short tone.

**Syntax**

```text
BEEP
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** Silent on the VIC-20, Plus/4, C16, PET and Oric.

**Example**

```basic
BEEP
```

**Related:** HAS

### INPUT

Reads values typed by the user.

**Syntax**

```text
INPUT ["prompt" ;|,] variable [, ...]
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Notes:** `;` after the prompt adds `? `. Several values are typed with commas between them; a wrong entry asks again (`?Redo from start`).

**Example**

```basic
INPUT "Two numbers"; a, b
PRINT a + b
```

**Related:** LINE INPUT, INKEY$

### LINE INPUT, LINE

Reads a whole line into a string.

**Syntax**

```text
LINE INPUT ["prompt" ;] variable$
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Example**

```basic
LINE INPUT "> "; command$
PRINT command$
```

**Related:** INPUT

### INKEY$

The key pressed, without waiting.

**Syntax**

```text
INKEY$
```

**Arguments:** None.

**Returns:** One character, or an empty string. Arrow keys are CHR$(128) up, CHR$(129) down, CHR$(130) left, CHR$(131) right.

**Machines:** All.

**Example**

```basic
k$ = INKEY$
IF k$ = "q" THEN END
PRINT "go"
```

**Related:** INPUT$, SLEEP

### INPUT$

Waits for a number of keys.

**Syntax**

```text
INPUT$(n)
```

**Arguments:** None.

**Returns:** A string of n characters, not echoed.

**Machines:** All.

**Example**

```basic
k$ = INPUT$(1)
PRINT k$
```

**Related:** INKEY$

### SLEEP

Waits for seconds or a key.

**Syntax**

```text
SLEEP [seconds]
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** Without a clock (Apple II, CP/M, BBC Micro) only `SLEEP` without a number is allowed.

**Example**

```basic
PRINT "press a key"
SLEEP
```

**Related:** TIMER

### CSRLIN

The row of the cursor.

**Syntax**

```text
CSRLIN
```

**Arguments:** None.

**Returns:** The row, from 1.

**Machines:** All.

**Example**

```basic
CLS
PRINT CSRLIN
```

**Related:** POS, LOCATE

### POS

The column of the cursor.

**Syntax**

```text
POS(0)
```

**Arguments:** None.

**Returns:** The column, from 1.

**Machines:** All.

**Example**

```basic
PRINT "ab"; POS(0)
```

**Related:** CSRLIN

## Numbers

### ABS

The value without its sign.

**Syntax**

```text
ABS(n)
```

**Arguments:** None.

**Returns:** An INTEGER.

**Machines:** All.

**Example**

```basic
PRINT ABS(-4)
```

**Related:** SGN

### SGN

The sign of a number.

**Syntax**

```text
SGN(n)
```

**Arguments:** None.

**Returns:** -1, 0 or 1.

**Machines:** All.

**Example**

```basic
PRINT SGN(-9); SGN(0); SGN(9)
```

**Related:** ABS

### INT, FIX, CINT

The whole part of a number.

**Syntax**

```text
INT(n)
FIX(n)
CINT(n)
```

**Arguments:** None.

**Returns:** An INTEGER. All numbers are whole, so only `INT(RND * n)` changes anything.

**Machines:** All.

**Example**

```basic
PRINT INT(7); FIX(-3); CINT(5)
```

**Related:** RND

### MIN

The smaller of two values.

**Syntax**

```text
MIN(a, b)
```

**Arguments:** None.

**Returns:** An INTEGER.

**Machines:** All.

**Example**

```basic
PRINT MIN(3, 9)
```

**Related:** MAX

### MAX

The larger of two values.

**Syntax**

```text
MAX(a, b)
```

**Arguments:** None.

**Returns:** An INTEGER.

**Machines:** All.

**Example**

```basic
PRINT MAX(3, 9)
```

**Related:** MIN

### SQR

The square root.

**Syntax**

```text
SQR(n)
```

**Arguments:** None.

**Returns:** The whole part of the root.

**Machines:** All.

**Notes:** Error 5 for a negative number.

**Example**

```basic
PRINT SQR(1000)
```

### RND

Random numbers.

**Syntax**

```text
RND(n)
INT(RND * n)
```

**Arguments:** None.

**Returns:** A number from 0 to n - 1.

**Machines:** All.

**Notes:** The sequence is the same on every machine for the same seed.

**Example**

```basic
RANDOMIZE 7
PRINT RND(6) + 1; INT(RND * 100)
```

**Related:** RANDOMIZE

### RANDOMIZE

Seeds the random numbers.

**Syntax**

```text
RANDOMIZE seed
RANDOMIZE TIMER
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Notes:** `RANDOMIZE TIMER` works on every machine, also one without a clock: it uses the time until a key is pressed.

**Example**

```basic
RANDOMIZE TIMER
PRINT RND(10) >= 0
```

**Related:** RND

### TIMER

Seconds since the program started.

**Syntax**

```text
TIMER
```

**Arguments:** None.

**Returns:** An INTEGER.

**Machines:** Not on the Apple II, CP/M and BBC Micro, which have no clock.

**Notes:** Unlike other BASICs it does not count from midnight.

**Example**

```basic
t = TIMER
PRINT t >= 0
```

**Related:** SLEEP, RANDOMIZE

## Operators

### MOD

The remainder of a division.

**Syntax**

```text
a MOD b
```

**Arguments:** None.

**Returns:** An INTEGER with the sign of a.

**Machines:** All.

**Notes:** `/` and `\` both divide whole numbers. Division by zero is error 11.

**Example**

```basic
PRINT 17 MOD 5; 17 \ 5
```

### AND

Both conditions; on numbers, the bits in both.

**Syntax**

```text
a AND b
```

**Arguments:** None.

**Returns:** A number.

**Machines:** All.

**Example**

```basic
PRINT 12 AND 10
```

**Related:** OR, XOR, NOT

### OR

Either condition; on numbers, the bits in either.

**Syntax**

```text
a OR b
```

**Arguments:** None.

**Returns:** A number.

**Machines:** All.

**Example**

```basic
PRINT 12 OR 10
```

**Related:** AND

### XOR

The bits in one but not both.

**Syntax**

```text
a XOR b
```

**Arguments:** None.

**Returns:** A number.

**Machines:** All.

**Example**

```basic
PRINT 12 XOR 10
```

**Related:** OR

### NOT

Turns all bits, so true (-1) becomes false (0).

**Syntax**

```text
NOT a
```

**Arguments:** None.

**Returns:** A number.

**Machines:** All.

**Example**

```basic
PRINT NOT 0
```

**Related:** AND

### SHL

Shifts bits to the left.

**Syntax**

```text
a SHL n
```

**Arguments:** None.

**Returns:** An INTEGER.

**Machines:** All.

**Example**

```basic
PRINT 1 SHL 4
```

**Related:** SHR

### SHR

Shifts bits to the right, filling with 0.

**Syntax**

```text
a SHR n
```

**Arguments:** None.

**Returns:** An INTEGER.

**Machines:** All.

**Example**

```basic
PRINT 256 SHR 4
```

**Related:** SHL

## Strings

### LEN

The length of a string.

**Syntax**

```text
LEN(s$)
```

**Arguments:** None.

**Returns:** The number of characters.

**Machines:** All.

**Example**

```basic
PRINT LEN("abc")
```

**Related:** STRING

### LEFT$

The start of a string.

**Syntax**

```text
LEFT$(s$, n)
```

**Arguments:** None.

**Returns:** The first n characters.

**Machines:** All.

**Example**

```basic
PRINT LEFT$("RetroBASIC", 5)
```

**Related:** RIGHT$, MID$

### RIGHT$

The end of a string.

**Syntax**

```text
RIGHT$(s$, n)
```

**Arguments:** None.

**Returns:** The last n characters.

**Machines:** All.

**Example**

```basic
PRINT RIGHT$("RetroBASIC", 5)
```

**Related:** LEFT$

### MID$

Part of a string; on the left of `=`, replaces part of it.

**Syntax**

```text
MID$(s$, start [, n])
MID$(variable$, start [, n]) = s$
```

**Arguments:** None.

**Returns:** The characters from position start (from 1).

**Machines:** All.

**Example**

```basic
a$ = "abcdef"
PRINT MID$(a$, 2, 3)
MID$(a$, 1, 2) = "XY"
PRINT a$
```

**Related:** LEFT$, INSTR

### INSTR

Searches a string.

**Syntax**

```text
INSTR([start,] s$, find$)
```

**Arguments:** None.

**Returns:** The position of find$, from 1, or 0.

**Machines:** All.

**Example**

```basic
PRINT INSTR("banana", "na"); INSTR(4, "banana", "na")
```

**Related:** MID$

### UCASE$

In capitals.

**Syntax**

```text
UCASE$(s$)
```

**Arguments:** None.

**Returns:** A string.

**Machines:** All.

**Example**

```basic
PRINT UCASE$("abc")
```

**Related:** LCASE$

### LCASE$

In small letters.

**Syntax**

```text
LCASE$(s$)
```

**Arguments:** None.

**Returns:** A string.

**Machines:** All.

**Example**

```basic
PRINT LCASE$("ABC")
```

**Related:** UCASE$

### LTRIM$

Without leading spaces.

**Syntax**

```text
LTRIM$(s$)
```

**Arguments:** None.

**Returns:** A string.

**Machines:** All.

**Example**

```basic
PRINT LTRIM$("  x")
```

**Related:** RTRIM$

### RTRIM$

Without trailing spaces.

**Syntax**

```text
RTRIM$(s$)
```

**Arguments:** None.

**Returns:** A string.

**Machines:** All.

**Example**

```basic
PRINT RTRIM$("x  ") + "|"
```

**Related:** LTRIM$

### SPACE$

A run of spaces.

**Syntax**

```text
SPACE$(n)
```

**Arguments:** None.

**Returns:** n spaces.

**Machines:** All.

**Example**

```basic
PRINT "[" + SPACE$(3) + "]"
```

**Related:** STRING$

### STRING$

A run of one character.

**Syntax**

```text
STRING$(n, c)
```

**Arguments:** None.

**Returns:** n copies of the character (a string or a code).

**Machines:** All.

**Example**

```basic
PRINT STRING$(5, "-"); STRING$(3, 42)
```

**Related:** SPACE$

### CHR$

The character of a code.

**Syntax**

```text
CHR$(code)
```

**Arguments:** None.

**Returns:** One character.

**Machines:** All.

**Notes:** The codes are ASCII on every machine. CHR$(0) is not possible.

**Example**

```basic
PRINT CHR$(65)
```

**Related:** ASC

### ASC

The code of a character.

**Syntax**

```text
ASC(s$)
```

**Arguments:** None.

**Returns:** The code of the first character.

**Machines:** All.

**Notes:** Error 5 for an empty string.

**Example**

```basic
PRINT ASC("A")
```

**Related:** CHR$

### STR$

A number as text.

**Syntax**

```text
STR$(n)
```

**Arguments:** None.

**Returns:** The number, with a space or minus sign in front.

**Machines:** All.

**Example**

```basic
PRINT "[" + STR$(5) + "]"
```

**Related:** VAL

### VAL

The number in a string.

**Syntax**

```text
VAL(s$)
```

**Arguments:** None.

**Returns:** The whole number at the start (also `&H1F`), or 0.

**Machines:** All.

**Example**

```basic
PRINT VAL("12 apples")
```

**Related:** STR$

### HEX$

A number in hexadecimal.

**Syntax**

```text
HEX$(n)
```

**Arguments:** None.

**Returns:** A string.

**Machines:** All.

**Example**

```basic
PRINT HEX$(255)
```

**Related:** VAL

## Machines and files

### #INCLUDE

Puts another source file at this place.

**Syntax**

```text
#INCLUDE "file.bas"
#INCLUDE <library.bas>
```

**Arguments:** A quoted name is looked for next to the including file, then in `src/`, and must be inside the project. `<...>` names a library shipped with ClassicStudio: `<text.bas>` has `PrintCentre` and `PadRight$`.

**Returns:** Nothing.

**Machines:** All.

**Notes:** A file is included once, so includes may form a cycle. C and assembler files cannot be included. `INCLUDE "file"` and `'$INCLUDE: 'file'` mean the same.

**Example**

```basic
#INCLUDE <text.bas>
PrintCentre 1, 40, "Title"
PRINT
```

**Related:** #IF

### #IF, #ELSEIF, #ELSE, #END IF

Compiles lines only for some machines.

**Syntax**

```text
#IF HAS("capability") | PLATFORM("name") [NOT, AND, OR]
  statements
#ELSEIF condition
#ELSE
#END IF
```

**Arguments:** None.

**Returns:** Nothing.

**Machines:** All.

**Notes:** Lines that are left out must still be correct BASIC.

**Example**

```basic
#IF HAS("color")
  COLOR 14
#END IF
PRINT "hello"
```

**Related:** HAS, PLATFORM

### HAS

Whether the machine has a capability.

**Syntax**

```text
HAS("name")
```

**Arguments:** None.

**Returns:** -1 or 0, known when the program is built.

**Machines:** All.

**Notes:** Names: color, sound, timer. graphics, joystick, paddle, mouse, windows, files, float, ports, memory, serial and printer are known and answer 0 in this release.

**Example**

```basic
IF HAS("sound") THEN BEEP
PRINT HAS("color") <> 1
```

**Related:** PLATFORM, #IF

### PLATFORM

Whether the program is built for a platform.

**Syntax**

```text
PLATFORM("name")
```

**Arguments:** None.

**Returns:** -1 or 0.

**Machines:** All.

**Notes:** Names: dos, amiga, c64, c64u, c128, apple2, cpm, atari8, spectrum, vic20, msx, pet, plus4, oric, bbc, cpc, osborne, osborne1 (an Osborne 1 also answers to cpm).

**Example**

```basic
IF PLATFORM("c64") THEN PRINT "C64" ELSE PRINT "other"
```

**Related:** HAS, #IF
