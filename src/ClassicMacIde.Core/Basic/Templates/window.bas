' A window application: a menu, controls and events. On the Atari ST, RISC OS and the Amiga this is a desktop
' window; elsewhere it is drawn with characters. See WINDOW in the reference (F1).
OPTION EXPLICIT
DIM SHARED total

WINDOW main, "{name}", 0, 0, 38, 14
  MENU "File"
    MENUITEM clearItem, "Clear"
    MENUITEM quitItem, "Quit"
  LABEL heading, "Total: 0", 1, 0, 30
  LABEL l1, "Name", 1, 2
  TEXTBOX who, 8, 2, 16
  LISTBOX picks, 1, 4, 14, 4
  LABEL l2, "Amount", 18, 4
  SLIDER amount, 18, 5, 16
  CHECKBOX double, "Double", 18, 7
  BUTTON addBtn, "Add", 1, 10
  BUTTON doneBtn, "Quit", 10, 10
  PROGRESS done, 1, 12, 33
END WINDOW

amount.MAX = 10
amount.VALUE = 3
done.VALUE = 40
who.TEXT = "Ann"
picks.ADD "Tea"
picks.ADD "Coffee"
picks.ADD "Cocoa"
picks.SELECTED = 2
ON CLICK addBtn CALL AddUp
ON CLICK doneBtn CALL Leave
ON CLICK quitItem CALL Leave
ON CLICK clearItem CALL ClearAll
SHOW main
WAIT EVENTS
END

SUB AddUp
  DIM amt
  amt = amount.VALUE
  IF double.CHECKED THEN amt = amt * 2
  total = total + amt
  heading.TEXT = "Total:" + STR$(total) + " for " + who.TEXT
END SUB

SUB ClearAll
  total = 0
  heading.TEXT = "Total: 0"
END SUB

SUB Leave
  QUIT
END SUB
