' Windows, events and properties on the test screen.
OPTION EXPLICIT
DIM SHARED total
DIM name$ AS STRING * 20

WINDOW main, "Order", 0, 0, 38, 12
  MENU "File"
    MENUITEM clearItem, "Clear"
    MENUITEM quitItem, "Quit"
  LABEL heading, "Total: 0", 1, 0, 20
  BUTTON addBtn, "Add", 1, 2
  CHECKBOX double, "Double", 12, 2
  TEXTBOX who, 1, 4, 16
  LISTBOX picks, 1, 6, 12, 3
  SLIDER amount, 16, 6, 16
END WINDOW

amount.MAX = 10
amount.VALUE = 3
picks.ADD "tea"
picks.ADD "coffee"
ON CLICK addBtn CALL AddUp
ON CLICK clearItem GOSUB ClearAll
ON CLICK quitItem CALL Leave
ON CHANGE who CALL Greet
ON CHANGE picks CALL Chosen
ON KEY CALL Pressed
SHOW main
WAIT EVENTS
PRINT "total"; total
PRINT "picks"; picks.COUNT; picks.SELECTED; amount.VALUE; double.CHECKED
END

ClearAll:
  total = 0
  heading.TEXT = "Total: 0"
  RETURN

SUB AddUp
  DIM amt
  amt = amount.VALUE
  IF double.CHECKED THEN amt = amt * 2
  total = total + amt
  heading.TEXT = "Total:" + STR$(total)
END SUB

SUB Greet
  heading.TEXT = "Hello " + who.TEXT
END SUB

SUB Chosen
  SELECT CASE picks.ITEM(picks.SELECTED)
    CASE "tea"
      PRINT "tea chosen"
    CASE ELSE
      PRINT "other: "; picks.ITEM$(picks.SELECTED)
  END SELECT
END SUB

SUB Pressed
  PRINT "key"; KEYCODE; "at"; SENDER
END SUB

SUB Leave
  QUIT
END SUB
