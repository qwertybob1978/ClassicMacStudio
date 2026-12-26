# Solutions for chapter 13: Final project: a new Panels program

## Exercise 1

The number depends on what the program has done. In one run it was 645 words of 1024.

## Exercise 2

Add a button with its own id (`#define ID_PAUSE 2`) and a flag `int paused = 0;`. When the command `ID_PAUSE` arrives,
change the flag: `paused = !paused;` and set `last` to the current tick. In the branch that counts seconds, add
`!paused &&` to the condition. Give the window more width for the second button.

## Exercise 3

A good answer has requirements that you can test, for example: "After 1 minute the computer beeps once", "Pause stops the
remaining time", "Closing the window stops the timer without a beep".

[Back to the chapter](../13-final-project.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
