# Solutions for chapter 8: Memory: stacks, heaps and overflow

## Exercise 1

Use `configMINIMAL_STACK_SIZE * 2` (or `* 3`) as the third argument of `xTaskCreate` for `measure`. In the loop change
both limits to the new buffer size. An overflow can damage memory before the kernel notices it, so the wrong program may
also hang. Close DOSBox if it does.

## Exercise 2

It used about 479 words at most. A stack of 500 words leaves only 21 words of reserve. Another path through the program,
for example opening a file or showing a dialog, may need more. Keep a clear reserve and measure after you tried every
function.

[Back to the chapter](../08-memory.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
