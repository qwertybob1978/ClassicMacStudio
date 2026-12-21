using System.Text;

namespace ClassicMacIde.Core;

/// <summary>
/// The Standard Menus component: an Apple menu (About plus desk accessories),
/// an optional File menu with Quit (Cmd-Q) and an Edit menu (Cmd-Z/X/C/V) wired
/// to the dialog's text fields. Cmd-key equivalents work through <c>MenuKey</c>.
/// </summary>
public static partial class MacFormCodeGenerator
{
    private const int AppleMenuId = 128;
    private const int FileMenuId = 129;
    private const int EditMenuId = 130;
    private const int AboutAlertId = 650;

    private static DesignerNonVisualComponent? GetStandardMenus(
        IReadOnlyList<DesignerNonVisualComponent> components) =>
        components.FirstOrDefault(component => component.ComponentTypeId == "standard-menus");

    private static bool StandardMenuFlag(DesignerNonVisualComponent component, string key) =>
        !bool.TryParse(component.Properties.GetValueOrDefault(key), out var value) || value;

    private static string StandardMenuText(DesignerNonVisualComponent component, string key, string fallback)
    {
        var value = component.Properties.GetValueOrDefault(key);
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }

    private static void ValidateStandardMenus(IReadOnlyList<DesignerNonVisualComponent> components)
    {
        var menus = components.Where(component => component.ComponentTypeId == "standard-menus").ToArray();
        if (menus.Length > 1)
        {
            throw new ArgumentException(
                "A form can contain only one Standard Menus component.",
                nameof(components));
        }

        if (menus.Length == 1)
        {
            ValidateRezString(StandardMenuText(menus[0], "aboutName", "this application"), nameof(components));
            ValidateRezString(StandardMenuText(menus[0], "aboutMessage", "About."), nameof(components));
        }
    }

    private static void AppendStandardMenuResources(
        StringBuilder source,
        IReadOnlyList<DesignerNonVisualComponent> components)
    {
        if (GetStandardMenus(components) is not { } menus)
        {
            return;
        }

        var name = EscapeRezString(StandardMenuText(menus, "aboutName", "this application"));
        source.AppendLine($"resource 'MENU' ({AppleMenuId}) {{");
        source.AppendLine($"    {AppleMenuId}, textMenuProc, 0x7FFFFFFF, enabled, apple,");
        source.AppendLine("    {");
        source.AppendLine($"        \"About {name}\\0xC9\", noIcon, noKey, noMark, plain;");
        source.AppendLine("        \"-\", noIcon, noKey, noMark, plain");
        source.AppendLine("    }");
        source.AppendLine("};");
        source.AppendLine();
        if (StandardMenuFlag(menus, "fileMenu"))
        {
            source.AppendLine($"resource 'MENU' ({FileMenuId}) {{");
            source.AppendLine($"    {FileMenuId}, textMenuProc, 0x7FFFFFFF, enabled, \"File\",");
            source.AppendLine("    {");
            source.AppendLine("        \"Quit\", noIcon, \"Q\", noMark, plain");
            source.AppendLine("    }");
            source.AppendLine("};");
            source.AppendLine();
        }

        if (StandardMenuFlag(menus, "editMenu"))
        {
            source.AppendLine($"resource 'MENU' ({EditMenuId}) {{");
            source.AppendLine($"    {EditMenuId}, textMenuProc, 0x7FFFFFFF, enabled, \"Edit\",");
            source.AppendLine("    {");
            source.AppendLine("        \"Undo\", noIcon, \"Z\", noMark, plain;");
            source.AppendLine("        \"-\", noIcon, noKey, noMark, plain;");
            source.AppendLine("        \"Cut\", noIcon, \"X\", noMark, plain;");
            source.AppendLine("        \"Copy\", noIcon, \"C\", noMark, plain;");
            source.AppendLine("        \"Paste\", noIcon, \"V\", noMark, plain;");
            source.AppendLine("        \"Clear\", noIcon, noKey, noMark, plain");
            source.AppendLine("    }");
            source.AppendLine("};");
            source.AppendLine();
        }

        source.AppendLine($"resource 'ALRT' ({AboutAlertId}) {{");
        source.AppendLine("    { 60, 60, 170, 420 },");
        source.AppendLine($"    {AboutAlertId},");
        source.AppendLine("    {");
        source.AppendLine("        OK, visible, silent,");
        source.AppendLine("        OK, visible, silent,");
        source.AppendLine("        OK, visible, silent,");
        source.AppendLine("        OK, visible, silent");
        source.AppendLine("    },");
        source.AppendLine("    alertPositionMainScreen");
        source.AppendLine("};");
        source.AppendLine();
        source.AppendLine($"resource 'DITL' ({AboutAlertId}) {{");
        source.AppendLine("    {");
        source.AppendLine("        { 80, 290, 100, 350 }, Button { enabled, \"OK\" };");
        source.AppendLine("        { 10, 20, 42, 52 }, Icon { disabled, 1 };");
        source.AppendLine("        { 10, 70, 70, 350 }, StaticText { disabled, \"^0\" }");
        source.AppendLine("    }");
        source.AppendLine("};");
        source.AppendLine();
    }

    /// <summary>Inserts the standard menus; called before user menus so the Apple menu comes first.</summary>
    private static void AppendStandardMenuInstallation(
        StringBuilder source,
        IReadOnlyList<DesignerNonVisualComponent> components)
    {
        if (GetStandardMenus(components) is not { } menus)
        {
            return;
        }

        source.AppendLine($"    MenuHandle standardApple = GetMenu({AppleMenuId});");
        source.AppendLine("    if (standardApple != NULL)");
        source.AppendLine("    {");
        source.AppendLine("        AppendResMenu(standardApple, 'DRVR');");
        source.AppendLine("        InsertMenu(standardApple, 0);");
        source.AppendLine("    }");
        if (StandardMenuFlag(menus, "fileMenu"))
        {
            source.AppendLine($"    MenuHandle standardFile = GetMenu({FileMenuId});");
            source.AppendLine("    if (standardFile != NULL)");
            source.AppendLine("        InsertMenu(standardFile, 0);");
        }

        if (StandardMenuFlag(menus, "editMenu"))
        {
            source.AppendLine($"    MenuHandle standardEdit = GetMenu({EditMenuId});");
            source.AppendLine("    if (standardEdit != NULL)");
            source.AppendLine("    {");
            source.AppendLine("        DisableItem(standardEdit, 1);");
            source.AppendLine("        InsertMenu(standardEdit, 0);");
            source.AppendLine("    }");
        }

        source.AppendLine("    DrawMenuBar();");
    }

    /// <summary>
    /// Emits <c>HandleDesignerMenuChoice</c>: dispatches a menu choice (from the menu bar,
    /// a Cmd key or a test request) to the standard menus and to Menu Item components.
    /// Returns 1 when the choice was handled.
    /// </summary>
    private static void AppendMenuChoiceHandler(
        StringBuilder source,
        IReadOnlyList<DesignerNonVisualComponent> components,
        DesignerNonVisualComponentRegistry componentRegistry)
    {
        var standard = GetStandardMenus(components);
        if (standard is not null && StandardMenuFlag(standard, "editMenu"))
        {
            source.AppendLine("/* Applies an Edit menu command (3 Cut, 4 Copy, 5 Paste, 6 Clear) to the dialog's active text field. */");
            source.AppendLine("static void MacStudioDialogCopy(TEHandle text)");
            source.AppendLine("{");
            source.AppendLine("    long start = (*text)->selStart;");
            source.AppendLine("    long end = (*text)->selEnd;");
            source.AppendLine("    if (end <= start)");
            source.AppendLine("        return;");
            source.AppendLine("    HLock((*text)->hText);");
            source.AppendLine("    if (ZeroScrap() == noErr)");
            source.AppendLine("        PutScrap(end - start, 'TEXT', *(*text)->hText + start);");
            source.AppendLine("    HUnlock((*text)->hText);");
            source.AppendLine("}");
            source.AppendLine();
            source.AppendLine("static void MacStudioDialogEdit(DialogPtr dialog, short command)");
            source.AppendLine("{");
            source.AppendLine("    TEHandle text = ((DialogPeek)dialog)->textH;");
            source.AppendLine("    if (text == NULL)");
            source.AppendLine("        return;");
            source.AppendLine("    switch (command)");
            source.AppendLine("    {");
            source.AppendLine("        case 3:");
            source.AppendLine("            MacStudioDialogCopy(text);");
            source.AppendLine("            TEDelete(text);");
            source.AppendLine("            break;");
            source.AppendLine("        case 4:");
            source.AppendLine("            MacStudioDialogCopy(text);");
            source.AppendLine("            break;");
            source.AppendLine("        case 5:");
            source.AppendLine("        {");
            source.AppendLine("            long offset;");
            source.AppendLine("            Handle scrap = NewHandle(0);");
            source.AppendLine("            long length;");
            source.AppendLine("            if (scrap == NULL)");
            source.AppendLine("                break;");
            source.AppendLine("            length = GetScrap(scrap, 'TEXT', &offset);");
            source.AppendLine("            if (length > 0)");
            source.AppendLine("            {");
            source.AppendLine("                HLock(scrap);");
            source.AppendLine("                TEDelete(text);");
            source.AppendLine("                TEInsert(*scrap, length, text);");
            source.AppendLine("                HUnlock(scrap);");
            source.AppendLine("            }");
            source.AppendLine("            DisposeHandle(scrap);");
            source.AppendLine("            break;");
            source.AppendLine("        }");
            source.AppendLine("        case 6:");
            source.AppendLine("            TEDelete(text);");
            source.AppendLine("            break;");
            source.AppendLine("        default:");
            source.AppendLine("            break;");
            source.AppendLine("    }");
            source.AppendLine("}");
            source.AppendLine();
        }
        source.AppendLine(
            "static int HandleDesignerMenuChoice(DialogPtr dialog, short menuId, short menuItem, int *formRunning)");
        source.AppendLine("{");
        source.AppendLine("    (void)dialog;");
        source.AppendLine("    (void)menuItem;");
        source.AppendLine("    (void)formRunning;");
        source.AppendLine("    switch (menuId)");
        source.AppendLine("    {");
        if (standard is not null)
        {
            var aboutMessage = EscapeCString(StandardMenuText(standard, "aboutMessage", "About."));
            source.AppendLine($"        case {AppleMenuId}:");
            source.AppendLine("            if (menuItem == 1)");
            source.AppendLine("            {");
            source.AppendLine("                if (!gTestSession)");
            source.AppendLine("                {");
            source.AppendLine($"                    ParamText(\"\\p{aboutMessage}\", \"\\p\", \"\\p\", \"\\p\");");
            source.AppendLine($"                    NoteAlert({AboutAlertId}, NULL);");
            source.AppendLine("                }");
            source.AppendLine("                return 1;");
            source.AppendLine("            }");
            source.AppendLine("            if (menuItem > 2 && !gTestSession)");
            source.AppendLine("            {");
            source.AppendLine("                Str255 accessoryName;");
            source.AppendLine($"                GetMenuItemText(GetMenuHandle({AppleMenuId}), menuItem, accessoryName);");
            source.AppendLine("                OpenDeskAcc(accessoryName);");
            source.AppendLine("                return 1;");
            source.AppendLine("            }");
            source.AppendLine("            return 0;");
            if (StandardMenuFlag(standard, "fileMenu"))
            {
                source.AppendLine($"        case {FileMenuId}:");
                source.AppendLine("            if (menuItem == 1)");
                source.AppendLine("            {");
                source.AppendLine("                *formRunning = 0;");
                source.AppendLine("                return 1;");
                source.AppendLine("            }");
                source.AppendLine("            return 0;");
            }

            if (StandardMenuFlag(standard, "editMenu"))
            {
                source.AppendLine($"        case {EditMenuId}:");
                source.AppendLine("            if (!gTestSession && SystemEdit(menuItem - 1))");
                source.AppendLine("                return 1;");
                source.AppendLine("            switch (menuItem)");
                source.AppendLine("            {");
                source.AppendLine("                case 3:");
                source.AppendLine("                    MacStudioDialogEdit(dialog, 3);");
                source.AppendLine("                    return 1;");
                source.AppendLine("                case 4:");
                source.AppendLine("                    MacStudioDialogEdit(dialog, 4);");
                source.AppendLine("                    return 1;");
                source.AppendLine("                case 5:");
                source.AppendLine("                    MacStudioDialogEdit(dialog, 5);");
                source.AppendLine("                    return 1;");
                source.AppendLine("                case 6:");
                source.AppendLine("                    MacStudioDialogEdit(dialog, 6);");
                source.AppendLine("                    return 1;");
                source.AppendLine("                default:");
                source.AppendLine("                    return 0;");
                source.AppendLine("            }");
            }
        }

        foreach (var menu in GetGeneratedMenus(components))
        {
            source.AppendLine($"        case {menu.ResourceId}:");
            source.AppendLine("            switch (menuItem)");
            source.AppendLine("            {");
            foreach (var (component, componentIndex, itemIndex) in menu.Items.Select(
                         (item, index) => (item.Component, item.ComponentIndex, ItemIndex: index + 1)))
            {
                if (!bool.TryParse(component.Properties.GetValueOrDefault("enabled"), out var enabled) || !enabled)
                {
                    continue;
                }

                var definition = componentRegistry.GetRequired(component.ComponentTypeId);
                var clickEventIndex = definition.Events.ToList()
                    .FindIndex(eventDefinition => eventDefinition.Id == "OnClick");
                if (clickEventIndex < 0 || !component.Events.ContainsKey("OnClick"))
                {
                    continue;
                }

                source.AppendLine($"                case {itemIndex}:");
                source.AppendLine(
                    $"                    DispatchNonVisualComponentEvent(dialog, {componentIndex}, {clickEventIndex + 1});");
                source.AppendLine("                    return 1;");
            }

            source.AppendLine("                default:");
            source.AppendLine("                    return 0;");
            source.AppendLine("            }");
        }

        source.AppendLine("        default:");
        source.AppendLine("            return 0;");
        source.AppendLine("    }");
        source.AppendLine("}");
        source.AppendLine();
    }
}
