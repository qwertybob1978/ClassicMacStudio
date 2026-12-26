# 11. Architecture and design documents

## Goal

At the end you can write a design note of one page.

## Words you need

- **Architecture**: the large parts of a system and how they work together.
- **Design note**: a short text on how one change will be made and why.

## Explanation

The [developer manual](../../developerManual.md) describes the architecture of ClassicStudio.
[Editor specifications](../../editor-specs.md) show how a feature is specified before it is built. The spreadsheet has one
engine (`sheet.c`) used by many user interfaces, so a function added to the engine appears everywhere.

A design note says: the problem, the chosen approach, the alternatives and why they were rejected, the effects on other
parts, and the risks.

## Follow along

Make a spreadsheet project (platform MS-DOS, template **Spreadsheet**) and read in `src/sheet.c` how `SUM` and `AVERAGE`
work. Write a design note for `MEDIAN`.

## Exercises

1. Name two ways to find a median and choose one. 
2. What is the risk of 64 values of type `double` on the stack of a 16-bit program? **Check:** calculate the bytes.

## Common mistakes

- A design note that repeats the code.

## Solutions

[Solutions for chapter 11](solutions/11-design-documents.md).

[Previous chapter](10-traceability.md) | [Course index](README.md) | [Next chapter](12-estimating-risk.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
