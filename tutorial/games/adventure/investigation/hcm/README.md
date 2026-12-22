# Edit an HCM case

1. Create **HCM (graphics)** for a machine with a graphical edition, or **HCM** for a text project.
   Build & Run and play *The Paper Sleeve* once: press **1** on the title, then explore the rooms.
2. In **Data**, open `assets/data/hcm.cmdata` and the `leads` table. Each row is one clue: the case number
   (`scenario`, 0 for *The Paper Sleeve*), the topic number and the text. Every case has 16 rows, one for
   each topic that carries a clue. Edit the `sleeves` row of case 0 (topic 1) to mention the distinctive shape
   of the sleeve. Keep each clue to four lines of 29 characters after word wrapping.
3. Save the table, choose **Export C** and rebuild. Visit the 1970s gallery, press **2** (Study the sleeves)
   and then **N** to check the revised wording appears in the notebook.
4. In the same file, open the one-row `tuning` table. Change `minutes` from 80 to 70, then choose
   **Export C**. Run the scripts in **Window -> Editors -> Tests** and check the recorded state.
   The closing-time script repeats travel until the clock is out, so it keeps working at any budget.
5. Open `assets/scenes/hcm_rooms.cmscene` to see the rooms, which hotspots lead to other rooms and which
   give a notebook entry. Add a topic to the shop: create an item, add a hotspot that takes it and put a
   row for it in `leads`. Use **Validate** and **Export C** after editing the room links.

[Game manual and endings](../../../../../docs/games/types/adventure/investigation/hcm.md)
