' Integer arithmetic, precedence, comparisons and built-in numeric functions.
a = 7 : b = -3
PRINT a + b; a - b; a * b; a \ b; a MOD b
PRINT 2 + 3 * 4; (2 + 3) * 4; -a; ABS(b); SGN(b); SGN(0); SGN(a)
PRINT a = 7; a <> 7; a < b; a >= b
PRINT a > 0 AND b < 0; a > 0 OR b > 0; NOT 0; 12 XOR 10
PRINT 1 SHL 4; 256 SHR 4; &HFF; &B1010
PRINT MIN(a, b); MAX(a, b); SQR(1000); INT(a); FIX(b); CINT(a)
DIM big AS INTEGER
big = 32767
big = big + 1
PRINT big
DIM small AS BYTE
small = 200
small = small + 100
PRINT small
CONST Width = 40, Half = Width \ 2
PRINT Width; Half
