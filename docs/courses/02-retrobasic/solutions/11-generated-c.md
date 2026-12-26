# Solutions for chapter 11: What happens to BASIC: the generated C

## Exercise 1

The list depends on what your program uses: printing needs the print module, `INPUT` adds the input and string modules.
This is how a small program stays small.

## Exercise 2

The true sum is 45150, which does not fit in an integer (up to 32767). The result wraps around to -20386, without an
error.

[Back to the chapter](../11-generated-c.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
