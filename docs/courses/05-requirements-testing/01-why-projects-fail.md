# 1. Why projects fail, and the cost of finding faults late

## Goal

At the end you can trace a fault to the place where it could have been prevented.

## Words you need

- **Fault** or **defect**: something wrong in a product or document.
- **Failure**: what you see when a fault is met while the program runs.
- **Error**: the human mistake that put the fault there.

## Explanation

Projects get into trouble for many reasons: the wrong thing was built, nobody agreed what "done" means, or faults were
found too late. A fault found while you discuss the wish costs a few minutes. The same fault found by a user costs the
search, the repair, new tests, a new release, and trust.

## A real fault from this repository

The IDE shows a preview of a form on the screen of the target machine. It once crashed for a machine with a very small
screen. The code limited the width to a range from 100 up to "screen width minus 50". For a small screen the upper limit
was below the lower one, and `Math.Clamp` then throws an exception. The repair keeps the upper limit at least as large as
the lower:

<!-- quote: src/ClassicMacIde.App/MainWindow.FormProperties.cs -->
```csharp
            : Math.Clamp(_formProperties.GetClientWidth(profile), 100, Math.Max(100, profile.ScreenWidth - 50));
```

The error was an assumption: "every screen is large". A requirement such as "the preview works for every hardware
profile", with a test over all profiles, would have found it early.

## Follow along

In a copy of the repository run `git log --oneline` and read the titles that contain "fix" or "Fix". Choose one and read
it with `git show <id>`.

## Exercises

1. For the clamp fault, name the error, the fault and the failure.
2. For the commit you chose: at which earlier moment could it have been found? **Check:** name a concrete check.

## Common mistakes

- Blaming a person. Ask how the process let the fault through.

## Solutions

[Solutions for chapter 1](solutions/01-why-projects-fail.md).

[Course index](README.md) | [Next chapter](02-life-cycles.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
