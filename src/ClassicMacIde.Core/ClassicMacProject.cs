using System.Text.Json;
using System.Text.Json.Nodes;

namespace ClassicMacIde.Core;

/// <summary>Defines the persisted, target-aware contents of a designer project.</summary>
public sealed record ClassicMacProject
{
    /// <summary>Creates a project snapshot with stable widget IDs and properties.</summary>
    public ClassicMacProject(
        string name,
        string targetProfileId,
        string formTitle,
        IEnumerable<DesignerControl> controls,
        string formTypeName = "MainForm",
        IEnumerable<DesignerNonVisualComponent>? components = null,
        MacFormProperties? formProperties = null,
        MacApplicationInfo? applicationInfo = null,
        string? platformId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        applicationInfo?.Validate();
        ArgumentException.ThrowIfNullOrWhiteSpace(targetProfileId);
        ArgumentException.ThrowIfNullOrWhiteSpace(formTitle);
        ArgumentNullException.ThrowIfNull(controls);
        ArgumentException.ThrowIfNullOrWhiteSpace(formTypeName);
        if (!ClassicMacCIdentifier.IsValid(formTypeName))
        {
            throw new ArgumentException(
                "Form type name must be a C identifier with at most 31 letters, digits, or underscores.",
                nameof(formTypeName));
        }

        Name = name;
        // The platform normally follows from the target profile.
        PlatformId = platformId ?? TargetProfileCatalog.Find(targetProfileId)?.PlatformId ?? DefaultPlatformId;
        ArgumentException.ThrowIfNullOrWhiteSpace(PlatformId);
        TargetProfileId = targetProfileId;
        FormTitle = formTitle;
        FormTypeName = formTypeName;
        FormProperties = formProperties ?? new MacFormProperties();
        ApplicationInfo = applicationInfo;
        Controls = Array.AsReadOnly(controls.ToArray());
        Components = Array.AsReadOnly(
            (components ?? Array.Empty<DesignerNonVisualComponent>()).ToArray());
    }

    /// <summary>The language of projects written in C, which is the default and is not stored.</summary>
    public const string CLanguage = "c";

    /// <summary>The language of RetroBASIC projects.</summary>
    public const string BasicLanguage = "retrobasic";

    /// <summary>Gets the programming language: <see cref="CLanguage"/> or <see cref="BasicLanguage"/>.</summary>
    public string Language { get; init; } = CLanguage;

    /// <summary>The platform used by projects that predate the platform id.</summary>
    public const string DefaultPlatformId = "mac";

    /// <summary>Gets the display name of the project.</summary>
    public string Name { get; }

    /// <summary>
    /// Gets the retro platform module that owns this project (see
    /// <c>RetroPlatformCatalog</c>). Files written before schema 4 are "mac".
    /// </summary>
    public string PlatformId { get; }

    /// <summary>Gets the selected target profile ID.</summary>
    public string TargetProfileId { get; }

    /// <summary>Gets the form's title-bar text.</summary>
    public string FormTitle { get; }

    /// <summary>Gets the C type name used for the main form handle.</summary>
    public string FormTypeName { get; }

    /// <summary>Gets the classic Macintosh form window attributes.</summary>
    public MacFormProperties FormProperties { get; }

    /// <summary>
    /// Gets the Finder identity and process settings, or null when the project
    /// uses the original defaults (no creator code, no <c>vers</c>).
    /// </summary>
    public MacApplicationInfo? ApplicationInfo { get; }

    /// <summary>Gets the project controls in designer order.</summary>
    public IReadOnlyList<DesignerControl> Controls { get; }

    /// <summary>Gets the project's nonvisual components in tray order.</summary>
    public IReadOnlyList<DesignerNonVisualComponent> Components { get; }
}

/// <summary>Reads and writes versioned JSON project definition files.</summary>
public static class ClassicMacProjectSerializer
{
    /// <summary>
    /// The schema version written by this IDE. History: 1 = original format;
    /// 2 = adds the <c>ide</c> stamp and the migration pipeline;
    /// 3 = adds the optional <c>applicationInfo</c> (Finder identity);
    /// 4 = adds <c>platformId</c> (modular platforms; older files are "mac").
    /// </summary>
    public const int CurrentSchemaVersion = 4;

    private const int OldestSupportedSchemaVersion = 1;
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    /// <summary>Serializes a project as a readable, versioned JSON document.</summary>
    public static string Serialize(ClassicMacProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        return JsonSerializer.Serialize(
            ProjectFileDocument.FromProject(project),
            SerializerOptions);
    }

    /// <summary>
    /// Deserializes and validates a project against the available profiles and widgets.
    /// </summary>
    public static ClassicMacProject Deserialize(
        string json,
        DesignerWidgetRegistry widgetRegistry,
        DesignerNonVisualComponentRegistry? componentRegistry = null) =>
        Deserialize(json, widgetRegistry, componentRegistry, dosSpreadsheet: false);

    private static ClassicMacProject Deserialize(
        string json,
        DesignerWidgetRegistry widgetRegistry,
        DesignerNonVisualComponentRegistry? componentRegistry,
        bool dosSpreadsheet)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        ArgumentNullException.ThrowIfNull(widgetRegistry);
        componentRegistry ??= ClassicMacNonVisualComponentCatalog.CreateRegistry();

        var document = JsonSerializer.Deserialize<ProjectFileDocument>(
            MigrateToCurrent(json),
            SerializerOptions) ??
            throw new InvalidDataException("The project document is empty.");

        var profile = TargetProfileCatalog.All.FirstOrDefault(
            item => item.Id == document.TargetProfileId) ??
            throw new InvalidDataException(
                $"Target profile '{document.TargetProfileId}' is not registered.");
        if (document.Controls is null)
        {
            throw new InvalidDataException("The project is missing its controls collection.");
        }

        var controls = document.Controls.Select(control =>
        {
            if (control is null ||
                string.IsNullOrWhiteSpace(control.Id) ||
                string.IsNullOrWhiteSpace(control.WidgetTypeId) ||
                control.Text is null)
            {
                throw new InvalidDataException("The project contains an incomplete control.");
            }

            var model = new DesignerControl(
                control.Id,
                control.WidgetTypeId,
                control.Text,
                control.X,
                control.Y,
                control.Width,
                control.Height,
                control.Properties,
                control.Events);
            widgetRegistry.ValidateControl(model);
            if (!model.FitsWithin(
                profile.IsFullScreen ? profile.ScreenWidth : profile.ScreenWidth - 50,
                profile.IsFullScreen ? profile.ScreenHeight : profile.ScreenHeight - 80))
            {
                throw new InvalidDataException(
                    $"Control '{model.Id}' is outside the target form bounds.");
            }

            return model;
        }).ToArray();
        var components = (document.Components ?? [])
            .Select(component =>
            {
                if (component is null ||
                    string.IsNullOrWhiteSpace(component.Id) ||
                    string.IsNullOrWhiteSpace(component.ComponentTypeId))
                {
                    throw new InvalidDataException(
                        "The project contains an incomplete nonvisual component.");
                }

                var model = new DesignerNonVisualComponent(
                    component.Id,
                    component.ComponentTypeId,
                    component.Properties,
                    component.Events);
                componentRegistry.ValidateComponent(model);
                return model;
            })
            .ToArray();

        if (string.IsNullOrWhiteSpace(document.Name) ||
            string.IsNullOrWhiteSpace(document.FormTitle))
        {
            throw new InvalidDataException("The project is missing its name or form title.");
        }

        var formTypeName = document.FormTypeName ?? "MainForm";
        if (!ClassicMacCIdentifier.IsValid(formTypeName))
        {
            throw new InvalidDataException("The project has an invalid form type name.");
        }

        var applicationInfo = document.ApplicationInfo;
        var formProperties = document.FormProperties ?? new MacFormProperties();
        if (dosSpreadsheet && profile.PlatformId == "dos-x86" && controls.Length == 0)
        {
            formProperties = formProperties with { ShowTitleBar = false };
        }
        try
        {
            formProperties.ValidateFor(profile);
        }
        catch (ArgumentException error)
        {
            throw new InvalidDataException(
                $"The project has invalid form properties: {error.Message}",
                error);
        }

        if (controls.Any(control =>
                !control.FitsWithin(
                    formProperties.GetClientWidth(profile),
                    formProperties.GetClientHeight(profile))))
        {
            throw new InvalidDataException(
                "A project control is outside the configured form bounds.");
        }

        if (controls.Select(control => control.Id).Distinct(StringComparer.Ordinal).Count() !=
            controls.Length)
        {
            throw new InvalidDataException("Control IDs must be unique within a project.");
        }
        var allIds = controls.Select(control => control.Id)
            .Concat(components.Select(component => component.Id))
            .ToArray();
        if (allIds.Distinct(StringComparer.Ordinal).Count() != allIds.Length)
        {
            throw new InvalidDataException(
                "Control and component IDs must be unique within a project.");
        }

        var duplicateSerialPort = components
            .Where(component => component.ComponentTypeId == "serial-port")
            .GroupBy(
                component => component.Properties.GetValueOrDefault("port") ?? "Modem",
                StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateSerialPort is not null)
        {
            throw new InvalidDataException(
                $"Only one serial component may be assigned to the {duplicateSerialPort.Key} port.");
        }

        var serialPortIds = components
            .Where(component => component.ComponentTypeId == "serial-port")
            .Select(component => component.Id)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var transfer in components.Where(
                     component => component.ComponentTypeId == "protocol-transfer"))
        {
            var serialPortId = transfer.Properties.GetValueOrDefault("serialPortId");
            if (!string.IsNullOrWhiteSpace(serialPortId) &&
                !serialPortIds.Contains(serialPortId))
            {
                throw new InvalidDataException(
                    $"Protocol component '{transfer.Id}' references unknown serial component '{serialPortId}'.");
            }
        }

        var platformId = string.IsNullOrWhiteSpace(document.PlatformId)
            ? profile.PlatformId
            : document.PlatformId;
        if (platformId != profile.PlatformId)
        {
            throw new InvalidDataException(
                $"Target profile '{profile.Id}' belongs to platform '{profile.PlatformId}', not '{platformId}'.");
        }

        return new ClassicMacProject(
            document.Name,
            profile.Id,
            document.FormTitle,
            controls,
            formTypeName,
            components,
            formProperties,
            applicationInfo,
            platformId)
        {
            Language = document.Language switch
            {
                null or "" or ClassicMacProject.CLanguage => ClassicMacProject.CLanguage,
                ClassicMacProject.BasicLanguage => ClassicMacProject.BasicLanguage,
                _ => throw new InvalidDataException($"The project language '{document.Language}' is not supported."),
            },
        };
    }

    /// <summary>
    /// Writes a project definition to a UTF-8 JSON file. When the existing
    /// file uses an older schema, it is first copied to
    /// <c>&lt;path&gt;.v&lt;n&gt;.bak</c> (once) so migration is never destructive.
    /// </summary>
    public static void Save(string path, ClassicMacProject project)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(project);
        BackUpOlderSchema(path);
        File.WriteAllText(path, Serialize(project));
    }

    /// <summary>Returns the <c>schemaVersion</c> of a project document, or 0 if absent.</summary>
    public static int DetectSchemaVersion(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        return JsonNode.Parse(json) is JsonObject root &&
            root["schemaVersion"] is JsonValue value &&
            value.TryGetValue<int>(out var version)
                ? version
                : 0;
    }

    private static void BackUpOlderSchema(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        int existing;
        try
        {
            existing = DetectSchemaVersion(File.ReadAllText(path));
        }
        catch (JsonException)
        {
            return;
        }

        if (existing is < OldestSupportedSchemaVersion || existing >= CurrentSchemaVersion)
        {
            return;
        }

        var backup = $"{path}.v{existing}.bak";
        if (!File.Exists(backup))
        {
            File.Copy(path, backup);
        }
    }

    /// <summary>
    /// Applies each schema migration in order and returns JSON at
    /// <see cref="CurrentSchemaVersion"/>. Newer or unknown versions are
    /// rejected with a message that names the problem.
    /// </summary>
    private static string MigrateToCurrent(string json)
    {
        JsonNode? node;
        try
        {
            node = JsonNode.Parse(json);
        }
        catch (JsonException error)
        {
            throw new InvalidDataException(
                $"The project file is not valid JSON: {error.Message}", error);
        }

        if (node is not JsonObject root)
        {
            throw new InvalidDataException("The project document is empty.");
        }

        var version = root["schemaVersion"] is JsonValue value &&
            value.TryGetValue<int>(out var parsed)
                ? parsed
                : 0;
        if (version > CurrentSchemaVersion)
        {
            throw new NotSupportedException(
                $"Project schema version {version} was written by a newer ClassicStudio " +
                $"(this version reads up to {CurrentSchemaVersion}).");
        }

        if (version < OldestSupportedSchemaVersion)
        {
            throw new NotSupportedException(
                $"Project schema version {version} is not supported.");
        }

        while (version < CurrentSchemaVersion)
        {
            // Each step upgrades exactly one version. Add a case when the
            // schema changes (for example 2 -> 3 for multiple forms).
            switch (version)
            {
                case 1:
                    // v1 -> v2: purely additive. The new "ide" stamp is
                    // written on the next save.
                    break;
                case 2:
                    // v2 -> v3: purely additive. "applicationInfo" is optional;
                    // when absent the original generator defaults apply.
                    break;
                case 3:
                    // v3 -> v4: files predate platform ids; the platform follows from the target profile.
                    // The loader infers the platform from the target profile when absent.
                    break;
                default:
                    throw new NotSupportedException(
                        $"No migration from project schema version {version}.");
            }

            version++;
            root["schemaVersion"] = version;
        }

        return root.ToJsonString();
    }

    private static string IdeStamp() =>
        "ClassicStudio " +
        (typeof(ClassicMacProjectSerializer).Assembly.GetName().Version?.ToString(3) ?? "0");

    /// <summary>
    /// Reads which platform a project file belongs to without loading it (the file's
    /// <c>platformId</c>, else the platform of its target profile, else "mac").
    /// </summary>
    public static string PeekPlatformId(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        using var document = System.Text.Json.JsonDocument.Parse(json);
        var root = document.RootElement;
        string? Read(string name)
        {
            foreach (var property in root.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase) &&
                    property.Value.ValueKind == System.Text.Json.JsonValueKind.String)
                {
                    return property.Value.GetString();
                }
            }

            return null;
        }

        var platform = Read("platformId");
        if (!string.IsNullOrWhiteSpace(platform))
        {
            return platform;
        }

        var profile = Read("targetProfileId");
        return (profile is null ? null : TargetProfileCatalog.Find(profile)?.PlatformId)
            ?? ClassicMacProject.DefaultPlatformId;
    }

    /// <summary>Loads and validates a project definition from a JSON file.</summary>
    public static ClassicMacProject Load(
        string path,
        DesignerWidgetRegistry widgetRegistry,
        DesignerNonVisualComponentRegistry? componentRegistry = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(widgetRegistry);
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var source = Platforms.GameWorkspace.ResolveSourceFolder(directory, "generated");
        return Deserialize(File.ReadAllText(path), widgetRegistry, componentRegistry,
            dosSpreadsheet: File.Exists(Path.Combine(directory, source, "ss_dos.c")));
    }

    private sealed class ProjectFileDocument
    {
        public int SchemaVersion { get; set; }

        /// <summary>Which IDE version last saved the file (informational).</summary>
        public string? Ide { get; set; }

        public string? Name { get; set; }

        public string? PlatformId { get; set; }

        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string? Language { get; set; }

        public string? TargetProfileId { get; set; }

        public string? FormTitle { get; set; }

        public string? FormTypeName { get; set; }

        public MacFormProperties? FormProperties { get; set; }

        public MacApplicationInfo? ApplicationInfo { get; set; }

        public List<ControlFileDocument?>? Controls { get; set; }

        public List<ComponentFileDocument?>? Components { get; set; }

        public static ProjectFileDocument FromProject(ClassicMacProject project) =>
            new()
            {
                SchemaVersion = CurrentSchemaVersion,
                Ide = IdeStamp(),
                Name = project.Name,
                PlatformId = project.PlatformId,
                Language = project.Language == ClassicMacProject.CLanguage ? null : project.Language,
                TargetProfileId = project.TargetProfileId,
                FormTitle = project.FormTitle,
                FormTypeName = project.FormTypeName,
                FormProperties = project.FormProperties,
                ApplicationInfo = project.ApplicationInfo,
                Controls = project.Controls
                    .Select(ControlFileDocument.FromControl)
                    .Cast<ControlFileDocument?>()
                    .ToList(),
                Components = project.Components
                    .Select(ComponentFileDocument.FromComponent)
                    .Cast<ComponentFileDocument?>()
                    .ToList(),
            };
    }

    private sealed class ControlFileDocument
    {
        public string? Id { get; set; }

        public string? WidgetTypeId { get; set; }

        public string? Text { get; set; }

        public double X { get; set; }

        public double Y { get; set; }

        public double Width { get; set; }

        public double Height { get; set; }

        public Dictionary<string, string>? Properties { get; set; }

        public Dictionary<string, string>? Events { get; set; }

        public static ControlFileDocument FromControl(DesignerControl control) =>
            new()
            {
                Id = control.Id,
                WidgetTypeId = control.WidgetTypeId,
                Text = control.Text,
                X = control.X,
                Y = control.Y,
                Width = control.Width,
                Height = control.Height,
                Properties = control.Properties.ToDictionary(
                    property => property.Key,
                    property => property.Value,
                    StringComparer.Ordinal),
                Events = control.Events.ToDictionary(
                    eventBinding => eventBinding.Key,
                    eventBinding => eventBinding.Value,
                    StringComparer.Ordinal),
            };
    }

    private sealed class ComponentFileDocument
    {
        public string? Id { get; set; }

        public string? ComponentTypeId { get; set; }

        public Dictionary<string, string>? Properties { get; set; }

        public Dictionary<string, string>? Events { get; set; }

        public static ComponentFileDocument FromComponent(
            DesignerNonVisualComponent component) =>
            new()
            {
                Id = component.Id,
                ComponentTypeId = component.ComponentTypeId,
                Properties = component.Properties.ToDictionary(
                    property => property.Key,
                    property => property.Value,
                    StringComparer.Ordinal),
                Events = component.Events.ToDictionary(
                    eventBinding => eventBinding.Key,
                    eventBinding => eventBinding.Value,
                    StringComparer.Ordinal),
            };
    }
}
