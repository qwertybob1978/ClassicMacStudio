# 30. Release, support and maintenance

## Goal

At the end you can prepare a release and plan what comes after it.

## Explanation

A release has a version number, a change list, the built files, the manual, the licence, and a way to report faults. Keep
the tag of the released version in git, so that you can rebuild it. **Maintenance** means: repair faults, adapt to new
environments, add features, and keep the code easy to change.

## Follow along

Make a release of your spreadsheet: update the manual text for `MEDIAN`, tag the commit (`git tag v1.1`), build from the
tag and check the built program once more.

## Exercises

1. Write the line of the change list for this release.
2. A user of an old version reports a fault. What do you need?

## Common mistakes

- Changing a released file without a new version number.

## Solutions

[Solutions for chapter 30](solutions/30-release.md).

[Previous chapter](29-test-reporting.md) | [Course index](README.md) | [Next chapter](31-final.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
