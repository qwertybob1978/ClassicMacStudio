# Solutions for chapter 2

[Back to the chapter](../02-compiler-and-linker.md)

## 1 and 2. Goodbye, and three names

<!-- program: ch02/greet.h -->
```c
#ifndef CMS_GREET_H
#define CMS_GREET_H

void greet(const char *name);
void goodbye(void);

#endif
```

<!-- program: ch02/greet.c -->
```c
#include <stdio.h>
#include "greet.h"

void greet(const char *name)
{
    printf("Hello, %s\n", name);
}

void goodbye(void)
{
    printf("Goodbye\n");
}
```

<!-- program: ch02/main.c -->
```c
#include <stdio.h>
#include "greet.h"

int main(void)
{
    greet("Ada");
    greet("Ben");
    greet("Chen");
    goodbye();
    return 0;
}
```

<!-- output: ch02 -->
```text
Hello, Ada
Hello, Ben
Hello, Chen
Goodbye
```

## 3. The include guard

A function **declaration** (a prototype) may appear twice, so the first build still works. A `struct` **definition** may
not appear twice. With the header included twice and no guard, the compiler reports that `box` is already defined. The
guard makes the second inclusion empty.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
