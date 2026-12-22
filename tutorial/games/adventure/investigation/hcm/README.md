# Edit an HCM case

1. Create **HCM (graphics)** for a machine with a graphical edition, or **HCM** for a text project.
   Build & Run and play *The Paper Sleeve* once.
2. In **Data**, open `assets/data/hcm.cmdata`. In `clues`, edit the first row to mention the
   distinctive shape of the sleeve. The six rows of each case follow the six room and visitor slots
   in the dossier. Keep each clue to three lines of 29 characters after word wrapping.
3. Save the table, choose **Export C** and rebuild. Visit the 1970s exhibit, press **E** and then **N**
   to check the revised wording appears in the dossier.
4. Open `assets/rules/hcm_rules.cmrules` from the Assets tree. Change `minutes` from 20 to 21, then choose
   **Export C**. Run the scripts in **Window → Editors → Tests** and check the recorded state.
   If you raise the budget further, add another gallery move to the closing-time script.
5. Open `assets/scenes/hcm_rooms.cmscene` to see which hotspots lead to other galleries and
   which give a dossier entry. Use **Validate** and **Export C** after editing the room links.

[Game manual and endings](../../../../../docs/games/types/adventure/investigation/hcm.md)
