# 25. Performance, compatibility and hardware testing

## Goal

At the end you can plan tests for qualities across machines.

## Explanation

A program for many machines has a **test matrix**: machine, display, sound device, memory. You cannot test everything, so
choose by risk and by users. Record for each cell: tested, how (emulator or hardware), result. The
[compatibility matrix](../../compatibility-matrix.md) of this repository is an example. An emulator is not the machine:
timing and rare hardware differ. Say which was used.

A performance test needs a number and a condition: "first screen within 10 seconds at 4.77 MHz". The Panels design notes
give an honest result of that kind: on a 4.77 MHz 8088 the desktop is very slow.

## Follow along

Build one game for two DOS displays and write the matrix with your results.

## Exercises

1. Choose four configurations from twelve and justify them.
2. What would you test only on real hardware?

## Common mistakes

- Writing "works on all machines" after testing one emulator.

## Solutions

[Solutions for chapter 25](solutions/25-nonfunctional.md).

[Previous chapter](24-system-testing.md) | [Course index](README.md) | [Next chapter](26-acceptance.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
