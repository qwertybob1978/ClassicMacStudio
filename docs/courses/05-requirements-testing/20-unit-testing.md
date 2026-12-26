# 20. Unit testing C on the host

## Goal

At the end you can write a small test program for a C module and run it on your PC.

## Words you need

- **Host**: the computer you work on. **Target**: the machine the program is for.

## Explanation

The engine of the spreadsheet and the engines of the games draw nothing. So they can be tested on a PC with gcc, in
seconds, without an emulator. A test program needs only a way to check, a count of failures and a result code:

```c
static void check(const char *name, int condition)
{
    if (!condition) {
        printf("FAIL %s\n", name);
        ++failures;
    }
}
```

The program returns 0 when everything passed, so that scripts can see it.

## Follow along

Look at the test files of chapters 17, 18 and 21. Add one check of your own to one of them and make it fail on purpose.
A test that never failed is not yet trusted.

## Exercises

1. Write a test for `SUM` with a text cell in the range. **Check:** it passes.
2. Why must a unit test not need keyboard input?

## Common mistakes

- Tests that depend on the order in which they run.

## Further reading

James Grenning, *Test-Driven Development for Embedded C*. Check that you have a current edition.

## Solutions

[Solutions for chapter 20](solutions/20-unit-testing.md).

[Previous chapter](19-static-testing.md) | [Course index](README.md) | [Next chapter](21-tdd.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
