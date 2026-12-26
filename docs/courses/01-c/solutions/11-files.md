# Solutions for chapter 11

[Back to the chapter](../11-files.md)

## 1 and 2. Count the kinds, and a missing file

<!-- program: ch11/kinds.c -->
```c
#include <stdio.h>
#include <string.h>

static const char *const sample =
    "SHEET 1\n"
    "W A 14\n"
    "A1 T g Item\n"
    "B2 N 2 3.25\n"
    "B3 F 2 =SUM(B2:B2)*2\n";

static int count_kinds(const char *name)
{
    FILE *file = fopen(name, "r");
    char line[100];
    int numbers = 0;
    int texts = 0;
    int formulas = 0;
    const char *space;

    if (file == NULL) {
        printf("cannot open %s\n", name);
        return 0;
    }
    if (fgets(line, sizeof line, file) == NULL || strncmp(line, "SHEET", 5) != 0) {
        printf("not a sheet\n");
        fclose(file);
        return 0;
    }
    while (fgets(line, sizeof line, file) != NULL) {
        space = strchr(line, ' ');
        if (line[0] == 'W' || space == NULL) {
            continue;
        }
        if (space[1] == 'N') {
            ++numbers;
        } else if (space[1] == 'T') {
            ++texts;
        } else if (space[1] == 'F') {
            ++formulas;
        }
    }
    fclose(file);
    printf("N %d T %d F %d\n", numbers, texts, formulas);
    return 1;
}

int main(void)
{
    FILE *file = fopen("SHEET.TXT", "w");

    if (file == NULL) {
        return 1;
    }
    fputs(sample, file);
    if (fclose(file) != 0) {
        return 1;
    }
    count_kinds("SHEET.TXT");
    count_kinds("MISSING.TXT");
    return 0;
}
```

<!-- output: ch11 -->
```text
N 1 T 1 F 1
cannot open MISSING.TXT
```

## 3. A high score that stays

Use `save_scores` and `load_scores` from the chapter with a count of 1. Load at the start of `main`; if there is no file,
begin with 0. Save when the game ends.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
