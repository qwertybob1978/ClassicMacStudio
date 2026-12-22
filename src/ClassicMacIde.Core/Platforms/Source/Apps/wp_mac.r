/* Resources of the word processor: the Find and Replace dialog and the About alert. */
#include "Types.r"
#include "Dialogs.r"

resource 'DLOG' (128, "Find") {
    {70, 60, 190, 400},
    dBoxProc,
    invisible,
    noGoAway,
    0x0,
    128,
    "",
    centerMainScreen
};

resource 'DITL' (128) {
    {
        {88, 262, 108, 330}, Button { enabled, "Find" },
        {88, 186, 108, 254}, Button { enabled, "Replace" },
        {88, 100, 108, 178}, Button { enabled, "Replace All" },
        {88, 10, 108, 78}, Button { enabled, "Cancel" },
        {12, 10, 28, 84}, StaticText { disabled, "Find:" },
        {10, 88, 28, 330}, EditText { enabled, "" },
        {40, 10, 56, 84}, StaticText { disabled, "Replace with:" },
        {38, 88, 56, 330}, EditText { enabled, "" },
        {64, 10, 80, 330}, CheckBox { enabled, "Ignore case" }
    }
};

resource 'ALRT' (129, "About") {
    {70, 80, 200, 420},
    129,
    {
        OK, visible, silent,
        OK, visible, silent,
        OK, visible, silent,
        OK, visible, silent
    },
    centerMainScreen
};

resource 'DITL' (129) {
    {
        {96, 130, 116, 210}, Button { enabled, "OK" },
        {10, 70, 90, 330}, StaticText { disabled,
            "Word Processor\nA ClassicMacStudio example.\nTextEdit styles, Standard File, find and replace." }
    }
};

resource 'ALRT' (130, "Save changes") {
    {70, 80, 190, 440},
    130,
    {
        OK, visible, silent,
        OK, visible, silent,
        OK, visible, silent,
        OK, visible, silent
    },
    centerMainScreen
};

resource 'DITL' (130) {
    {
        {88, 270, 108, 340}, Button { enabled, "Save" },
        {88, 180, 108, 250}, Button { enabled, "Cancel" },
        {88, 20, 108, 130}, Button { enabled, "Don't Save" },
        {10, 70, 80, 340}, StaticText { disabled, "Save changes to this document before you continue?" }
    }
};
