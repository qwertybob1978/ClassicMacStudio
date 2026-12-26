# 1. Installing and your first program

## Goal

At the end you have made a RetroBASIC project, run it in DOSBox and changed it.

## Words you need

- **Program**: a list of instructions for the computer.
- **Statement**: one instruction, for example `PRINT "Hello"`.
- **Project**: the folder with your program and its settings.
- **Build**: turning your text into a program that the computer can run.

## Make the project

1. In ClassicStudio choose *File > New*.
2. Choose the platform *MS-DOS (FreeRTOS + LVGL)*, the version *MS-DOS 8088 (640 KB, 16-bit)* with Hercules, the software type **Desktop application**, and
   the template **RetroBASIC program**.
3. Give a name and a folder, then create it.

Your program is in `src/main.bas`. Open it in the **Code** editor.

## Your first program

Replace the text with this:

<!-- basic: p01 -->
```basic
' My first program
PRINT "Hello from RetroBASIC"
PRINT "2 + 3 ="; 2 + 3
INPUT "What is your name"; name$
PRINT "Nice to meet you, "; name$
```

A line that starts with an apostrophe is a **comment**: a note for people. `PRINT` writes text. Text in quotes is shown
as written; `2 + 3` without quotes is calculated. `INPUT` asks a question and waits for your answer. The answer goes into
`name$`. The `$` says that it holds text.

## Follow along

Press **Build & Run**. The IDE checks the program first. A mistake is underlined while you type and shown in the output
pane. DOSBox then starts your program. Type your name. You see:

<!-- input: p01 -->
```text
Sam
```

<!-- output: p01 -->
```text
Hello from RetroBASIC
2 + 3 = 5
What is your name? Sam
Nice to meet you, Sam
```

(The first block is what you type, the second what you see.)

Now change the message of the first `PRINT`. Build and run again.

## Without the IDE

You can also check and build from a command prompt: `cms-test basic check MyProgram.cmideproj` and
`cms-test basic build MyProgram.cmideproj`.

## Exercises

1. Ask for the age of the user and print how old they will be next year. **Check:** for 12 the program says 13.
2. Remove one quote from a `PRINT` line. **Check:** read the message of the IDE. Which line does it name?

## Common mistakes

- A missing quote at the end of a text.
- Writing `PRINT Hello` without quotes. RetroBASIC then prints the value of a variable called `Hello`, which is 0.

## Solutions

[Solutions for chapter 1](solutions/01-first-program.md).

[Course index](README.md) | [Next chapter](02-variables.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
