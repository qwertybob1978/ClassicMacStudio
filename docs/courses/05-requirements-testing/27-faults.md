# 27. Faults: reporting, triage and regression

## Goal

At the end you can write a fault report that another person can use.

## Words you need

- **Triage**: deciding what is urgent.
- **Severity**: how bad the effect is. **Priority**: how soon to fix it.
- **Regression**: something that worked and no longer does.

## Explanation

A report has: a short title, version and machine, steps, expected result, actual result, and files such as the sheet or a
screen picture. After the repair, add a test that failed before and passes now: a **regression test**.

## Follow along

Put a fault in your `MEDIAN` on purpose: remove the sorting. Run the tests. Write the report for the first failure.

## Exercises

1. Give an example with low severity and high priority.
2. Which regression test would you add for the clamp fault of chapter 1?

## Common mistakes

- "It does not work" without steps.

## Solutions

[Solutions for chapter 27](solutions/27-faults.md).

[Previous chapter](26-acceptance.md) | [Course index](README.md) | [Next chapter](28-ci.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
