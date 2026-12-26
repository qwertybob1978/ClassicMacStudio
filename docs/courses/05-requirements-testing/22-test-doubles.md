# 22. Test doubles and design for testability

## Goal

At the end you can replace a clock, a file or a key with something a test controls.

## Words you need

- **Test double**: a stand-in for a real part: a fake clock, a list of keys.
- **Dependency**: something that a piece of code needs from outside.

## Explanation

Code that reads the clock directly is hard to test: you cannot wait an hour. Let the code receive the clock as a function:

<!-- program: clock/clock.c -->
```c
/* A test double: the code gets the time through a function pointer, so a test can set any time. */
#include <stdio.h>

typedef long (*SecondsFunction)(void);

typedef struct Session {
    SecondsFunction now;
    long started;
    long limit;
} Session;

static void session_start(Session *session, SecondsFunction now, long limit)
{
    session->now = now;
    session->started = now();
    session->limit = limit;
}

static int session_expired(const Session *session)
{
    return session->now() - session->started >= session->limit;
}

static long fake_time;

static long fake_now(void)
{
    return fake_time;
}

int main(void)
{
    Session session;

    fake_time = 1000;
    session_start(&session, fake_now, 60);
    fake_time = 1059;
    printf("after 59 s: %d\n", session_expired(&session));
    fake_time = 1060;
    printf("after 60 s: %d\n", session_expired(&session));
    return 0;
}
```

<!-- output: clock -->
```text
after 59 s: 0
after 60 s: 1
```

The same idea appears here as scripted keys: the test pane feeds a game its keys, and random games take a fixed seed.

## Follow along

Compile and run the program. Change the limit and predict the output.

## Exercises

1. Which dependency makes a card game hard to test, and how does Twenty-One solve it?
2. Design a fake for "read one key".

## Common mistakes

- Testing the double instead of the code.

## Solutions

[Solutions for chapter 22](solutions/22-test-doubles.md).

[Previous chapter](21-tdd.md) | [Course index](README.md) | [Next chapter](23-integration.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
