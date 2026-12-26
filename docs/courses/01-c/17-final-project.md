# 17. Final project: a small game of your own

## Goal

At the end you have designed, written, tested and finished a small game.

## The task

Make **Number Hunt**, or a game of your own of the same size. In Number Hunt:

1. The program picks a secret number from 1 to 100.
2. The player guesses. The program answers `higher`, `lower` or `found`.
3. The game counts the guesses and keeps the best score in a file (chapter 11).

Keep it small. A finished small game teaches more than an unfinished large one.

## Plan before you code

Write down, in a few lines:

- what the player sees and types;
- the **states**: asking, answered, finished;
- the data: secret number, number of guesses, best score;
- the modules: rules (`hunt.c`), screen and keyboard (`main.c`), file (`score.c`).

A list of states with what each input does is called a **state machine**. Twenty-One Table uses one:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/twentyone_engine.h -->
```c
enum { BJ_BET, BJ_PLAY, BJ_ROUND_OVER, BJ_SESSION_OVER };
```

Each function of its engine first checks the state, for example `if (phase != BJ_PLAY) return 0;`. So a wrong key in the
wrong state can never damage the game.

## Start with the rules and their test

The rules come first, without any input or output:

<!-- program: hunt/hunt.h -->
```c
#ifndef CMS_HUNT_H
#define CMS_HUNT_H

typedef enum { HUNT_HIGHER, HUNT_LOWER, HUNT_FOUND, HUNT_OVER } HuntResult;

typedef struct {
    int secret;
    int guesses;
    int finished;
} Hunt;

void hunt_start(Hunt *hunt, int secret);
HuntResult hunt_guess(Hunt *hunt, int number);

#endif
```

<!-- program: hunt/hunt.c -->
```c
#include "hunt.h"

void hunt_start(Hunt *hunt, int secret)
{
    hunt->secret = secret;
    hunt->guesses = 0;
    hunt->finished = 0;
}

HuntResult hunt_guess(Hunt *hunt, int number)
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
```

Then the input and output:

<!-- program: hunt/main.c -->
```c
#include <stdio.h>
#include <stdlib.h>
#include "hunt.h"

static void play(Hunt *hunt)
{
    char line[20];
    HuntResult result;

    while (!hunt->finished && fgets(line, sizeof line, stdin) != NULL) {
        result = hunt_guess(hunt, atoi(line));
        if (result == HUNT_HIGHER) {
            printf("higher\n");
        } else if (result == HUNT_LOWER) {
            printf("lower\n");
        } else {
            printf("found in %d\n", hunt->guesses);
        }
    }
}

int main(void)
{
    Hunt hunt;

    hunt_start(&hunt, 42);
    printf("Guess a number from 1 to 100.\n");
    play(&hunt);
    return 0;
}
```

<!-- input: hunt -->
```text
50
25
42
```

<!-- output: hunt -->
```text
Guess a number from 1 to 100.
lower
higher
found in 3
```

The secret is 42 so that you can check the program. A real game picks it with `srand` (with `time(NULL)` as the seed)
and `rand() % 100 + 1`.

## Milestones

| Step | Done when |
|---|---|
| 1. Rules and test | the test passes |
| 2. Input and output | you can play a round |
| 3. Random secret | two runs differ |
| 4. Best score file | the best score is still there after a restart |
| 5. Finishing | a title, clear messages, a way to quit |

## Make it a ClassicStudio project

For a graphical game, create a project from a **game template** that is close to your idea, for example
**Switchboard puzzle** for a grid of squares. Replace the rules in its engine with yours, keep the structure of engine,
view and `main.c`.

## Check your work

- Builds with `-wx` without warnings.
- The rules module never prints or reads.
- A test runs the rules.
- Another person can play it without help.

[Solutions and ideas](solutions/17-final-project.md)

## Where to go next

- [Course 3: FreeRTOS in depth](../03-freertos/README.md) if you want to write programs that do several things at once.
- [Course 5: from requirements to testing](../05-requirements-testing/README.md) if you want to plan and test software
  in a team.

## Further reading

Check for the current edition:

- Brian W. Kernighan and Dennis M. Ritchie, *The C Programming Language*.
- K. N. King, *C Programming: A Modern Approach*.
- The SEI CERT C Coding Standard, a public web site with rules for safer C.
- MISRA C, a set of guidelines for C in safety-related systems.
- The Open Watcom documentation.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
