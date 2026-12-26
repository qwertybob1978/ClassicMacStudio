# 2. Source files, compiler and linker

## Goal

At the end you can write a program in two files, build it by hand, and read a compiler or linker error message.

## Words you need

- **Function**: a named piece of a program that does one job. `main` is the function where a C program starts.
- **Compiler**: turns one source file (`.c`) into an **object file** (`.obj`). The object file holds machine
  instructions, but it is not yet a program.
- **Linker**: joins object files and library code into one program (`.EXE`).
- **Header file** (`.h`): a list of what a source file offers to other files.

```
main.c  --compiler-->  main.obj  --\
                                     >--linker-->  HELLO.EXE
greet.c --compiler-->  greet.obj --/
```

## Set up a command window

Open a Windows **Command Prompt** and run the Open Watcom setup script. It tells the window where the compiler is.

```bat
C:\WATCOM\owsetenv.bat
```

If you installed the tools with the IDE's script, Open Watcom is in the repository's `.local-tools\watcom` folder. Use
that path.

## The program

Make an empty folder, for example `C:\work\hello`. Create three files in it.

`greet.h` says that a function named `greet` exists:

<!-- program: hello/greet.h -->
```c
#ifndef CMS_GREET_H
#define CMS_GREET_H

void greet(const char *name);

#endif
```

`greet.c` gives the function its body:

<!-- program: hello/greet.c -->
```c
#include <stdio.h>
#include "greet.h"

void greet(const char *name)
{
    printf("Hello, %s\n", name);
}
```

`main.c` uses it:

<!-- program: hello/main.c -->
```c
#include <stdio.h>
#include "greet.h"

int main(void)
{
    greet("DOS");
    return 0;
}
```

What the parts mean:

- `void` means that `greet` gives no result back.
- `const char *name` means: `greet` receives a text, and does not change it.
- `%s` in the string is replaced by the text in `name`. `\n` starts a new line.
- `return 0;` tells DOS that the program ended well.
- The three lines that start with `#` in `greet.h` are an **include guard**. They stop the header from being read twice.

## Build it, step by step

```bat
wcc -bt=dos -ms -wx main.c
wcc -bt=dos -ms -wx greet.c
wlink system dos file main.obj,greet.obj name hello.exe
```

- `wcc` is the compiler for 16-bit programs.
- `-bt=dos` means: build for DOS.
- `-ms` chooses the small memory model. Chapter 9 explains memory models.
- `-wx` turns on all warnings. A **warning** is a message about code that is allowed but suspicious.

The command `wcl` does both steps for you:

```bat
wcl -bt=dos -ms -wx main.c greet.c -fe=hello.exe
```

Now run it in DOSBox:

```
mount c C:\work\hello
c:
hello
```

The program prints:

<!-- output: hello -->
```text
Hello, DOS
```

## Read an error message

An **error** stops the build. A warning does not. Read messages from the top. Here are four real ones.

**A missing semicolon.** Remove the `;` after `greet("DOS")`:

```text
main.c(7): Error! E1009: Expecting ';' but found 'return'
```

`main.c(7)` means file `main.c`, line 7. The compiler sees the problem when it reads the next line. So look at the named
line and at the line above it.

**A misspelled name.** Write `greet(nmae);`:

```text
main.c(6): Error! E1011: Symbol 'nmae' has not been declared
```

A **symbol** is a name. **Declared** means that the compiler has been told what the name is.

**A missing header.** Remove the line `#include "greet.h"`:

```text
main.c(5): Warning! W131: No prototype found for function 'greet'
```

A **prototype** is the line that describes a function: its result, name and parameters. Do not ignore this warning.
Without a prototype the compiler guesses, and a wrong guess gives strange results.

**A missing object file.** Link only `main.obj`:

```text
Error! E2028: greet_ is an undefined reference
```

This message comes from the **linker**, not the compiler. The linker cannot find the code of `greet`. The underscore at
the end is how Open Watcom writes function names in object files.

## Errors in the IDE

In a ClassicStudio project the same messages appear in the **Output** pane, and in the **Problems** tab.

## Follow along

1. Create the three files above and build with `wcl`.
2. Make each of the four mistakes, one at a time. Read the message. Then repair the code.

## Exercises

1. Add a second function `void goodbye(void)` to `greet.c` and `greet.h` that prints `Goodbye`. Call it from `main`.
   *Check:* the program prints `Hello, DOS` and then `Goodbye`.
2. Call `greet` three times with different names.
   *Check:* three lines of output.
3. Delete the include guard and include `greet.h` twice in `main.c`. Does it still build? Then add this line to the
   header, inside no guard: `struct box { int size; };`. Build again and explain the result.
   *Check:* you can say why the guard matters.

[Solutions](solutions/02-compiler-and-linker.md)

## Common mistakes

- Compiling only `main.c` and forgetting `greet.c`: the linker reports an undefined reference.
- Writing a `;` after the parameter list of a function body. Then the body does not belong to the function.
- Using `<greet.h>` for your own file. Use quotation marks for your own headers.

## Further reading

- The Open Watcom documentation explains every compiler option.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
