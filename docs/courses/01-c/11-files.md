# 11. Files

## Goal

At the end you can write and read text files, handle the errors, and understand how a spreadsheet saves its sheets.

## Words you need

- **File**: named data on a disk.
- **Stream** (`FILE *`): the object through which C reads and writes a file.
- **Parse**: read text and work out what it means.

Under DOS a file name has at most 8 characters, a dot and 3 more: `SCORES.TXT`.

## Writing and reading

1. `fopen(name, "w")` opens for writing, `"r"` for reading. It returns `NULL` when it fails.
2. `fprintf` writes, `fgets` reads one line.
3. `fclose` closes the file. When writing, check its result too: some errors appear only then.

<!-- program: scores/scores.c -->
```c
#include <stdio.h>
#include <stdlib.h>

#define FILE_NAME "SCORES.TXT"

static int save_scores(const int *scores, int count)
{
    FILE *file = fopen(FILE_NAME, "w");
    int i;

    if (file == NULL) {
        return 0;
    }
    for (i = 0; i < count; ++i) {
        fprintf(file, "%d\n", scores[i]);
    }
    return fclose(file) == 0;
}

static int load_scores(int *scores, int limit)
{
    FILE *file = fopen(FILE_NAME, "r");
    char line[20];
    int count = 0;

    if (file == NULL) {
        return 0;
    }
    while (count < limit && fgets(line, sizeof line, file) != NULL) {
        scores[count] = atoi(line);
        ++count;
    }
    fclose(file);
    return count;
}

int main(void)
{
    int written[3] = {300, 200, 100};
    int read[3];
    int count;
    int i;

    if (!save_scores(written, 3)) {
        printf("cannot save\n");
        return 1;
    }
    count = load_scores(read, 3);
    for (i = 0; i < count; ++i) {
        printf("%d\n", read[i]);
    }
    return 0;
}
```

<!-- output: scores -->
```text
300
200
100
```

`load_scores` never reads more than `limit` numbers, whatever the file holds. **A file is input from outside: do not
trust it.**

`atoi` turns text into a number. It returns 0 for text that is not a number, so it cannot report a mistake. For real
checks use `strtol`, which tells you where it stopped.

## The spreadsheet's file

The spreadsheet saves a plain text file. The [format](../../spreadsheet-formulas.md#file-format) has one line per cell:

```
SHEET 1
W A 14
A1 T g Item
B2 N 2 3.25
B3 F 2 =SUM(B2:B2)*2
```

The first line names the format and its version. A program that reads a file should check this first. The spreadsheet
does:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Apps/sheet.c -->
```c
    if (!io_getline(file, line, sizeof(line)) || strncmp(line, "SHEET", 5) != 0) { return -1; }
```

For each following line it splits out the cell name, the kind (`N` number, `T` text, `F` formula) and the value. Lines
that it cannot understand are skipped with `continue`, not guessed.

### The pattern: a back end

`sheet.c` uses `io_getline` and `ss_file`, not `fopen` directly. Some machines have different file systems, so each
platform supplies these functions. The engine stays the same. This is an **adapter** (or back end): one interface, with a
different implementation for each machine.

## Follow along

1. Create a **Spreadsheet** project. Choose **Desktop application** and the **80386 VGA** hardware profile. Build.
2. Run it in DOSBox with its normal setting (no `hercules.conf`). Type some values, press `Ctrl` + `S`, and accept the
   name `SHEET.TXT`. Quit with `Esc`.
3. Open `build\SHEET.TXT` in Notepad and compare it with the format above.

## Exercises

1. **Count the kinds.** Write a program that writes the sheet above into a file, then reads it and counts the `N`, `T`
   and `F` cells.
   *Check:* one of each, except `T`, of which there is one here.
2. **A missing file.** Change the program so that it tries to read a file that does not exist and prints a clear message.
   *Check:* the message appears and the program does not crash.
3. **A high score that stays.** Save the best score of a game of your own (chapter 17) in a file, and load it at start.
   *Check:* quit, start again, and the score is still there.

[Solutions](solutions/11-files.md)

## Common mistakes

- Not testing `fopen` for `NULL`.
- Forgetting to close a file, so that data stays in memory.
- Using `gets` or `scanf("%s")`. They do not limit the length. `fgets` does.
- A backslash in a C string must be written twice: `"C:\\DATA"`.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
