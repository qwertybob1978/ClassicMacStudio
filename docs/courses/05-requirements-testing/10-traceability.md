# 10. Traceability

## Goal

At the end you have a table that links each requirement to design, code and tests.

## Words you need

- **Traceability**: being able to follow a requirement to its design, code and tests, and back.

## Explanation

A table is enough for a small project:

| Requirement | Design | Code | Test |
|---|---|---|---|
| R1 | keep values, sort, pick | `median_of` | `R1 odd count` |
| R2 | mean of two | `median_of` | `R2 even count` |
| R3 | as `SUM` | `acc_cell` (existing) | `R3 text and empty ignored` |
| R4 | like `AVERAGE` | `parse_function` | `R4 no numbers` |
| R5 | fixed buffer of 64 | `acc_add` | `R5 ...` (two tests) |
| R6 | existing error flow | `acc_cell` | `R6 errors pass on` |
| R7 | names are made capitals | `parse_function` | `R7 any case` |
| R8 | formulas are saved as text | `ss_save`, `ss_load` | chapter 23 |

It answers two questions: "Is every requirement tested?" and "What is this code for?"

## Follow along

Make the same table for your requirements of chapter 8.

## Exercises

1. Which row has no test yet? What do you do?
2. A requirement changes: R5 becomes 128. **Check:** use the table to list everything to change.

## Common mistakes

- A table that is written once and never updated.

## Solutions

[Solutions for chapter 10](solutions/10-traceability.md).

[Previous chapter](09-user-stories.md) | [Course index](README.md) | [Next chapter](11-design-documents.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
