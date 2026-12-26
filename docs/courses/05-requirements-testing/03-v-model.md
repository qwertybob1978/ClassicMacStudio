# 3. The V-Model: levels of specification and test

## Goal

At the end you can draw the V for a small product.

## Words you need

- **Verification**: did we build it as specified?
- **Validation**: did we specify the right thing?

## Explanation

The left arm of the V goes from general to detailed. The right arm goes back from detailed to general. Each level on the
left is the source of the tests on the same height on the right.

```text
user requirements  ........................  acceptance test
   system requirements  ..............  system test
      architecture  ..........  integration test
         module design  ...  unit test
              implementation
```

The important habit: **write the test ideas when you write the specification**, not when the code is finished. Writing the
test shows where the specification is unclear. The German **V-Modell XT** is one published, detailed process model that
builds on this idea.

## Follow along

Draw the V for the running example of this course: a teacher asks for a `MEDIAN` function in the spreadsheet.

## Exercises

1. Draw the V for Depot Shift. **Check:** every level on the left has at least one test idea on the right.
2. Is "the program is fun" verified or validated?

## Common mistakes

- Drawing the V and writing the tests only at the end.

## Solutions

[Solutions for chapter 3](solutions/03-v-model.md).

[Previous chapter](02-life-cycles.md) | [Course index](README.md) | [Next chapter](04-agile.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
