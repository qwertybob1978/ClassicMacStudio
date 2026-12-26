# Solutions and ideas for chapter 17

[Back to the chapter](../17-final-project.md)

There is no single right solution. Compare your work with these points.

## A test of the rules

<!-- program: ch17/test.c -->
```c
#include <stdio.h>

typedef enum { HUNT_HIGHER, HUNT_LOWER, HUNT_FOUND, HUNT_OVER } HuntResult;

typedef struct {
    int secret;
    int guesses;
    int finished;
} Hunt;

static HuntResult hunt_guess(Hunt *hunt, int number)
{
    if (hunt->finished) {
        return HUNT_OVER;
    }
    ++hunt->guesses;
    if (number < hunt->secret) {
        return HUNT_HIGHER;
    }
    if (number > hunt->secret) {
        return HUNT_LOWER;
    }
    hunt->finished = 1;
    return HUNT_FOUND;
}

int main(void)
{
    Hunt hunt = {10, 0, 0};
    int ok = 1;

    ok = ok && hunt_guess(&hunt, 9) == HUNT_HIGHER;
    ok = ok && hunt_guess(&hunt, 11) == HUNT_LOWER;
    ok = ok && hunt_guess(&hunt, 10) == HUNT_FOUND;
    ok = ok && hunt_guess(&hunt, 10) == HUNT_OVER;
    ok = ok && hunt.guesses == 3;
    printf("%s\n", ok ? "PASS" : "FAIL");
    return !ok;
}
```

<!-- output: ch17 -->
```text
PASS
```

In your own project, include `hunt.h` and build `hunt.c` with the test instead of copying the code.

## Ideas for other games

- Stones: two players take 1 to 3 stones from a pile; who takes the last stone wins.
- A quiz that reads questions from a file.
- A tiny maze drawn with characters, with `w a s d`.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
