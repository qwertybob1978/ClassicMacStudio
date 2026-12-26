# Solutions for chapter 5: Semaphores, mutexes and priority inversion

## Exercise 1

High waits for the rest of low's work **and** for all of medium's work. Making `medium` longer makes high wait longer.
This is what makes priority inversion dangerous: the delay of the important task depends on code that has nothing to do
with it. With a mutex, high waits only for the rest of low's work.

## Exercise 2

A may hold 1 and wait for 2, while B holds 2 and waits for 1. Neither can continue. This is a **deadlock**. Always take
several locks in the same order in all tasks, or use one lock for both things.

[Back to the chapter](../05-mutexes.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
