# 24. System testing in emulators and automation

## Goal

At the end you can run a scripted test of a whole program.

## Words you need

- **System test**: a test of the complete product.
- **Automation**: a test that runs and judges itself.

## Explanation

The **Tests** pane generates and runs `.cmtest` scripts for games: keys in, assertions on state, ending or screen text
([user manual](../../userManual.md), section 7). The Panels desktop runs a script with `DWM /s FILE`: `wait`, `key`, `click`, `drag`, `dump` (the
screen as a picture file), `stats` and `quit` ([details](../../dos-multitasking.md#testing)). DOSBox can be started with
commands, so a build script can run a program and read its output file.

Automate what is repeated and has a clear result. Keep a person for what needs judgement.

## Follow along

In a Cellar Chase project: *Window > Editors > Tests*, **Generate all**, **Run all**, then **Export to project** and open
one script.

## Exercises

1. Change the number of lives and run the scripts again. **Check:** read which assertion fails.
2. What can these host tests not find?

## Common mistakes

- Fragile scripts that break on every harmless change.

## Solutions

[Solutions for chapter 24](solutions/24-system-testing.md).

[Previous chapter](23-integration.md) | [Course index](README.md) | [Next chapter](25-nonfunctional.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
