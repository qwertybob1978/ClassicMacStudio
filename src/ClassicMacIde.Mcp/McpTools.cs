using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ClassicMacIde.Core;

namespace ClassicMacIde.Mcp;

/// <summary>
/// The tool set. The tools here are read-only; editing tools live in <see cref="McpEditTools"/>.
/// </summary>
public static class McpTools
{
    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };

    public static IReadOnlyList<McpTool> Create(string? toolboxIndexPath = null, bool includeEditing = true)
    {
        var tools = CreateReadOnly(toolboxIndexPath);
        return includeEditing ? [.. tools, .. McpEditTools.Create(), .. McpBridgeTools.Create()] : tools;
    }

    private static IReadOnlyList<McpTool> CreateReadOnly(string? toolboxIndexPath)
    {
        toolboxIndexPath ??= Path.Combine(
            Path.GetDirectoryName(ClassicMacIdeSettingsStore.DefaultPath())!, "toolbox-index.json");
        return
        [
            new(
                "list_widgets",
                "List the visual widgets the designer can place (ID, name, category, default size, properties, events).",
                Schema(),
                _ => Json(ClassicMacWidgetCatalog.CreateRegistry().Definitions.Select(definition => new
                {
                    id = definition.Id,
                    name = definition.DisplayName,
                    category = definition.Category.ToString(),
                    defaultWidth = definition.DefaultWidth,
                    defaultHeight = definition.DefaultHeight,
                    interactive = definition.IsInteractive,
                    properties = definition.Properties.Select(p => new { id = p.Id, name = p.DisplayName, defaultValue = p.DefaultValue }),
                    events = definition.Events.Select(e => e.Id),
                }))),
            new(
                "list_components",
                "List the nonvisual components (Standard File, Menu Item, Serial Port, Protocol Transfer, Alert, Timer) with their properties and events.",
                Schema(),
                _ => Json(ClassicMacNonVisualComponentCatalog.CreateRegistry().Definitions.Select(definition => new
                {
                    id = definition.Id,
                    name = definition.DisplayName,
                    category = definition.Category.ToString(),
                    properties = definition.Properties.Select(p => new { id = p.Id, name = p.DisplayName, defaultValue = p.DefaultValue, options = p.Options }),
                    events = definition.Events.Select(e => e.Id),
                }))),
            new(
                "list_target_profiles",
                "List the Macintosh target profiles: screen size, color depth, architecture, verification state, and which emulators can run them.",
                Schema(),
                _ => Json(MacTargetProfiles.All.Select(profile => new
                {
                    id = profile.Id,
                    name = profile.DisplayName,
                    width = profile.ScreenWidth,
                    height = profile.ScreenHeight,
                    mode = profile.ModeDescription,
                    verification = profile.VerificationDescription,
                    emulators = profile.SupportedEmulators.Select(e => e.ToString()),
                    buildAndTest = profile.SupportsBuildAndTest,
                    canBuild = profile.CanBuild,
                }))),
            new(
                "read_project",
                "Read a .cmideproj file and summarize it: target, form, controls with bounds and event handlers, components, and application settings.",
                Schema(("path", "Full path to a .cmideproj file")),
                ReadProject),
            new(
                "validate_project",
                "Load a project and run the real code generator in memory (nothing is written). Reports the first validation or generation error, or the sizes of the generated files.",
                Schema(("path", "Full path to a .cmideproj file")),
                ValidateProject),
            new(
                "check_code",
                "Run the classic-Mac advisor over the project's C files in its src folder (Pascal-string misuse, endless loops that never yield, console I/O, over-long Pascal literals).",
                Schema(("path", "Full path to a .cmideproj file")),
                CheckCode),
            new(
                "toolbox_lookup",
                "Look up Macintosh Toolbox functions by name prefix or substring. Returns signatures and trap numbers from the Retro68 headers (needs the IDE's toolbox index, built the first time code completion is used).",
                Schema(("query", "Function name or part of it, at least 2 characters")),
                args => ToolboxLookup(args, toolboxIndexPath)),
            new(
                "get_guidelines",
                "Return the rules to follow when writing C for generated classic Mac projects (Pascal strings, events, generated accessors, memory).",
                Schema(),
                _ => Guidelines),
        ];
    }

    internal static JsonObject Schema(params (string Name, string Description)[] required)
    {
        var properties = new JsonObject();
        var names = new JsonArray();
        foreach (var (name, description) in required)
        {
            properties[name] = new JsonObject { ["type"] = "string", ["description"] = description };
            names.Add(name);
        }

        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = names,
        };
    }

    internal static string Json(object value) => JsonSerializer.Serialize(value, Pretty);

    internal static string RequiredString(JsonObject args, string name)
    {
        var value = args[name]?.GetValue<string>();
        return string.IsNullOrWhiteSpace(value)
            ? throw new McpToolException($"The '{name}' argument is required.")
            : value;
    }

    internal static string ProjectPath(JsonObject args)
    {
        var path = Path.GetFullPath(RequiredString(args, "path"));
        if (!path.EndsWith(".cmideproj", StringComparison.OrdinalIgnoreCase))
        {
            throw new McpToolException("The path must name a .cmideproj file.");
        }

        return File.Exists(path) ? path : throw new McpToolException($"File not found: {path}");
    }

    internal static ClassicMacProject Load(string path)
    {
        try
        {
            return ClassicMacProjectSerializer.Load(
                path, ClassicMacIde.Core.Platforms.Source.MacLvglForm.RegistryForProjectJson(File.ReadAllText(path)));
        }
        catch (Exception error) when (
            error is InvalidDataException or NotSupportedException or ArgumentException or
                KeyNotFoundException or JsonException or IOException)
        {
            throw new McpToolException($"Could not load the project: {error.Message}");
        }
    }

    private static string ReadProject(JsonObject args)
    {
        var project = Load(ProjectPath(args));
        return Json(new
        {
            name = project.Name,
            target = project.TargetProfileId,
            formTitle = project.FormTitle,
            formType = project.FormTypeName,
            applicationInfo = project.ApplicationInfo,
            controls = project.Controls.Select(control => new
            {
                id = control.Id,
                type = control.WidgetTypeId,
                text = control.Text,
                x = control.X,
                y = control.Y,
                width = control.Width,
                height = control.Height,
                events = control.Events,
            }),
            components = project.Components.Select(component => new
            {
                id = component.Id,
                type = component.ComponentTypeId,
                properties = component.Properties,
                events = component.Events,
            }),
        });
    }

    private static string ValidateProject(JsonObject args)
    {
        var project = Load(ProjectPath(args));
        var profile = MacTargetProfiles.All.Single(p => p.Id == project.TargetProfileId);
        try
        {
            var generated = MacFormCodeGenerator.Generate(
                profile,
                "DesignerForm",
                project.FormTitle,
                project.FormTypeName,
                project.Controls.ToArray(),
                ClassicMacWidgetCatalog.CreateRegistry(),
                project.Components.ToArray(),
                ClassicMacNonVisualComponentCatalog.CreateRegistry(),
                project.FormProperties,
                project.ApplicationInfo);
            return Json(new
            {
                valid = true,
                generated = new
                {
                    designer_form_c = generated.CSource.Length,
                    designer_form_h = generated.HeaderSource.Length,
                    designer_form_r = generated.ResourceSource.Length,
                },
            });
        }
        catch (ArgumentException error)
        {
            return Json(new { valid = false, error = error.Message });
        }
    }

    private static string CheckCode(JsonObject args)
    {
        var path = ProjectPath(args);
        var source = Path.Combine(Path.GetDirectoryName(path)!, "src");
        if (!Directory.Exists(source))
        {
            return Json(new { files = 0, advice = Array.Empty<object>() });
        }

        var files = Directory.GetFiles(source, "*.c")
            .Where(file => !Path.GetFileName(file).StartsWith("designer_form", StringComparison.OrdinalIgnoreCase))
            .OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return Json(new
        {
            files = files.Length,
            advice = files
                .SelectMany(file => MacAdvisor.Analyze(file, File.ReadAllText(file)))
                .Select(item => new
                {
                    file = item.File,
                    line = item.Line,
                    severity = item.Severity.ToString(),
                    rule = item.RuleId,
                    message = item.Message,
                }),
        });
    }

    private static string ToolboxLookup(JsonObject args, string indexPath)
    {
        var query = RequiredString(args, "query").Trim();
        if (query.Length < 2)
        {
            throw new McpToolException("The query needs at least 2 characters.");
        }

        var index = ToolboxIndexParser.Load(indexPath);
        if (index is null || index.Count == 0)
        {
            return "The Toolbox index has not been built yet. Open ClassicMacStudio, open a C file and press " +
                "Ctrl+Space once; the index is then saved and this tool can use it.";
        }

        var matches = index
            .Where(function => function.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderBy(function => function.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(function => function.Name.Length)
            .Take(20)
            .Select(function => new { name = function.Name, signature = function.Signature, trap = function.Trap })
            .ToArray();
        return matches.Length == 0 ? $"No Toolbox function matches '{query}'." : Json(matches);
    }

    public const string Guidelines =
        """
        Writing C for ClassicMacStudio projects (Retro68, 68k Macintosh):

        - Edit only src/main.c and src/user_events.c. designer_form.c/.h/.r and CMakeLists.txt are
          generated and overwritten; never edit them.
        - Controls are addressed by stable ID through generated accessors declared in designer_form.h,
          for example MacStudioSetControlStatusTextText(form, "\pReady") and
          MacStudioGetControlNoteTextText(form, text).
        - Text is a Pascal string: first byte is the length. A C literal needs a leading \p
          ("\pHello"). Limit 255 characters. Use text[0] = length; do not pass C strings.
        - Bind events in the designer; handlers have the form void Name(FormType form, short item).
        - Do not block: a loop that never calls WaitNextEvent freezes the Mac. Use a Timer component
          (MacStudioTimerStart<Name>) for periodic work.
        - There is no console. printf output is lost; use MacStudioDebugLog or show text in a control.
        - Show messages with an Alert component: MacStudioAlertShow<Name>(NULL) returns 1 (OK) or 2 (Cancel).
        - Memory is small (a Mac SE has 1-4 MB). Prefer stack or static buffers of modest size; check
          the Memory tab after a build against the SIZE partition (Application settings).
        - Handles can move: lock (HLock) before dereferencing across calls that may allocate.
        """;

    /// <summary>Builds the text content block returned by tools/call.</summary>
    internal static JsonObject TextResult(string text, bool isError = false)
    {
        var result = new JsonObject
        {
            ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text }),
        };
        if (isError)
        {
            result["isError"] = true;
        }

        return result;
    }

    internal static string Describe(IEnumerable<string> lines) =>
        new StringBuilder().AppendJoin('\n', lines).ToString();
}
