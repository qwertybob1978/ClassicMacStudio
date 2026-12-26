# 10. Windows and forms

## Goal

At the end you can write an application with a window, buttons and a list.

## Words you need

- **Window**: a part of the screen with a frame and controls.
- **Control**: a button, text box, list and so on.
- **Event**: something the user does, such as a click.

## Describe, connect, wait

A window program has three steps. Describe the window between `WINDOW` and `END WINDOW`. Say which subroutine runs for
which event with `ON CLICK ... CALL`. Show the window and `WAIT EVENTS`. Positions and sizes are in character cells.

On DOS the window is drawn with characters. You use Tab to move, Enter or Space to press, Esc to close.

## A shopping list

<!-- basic: p10 -->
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
  items.CLEAR
  ShowTotal
END SUB

SUB ShowTotal
  total.TEXT = STR$(items.COUNT) + " items"
END SUB
```

`entry.TEXT` reads and sets the text box, `items.ADD` adds a row, `items.COUNT` counts rows, and `MSGBOX` shows a message.
Choose the template **RetroBASIC window application** for your project, then replace `src/main.bas`.

## Follow along

Build and run. Type an item, press Tab to reach **Add**, press Enter. Then press Add with an empty box.

## Exercises

1. Ask "Remove all items?" before the list is cleared. **Check:** answer No and the items stay.
2. Add a check box "urgent" and put `!` in front of urgent items.

## Common mistakes

- A handler that is a `FUNCTION` or has parameters: it must be a `SUB` without parameters.
- A window larger than the screen. 38 by 20 fits the smallest desktops.

## Solutions

[Solutions for chapter 10](solutions/10-windows.md).

[Previous chapter](09-time-and-sound.md) | [Course index](README.md) | [Next chapter](11-generated-c.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
