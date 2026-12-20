using System.Text.Json.Nodes;
using ClassicMacIde.Core;

namespace ClassicMacIde.Mcp;

/// <summary>
/// Tools that edit a .cmideproj file on disk. Every edit goes through
/// <see cref="ClassicMacProjectEditor"/>, so it is validated like a normal project load,
/// and a failed edit leaves the file untouched. An older-schema file is backed up once
/// by the serializer. The IDE shows external edits after a reload.
/// </summary>
public static class McpEditTools
{
    private static readonly ClassicMacProjectEditor Editor = new();

    public static IReadOnlyList<McpTool> Create() =>
    [
        new("add_control",
            "Add a widget to the form (ID is generated unless given). Returns the new control ID. Edits the project file.",
            Object([("path", "string", "Full path to a .cmideproj file"), ("widget", "string", "Widget type ID from list_widgets"),
                ("x", "number", "Left edge in target pixels"), ("y", "number", "Top edge in target pixels"),
                ("text", "string", "Initial text (optional)"), ("id", "string", "Control ID (optional)")],
                "path", "widget", "x", "y"),
            args => Edit(args, (project, _) =>
            {
                var (changed, id) = Editor.AddControl(
                    project, Str(args, "widget"), Num(args, "x"), Num(args, "y"), OptStr(args, "text"), OptStr(args, "id"));
                return (changed, $"Added control '{id}'.");
            }), Mutates: true),
        new("update_control",
            "Change a control: text, position, size, widget properties (object name->value) and event handlers (object eventId->handler name; empty string clears). Edits the project file.",
            Object([("path", "string", "Full path to a .cmideproj file"), ("id", "string", "Control ID"),
                ("text", "string", "New text"), ("x", "number", "Left"), ("y", "number", "Top"),
                ("width", "number", "Width"), ("height", "number", "Height"),
                ("properties", "object", "Widget property values by property ID"),
                ("events", "object", "Handler names by event ID")],
                "path", "id"),
            args => Edit(args, (project, editor) =>
            {
                var id = Str(args, "id");
                if (OptStr(args, "text") is { } text)
                {
                    project = editor.SetControlText(project, id, text);
                }

                if (args["x"] is not null || args["y"] is not null || args["width"] is not null || args["height"] is not null)
                {
                    project = editor.SetControlGeometry(project, id, OptNum(args, "x"), OptNum(args, "y"), OptNum(args, "width"), OptNum(args, "height"));
                }

                foreach (var (name, value) in Pairs(args, "properties"))
                {
                    project = editor.SetControlProperty(project, id, name, value);
                }

                foreach (var (eventId, handler) in Pairs(args, "events"))
                {
                    project = editor.SetControlEvent(project, id, eventId, handler);
                }

                return (project, $"Updated control '{id}'.");
            }), Mutates: true),
        new("remove_control", "Remove a control from the form. Edits the project file.",
            Object([("path", "string", "Full path to a .cmideproj file"), ("id", "string", "Control ID")], "path", "id"),
            args => Edit(args, (project, editor) => (editor.RemoveControl(project, Str(args, "id")), "Removed control."))
            , Mutates: true),
        new("add_component",
            "Add a nonvisual component (see list_components). Returns the new component ID. Edits the project file.",
            Object([("path", "string", "Full path to a .cmideproj file"), ("component", "string", "Component type ID"),
                ("id", "string", "Component ID, a C identifier (optional)")], "path", "component"),
            args => Edit(args, (project, editor) =>
            {
                var (changed, id) = editor.AddComponent(project, Str(args, "component"), OptStr(args, "id"));
                return (changed, $"Added component '{id}'.");
            }), Mutates: true),
        new("update_component",
            "Change a component's properties (object name->value) and event handlers (object eventId->handler name). Edits the project file.",
            Object([("path", "string", "Full path to a .cmideproj file"), ("id", "string", "Component ID"),
                ("properties", "object", "Property values by property ID"), ("events", "object", "Handler names by event ID")],
                "path", "id"),
            args => Edit(args, (project, editor) =>
            {
                var id = Str(args, "id");
                foreach (var (name, value) in Pairs(args, "properties"))
                {
                    project = editor.SetComponentProperty(project, id, name, value);
                }

                foreach (var (eventId, handler) in Pairs(args, "events"))
                {
                    project = editor.SetComponentEvent(project, id, eventId, handler);
                }

                return (project, $"Updated component '{id}'.");
            }), Mutates: true),
        new("remove_component", "Remove a nonvisual component. Edits the project file.",
            Object([("path", "string", "Full path to a .cmideproj file"), ("id", "string", "Component ID")], "path", "id"),
            args => Edit(args, (project, editor) => (editor.RemoveComponent(project, Str(args, "id")), "Removed component."))
            , Mutates: true),
        new("set_form_title", "Change the window title of the form. Edits the project file.",
            Object([("path", "string", "Full path to a .cmideproj file"), ("title", "string", "New title")], "path", "title"),
            args => Edit(args, (project, editor) => (editor.SetFormTitle(project, Str(args, "title")), "Form title changed."))
            , Mutates: true),
        new("generate_sources",
            "Write the generated designer_form.c/.h/.r and CMakeLists.txt into the project's src folder (user files main.c and user_events.c are created only when missing).",
            Object([("path", "string", "Full path to a .cmideproj file")], "path"),
            GenerateSources, Mutates: true),
    ];

    private static string Edit(
        JsonObject args,
        Func<ClassicMacProject, ClassicMacProjectEditor, (ClassicMacProject Project, string Message)> change)
    {
        var path = McpTools.ProjectPath(args);
        var project = McpTools.Load(path);
        try
        {
            var (changed, message) = change(project, Editor);
            ClassicMacProjectSerializer.Save(path, changed);
            return $"{message} Project now has {changed.Controls.Count} control(s) and {changed.Components.Count} component(s).";
        }
        catch (Exception error) when (error is ArgumentException or KeyNotFoundException or InvalidOperationException)
        {
            throw new McpToolException(error.Message);
        }
    }

    private static string GenerateSources(JsonObject args)
    {
        var path = McpTools.ProjectPath(args);
        var project = McpTools.Load(path);
        var source = Path.Combine(Path.GetDirectoryName(path)!, "src");
        try
        {
            var generated = MacProjectSourceWriter.Write(
                project, source, "DesignerForm",
                ClassicMacWidgetCatalog.CreateRegistry(), ClassicMacNonVisualComponentCatalog.CreateRegistry());
            MacProjectSourceWriter.EnsureUserSourceFiles(source);
            return $"Generated sources in {source} ({generated.CSource.Length} bytes of C).";
        }
        catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException)
        {
            throw new McpToolException(error.Message);
        }
    }

    private static JsonObject Object((string Name, string Type, string Description)[] properties, params string[] required)
    {
        var props = new JsonObject();
        foreach (var (name, type, description) in properties)
        {
            props[name] = new JsonObject { ["type"] = type, ["description"] = description };
        }

        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = props,
            ["required"] = new JsonArray(required.Select(name => (JsonNode)name).ToArray()),
        };
    }

    private static string Str(JsonObject args, string name) => McpTools.RequiredString(args, name);

    private static string? OptStr(JsonObject args, string name) =>
        args[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static double? OptNum(JsonObject args, string name) =>
        args[name] is JsonValue value && value.TryGetValue<double>(out var number) ? number : null;

    private static double Num(JsonObject args, string name) =>
        OptNum(args, name) ?? throw new McpToolException($"The '{name}' argument is required and must be a number.");

    private static IEnumerable<(string Name, string Value)> Pairs(JsonObject args, string name) =>
        args[name] is JsonObject map
            ? map.Select(pair => (pair.Key, pair.Value?.ToString() ?? string.Empty))
            : [];
}
