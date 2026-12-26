# Solutions for chapter 16

[Back to the chapter](../16-data-in-assets.md)

These exercises are done in the editors, so there is no code to show.

## 1. A new platform

Choose a row below the middle of the first screen. Replace a few spaces with `=`, but keep the row exactly 32 characters
long. Build and jump onto it.

## 2. A new level

Copy 21 rows of level 1, then change them. The number of levels is the number of rows divided by 21, so the engine
needs no other change.

## 3. A broken level

Without `P`, `ledge_start_x` keeps its old value, so the hero starts at the place of the earlier level. A better engine
remembers whether it saw a `P` while it loads (in `ledge_load`), and reports an error when it did not. The error should
name the level number, so the designer can find it.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
