# Solutions for chapter 10: Windows and forms

## Exercise 1

<!-- basic: s10 -->
```basic
' A shopping list in a window
WINDOW main, "Shopping list", 0, 0, 36, 14
  LABEL ask, "Item", 1, 1
  TEXTBOX entry, 8, 1, 18
  BUTTON addButton, "Add", 28, 1
  LISTBOX items, 1, 3, 30, 6
  BUTTON clearButton, "Clear", 1, 10
  LABEL total, "0 items", 12, 10, 16
END WINDOW

ON CLICK addButton CALL AddItem
ON CLICK clearButton CALL ClearItems
SHOW main
WAIT EVENTS

SUB AddItem
  IF LEN(entry.TEXT) = 0 THEN
    MSGBOX "Type an item first."
    EXIT SUB
  END IF
  items.ADD entry.TEXT
  entry.TEXT = ""
  ShowTotal
END SUB

SUB ClearItems
  IF CONFIRM("Remove all items?") THEN
    items.CLEAR
    ShowTotal
  END IF
END SUB

SUB ShowTotal
  total.TEXT = STR$(items.COUNT) + " items"
END SUB
```

## Exercise 2

Add `CHECKBOX urgent, "Urgent", 1, 11` inside the window, make the window one row higher, and in `AddItem` use:

```basic
IF urgent.CHECKED THEN
  items.ADD "! " + entry.TEXT
ELSE
  items.ADD entry.TEXT
END IF
```

[Back to the chapter](../10-windows.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
