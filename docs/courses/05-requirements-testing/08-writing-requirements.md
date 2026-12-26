# 8. Writing requirements: functional, quality, constraints, testable

## Goal

At the end you have a set of requirements that can each be tested.

## Words you need

- **Functional** requirement: what the product does.
- **Quality** requirement: how well, for example speed or ease of use.
- **Constraint**: a limit on the solution, for example "portable C89".

## Explanation

A good requirement is clear to all readers, says one thing, can be tested, and has a number where it needs one. Words to
distrust: "fast", "easy", "etc.", "normally". ISO/IEC/IEEE 29148 is a standard about requirements work.

The requirements of the running example:

| Id | Requirement |
|---|---|
| R1 | `MEDIAN` of an odd count of numbers returns the middle one. |
| R2 | Of an even count it returns the mean of the two middle ones. |
| R3 | Text and empty cells are ignored. |
| R4 | With no numbers the cell shows `#DIV/0!`, as `AVERAGE` does. |
| R5 | Up to 64 numbers are accepted; more give `#NUM!`. |
| R6 | An error in a used cell is passed on. |
| R7 | The name may be written in any case. |
| R8 | A saved sheet with `MEDIAN` gives the same result after loading. |

Read [the formula language](../../spreadsheet-formulas.md): the new function should behave like its neighbours.

## Follow along

Write requirements for the level editor of Depot Shift: what it must accept, refuse and report.

## Exercises

1. Rewrite "the spreadsheet must be fast" as a testable requirement.
2. Find a gap in R1 to R8. **Check:** write a case they do not decide.

## Common mistakes

- Putting a solution in a requirement ("use insertion sort").

## Further reading

Karl Wiegers and Joy Beatty, *Software Requirements*. Check that you have a current edition.

## Solutions

[Solutions for chapter 8](solutions/08-writing-requirements.md).

[Previous chapter](07-stakeholders.md) | [Course index](README.md) | [Next chapter](09-user-stories.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
