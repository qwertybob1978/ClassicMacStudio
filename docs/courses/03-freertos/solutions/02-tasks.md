# Solutions for chapter 2: Tasks, states and priorities

## Exercise 1

`middle` and `high` now share the processor, one tick each, and `low` comes after both. A tick can arrive in the middle of
a `printf`, so their two lines may be mixed on the screen. In our run we saw `middle ru`, then `high runs`, then `ns`.
Do not write a program that depends on which of two equal tasks runs first.

## Exercise 2

The Task Manager reads the states while it runs. The task that asks for the list is the running task at that moment, so
it can only report itself as running. A moment later it blocks in `dwm_wait`.

[Back to the chapter](../02-tasks.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
