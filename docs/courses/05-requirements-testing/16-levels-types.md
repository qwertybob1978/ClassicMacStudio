# 16. Test levels and test types

## Goal

At the end you can sort the tests of a project by level and type.

## Words you need

- **Test level**: how large the tested thing is: component (unit), integration, system, acceptance.
- **Test type**: what is checked: function, a quality such as speed, or the inside of the code.

## Explanation

The tests of this repository are in `tests/ClassicMacIde.Core.Tests`. Some examples:

| File | What it checks |
|---|---|
| `HexMapTests.cs` | one part of the core library |
| `DocumentationLinkTests.cs` | links in the documentation |
| `DosDesktopTests.cs` | projects of the desktop platform are complete |
| `EmulatorGuestTests.cs`, `RetroLink/RetroLinkEmulatorTests.cs` | programs running in emulators |
| `CourseTests.cs` | the code of these courses |

## Follow along

Run `dotnet test tests/ClassicMacIde.Core.Tests --filter "FullyQualifiedName~DocumentationLink"`. Open five test files and
give each a level and a type. Some are hard to sort: say why.

## Exercises

1. Which level is the `.cmtest` script of a game?
2. Give a quality test for the spreadsheet.

## Common mistakes

- Only testing at one level.

## Solutions

[Solutions for chapter 16](solutions/16-levels-types.md).

[Previous chapter](15-istqb.md) | [Course index](README.md) | [Next chapter](17-black-box.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
