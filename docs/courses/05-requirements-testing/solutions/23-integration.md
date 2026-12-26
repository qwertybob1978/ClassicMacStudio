# Solutions for chapter 23: Integration testing

**Exercise 1.**

```c
ss_file file = ss_fopen("T.SHT", 1);
ss_save(file);
ss_fclose(file);
ss_clear_all();
file = ss_fopen("T.SHT", 0);
ss_load(file);
ss_fclose(file);
ss_recalc();
```

Then check the value of the formula cell. Check also that opening succeeded with `ss_fvalid`.

**Exercise 2.** The C# IDE and the C agent on the target, over the serial protocol.

[Back to the chapter](../23-integration.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
