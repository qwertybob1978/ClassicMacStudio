using System.Text;

namespace ClassicMacIde.Core;

public static partial class MacFormCodeGenerator
{
    private const int AlertResourceBase = 700;

    private static IReadOnlyList<(DesignerNonVisualComponent Component, int ResourceId)> GetAlerts(
        IReadOnlyList<DesignerNonVisualComponent> components) =>
        components
            .Where(component => component.ComponentTypeId == "alert")
            .Select((component, index) => (component, AlertResourceBase + index))
            .ToArray();

    private static string AlertKind(DesignerNonVisualComponent component) =>
        component.Properties.GetValueOrDefault("kind") ?? "Note";

    private static bool AlertHasCancel(DesignerNonVisualComponent component) =>
        (component.Properties.GetValueOrDefault("buttons") ?? "Ok") == "OkCancel";

    /// <summary>Validates alert components; called from <see cref="Generate"/>.</summary>
    private static void ValidateAlerts(IReadOnlyList<DesignerNonVisualComponent> components)
    {
        foreach (var (component, _) in GetAlerts(components))
        {
            var message = component.Properties.GetValueOrDefault("message") ?? string.Empty;
            ValidateRezString(message, nameof(components));
            if (message.Length == 0)
            {
                throw new ArgumentException(
                    $"Alert component '{component.Id}' requires a message.",
                    nameof(components));
            }
        }
    }

    private static void AppendAlertResources(
        StringBuilder source,
        IReadOnlyList<DesignerNonVisualComponent> components)
    {
        foreach (var (component, id) in GetAlerts(components))
        {
            var icon = AlertKind(component) switch
            {
                "Stop" => 0,
                "Caution" => 2,
                _ => 1,
            };
            var cancel = AlertHasCancel(component);
            source.AppendLine($"resource 'ALRT' ({id}) {{");
            source.AppendLine("    { 60, 60, 170, 420 },");
            source.AppendLine($"    {id},");
            source.AppendLine("    {");
            source.AppendLine("        OK, visible, silent,");
            source.AppendLine("        OK, visible, silent,");
            source.AppendLine("        OK, visible, silent,");
            source.AppendLine("        OK, visible, silent");
            source.AppendLine("    },");
            source.AppendLine("    alertPositionMainScreen");
            source.AppendLine("};");
            source.AppendLine();
            source.AppendLine($"resource 'DITL' ({id}) {{");
            source.AppendLine("    {");
            source.AppendLine(
                $"        {{ 80, {(cancel ? 190 : 290)}, 100, {(cancel ? 260 : 350)} }}, Button {{ enabled, \"OK\" }};");
            if (cancel)
            {
                source.AppendLine("        { 80, 280, 100, 350 }, Button { enabled, \"Cancel\" };");
            }

            source.AppendLine($"        {{ 10, 20, 42, 52 }}, Icon {{ disabled, {icon} }};");
            source.AppendLine("        { 10, 70, 70, 350 }, StaticText { disabled, \"^0\" }");
            source.AppendLine("    }");
            source.AppendLine("};");
            source.AppendLine();
        }
    }

    private static void AppendAlertDeclarations(
        StringBuilder source,
        IReadOnlyList<DesignerNonVisualComponent> components)
    {
        foreach (var (component, _) in GetAlerts(components))
        {
            var cancel = AlertHasCancel(component);
            source.AppendLine(
                $"/** Shows alert '{component.Id}'. Pass NULL to use its designed message. " +
                $"Returns 1 for OK{(cancel ? " or 2 for Cancel" : string.Empty)}, or a negative error. */");
            source.AppendLine(
                $"short MacStudioAlertShow{component.Id}(const char *message);");
        }

        if (GetAlerts(components).Count > 0)
        {
            source.AppendLine();
        }
    }

    private static void AppendAlertFunctions(
        StringBuilder source,
        IReadOnlyList<DesignerNonVisualComponent> components)
    {
        foreach (var (component, id) in GetAlerts(components))
        {
            var call = AlertKind(component) switch
            {
                "Stop" => "StopAlert",
                "Caution" => "CautionAlert",
                _ => "NoteAlert",
            };
            var message = EscapeRezString(component.Properties.GetValueOrDefault("message") ?? string.Empty);
            source.AppendLine(
                $"short MacStudioAlertShow{component.Id}(const char *message)");
            source.AppendLine("{");
            source.AppendLine("    Str255 text;");
            source.AppendLine("    size_t length;");
            source.AppendLine("    short item;");
            source.AppendLine($"    if (message == NULL)");
            source.AppendLine($"        message = \"{message}\";");
            source.AppendLine("    /* An automated Build & Test run answers the default button instead of waiting for a person. */");
            source.AppendLine("    if (gTestSession)");
            source.AppendLine("        return 1;");
            source.AppendLine("    length = strlen(message);");
            source.AppendLine("    if (length > 255)");
            source.AppendLine("        length = 255;");
            source.AppendLine("    text[0] = (unsigned char)length;");
            source.AppendLine("    memcpy(text + 1, message, length);");
            source.AppendLine("    ParamText(text, \"\\p\", \"\\p\", \"\\p\");");
            source.AppendLine($"    item = {call}({id}, NULL);");
            source.AppendLine("    return item;");
            source.AppendLine("}");
            source.AppendLine();
        }
    }
}
