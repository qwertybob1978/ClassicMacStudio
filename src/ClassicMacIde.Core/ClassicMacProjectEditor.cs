namespace ClassicMacIde.Core;

/// <summary>
/// Headless, validated edits of a <see cref="ClassicMacProject"/>. Each method returns
/// a new project; the result is round-tripped through the serializer, so every rule the
/// loader enforces (bounds, unique IDs, schema, serial ports) also applies to edits made
/// by tools such as the MCP server.
/// </summary>
public sealed class ClassicMacProjectEditor
{
    private readonly DesignerWidgetRegistry _widgets;
    private readonly DesignerNonVisualComponentRegistry _components;

    public ClassicMacProjectEditor(
        DesignerWidgetRegistry? widgets = null,
        DesignerNonVisualComponentRegistry? components = null)
    {
        _widgets = widgets ?? ClassicMacWidgetCatalog.CreateRegistry();
        _components = components ?? ClassicMacNonVisualComponentCatalog.CreateRegistry();
    }

    /// <summary>Adds a widget; the ID is generated unless one is given. Returns the project and the new ID.</summary>
    public (ClassicMacProject Project, string Id) AddControl(
        ClassicMacProject project, string widgetTypeId, double x, double y, string? text = null, string? id = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        var newId = id ?? NextId(project, widgetTypeId);
        var control = _widgets.CreateControl(newId, widgetTypeId, x, y, text);
        return (Validate(Rebuild(project, controls: [.. project.Controls, control])), newId);
    }

    public ClassicMacProject RemoveControl(ClassicMacProject project, string id)
    {
        FindControl(project, id);
        return Validate(Rebuild(project, controls: project.Controls.Where(c => c.Id != id).ToArray()));
    }

    public ClassicMacProject SetControlText(ClassicMacProject project, string id, string text) =>
        ChangeControl(project, id, control => control.WithText(text));

    public ClassicMacProject SetControlGeometry(
        ClassicMacProject project, string id, double? x = null, double? y = null, double? width = null, double? height = null) =>
        ChangeControl(project, id, control => control.WithGeometry(
            x ?? control.X, y ?? control.Y, width ?? control.Width, height ?? control.Height));

    public ClassicMacProject SetControlProperty(ClassicMacProject project, string id, string name, string value) =>
        ChangeControl(project, id, control =>
        {
            var definition = _widgets.GetRequired(control.WidgetTypeId);
            if (!definition.Properties.Any(property => property.Id == name))
            {
                throw new ArgumentException($"Widget type '{control.WidgetTypeId}' has no property '{name}'.");
            }

            return control.WithProperty(name, value);
        });

    /// <summary>Assigns (or clears, with an empty name) the handler for a control event.</summary>
    public ClassicMacProject SetControlEvent(ClassicMacProject project, string id, string eventId, string? handlerName) =>
        ChangeControl(project, id, control => control.WithEvent(eventId, handlerName));

    public (ClassicMacProject Project, string Id) AddComponent(
        ClassicMacProject project, string componentTypeId, string? id = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        var newId = id ?? NextId(project, componentTypeId.Replace('-', '_'), "_0");
        var component = _components.CreateComponent(newId, componentTypeId);
        return (Validate(Rebuild(project, components: [.. project.Components, component])), newId);
    }

    public ClassicMacProject RemoveComponent(ClassicMacProject project, string id)
    {
        FindComponent(project, id);
        return Validate(Rebuild(project, components: project.Components.Where(c => c.Id != id).ToArray()));
    }

    public ClassicMacProject SetComponentProperty(ClassicMacProject project, string id, string name, string value) =>
        ChangeComponent(project, id, component =>
        {
            var definition = _components.GetRequired(component.ComponentTypeId);
            if (!definition.Properties.Any(property => property.Id == name))
            {
                throw new ArgumentException($"Component type '{component.ComponentTypeId}' has no property '{name}'.");
            }

            return component.WithProperty(name, value);
        });

    public ClassicMacProject SetComponentEvent(ClassicMacProject project, string id, string eventId, string? handlerName) =>
        ChangeComponent(project, id, component => component.WithEvent(eventId, handlerName));

    public ClassicMacProject SetFormTitle(ClassicMacProject project, string title) =>
        Validate(Rebuild(project, formTitle: title));

    private ClassicMacProject ChangeControl(
        ClassicMacProject project, string id, Func<DesignerControl, DesignerControl> change)
    {
        FindControl(project, id);
        return Validate(Rebuild(project, controls: project.Controls.Select(c => c.Id == id ? change(c) : c).ToArray()));
    }

    private ClassicMacProject ChangeComponent(
        ClassicMacProject project, string id, Func<DesignerNonVisualComponent, DesignerNonVisualComponent> change)
    {
        FindComponent(project, id);
        return Validate(Rebuild(project, components: project.Components.Select(c => c.Id == id ? change(c) : c).ToArray()));
    }

    private static DesignerControl FindControl(ClassicMacProject project, string id) =>
        project.Controls.FirstOrDefault(c => c.Id == id) ??
        throw new KeyNotFoundException($"No control with id '{id}'.");

    private static DesignerNonVisualComponent FindComponent(ClassicMacProject project, string id) =>
        project.Components.FirstOrDefault(c => c.Id == id) ??
        throw new KeyNotFoundException($"No component with id '{id}'.");

    private static string NextId(ClassicMacProject project, string typeId, string separator = "-0") =>
        DesignerClipboard.NextId(
            typeId + separator,
            project.Controls.Select(c => c.Id).Concat(project.Components.Select(c => c.Id)));

    private static ClassicMacProject Rebuild(
        ClassicMacProject project,
        IEnumerable<DesignerControl>? controls = null,
        IEnumerable<DesignerNonVisualComponent>? components = null,
        string? formTitle = null) =>
        new(
            project.Name,
            project.TargetProfileId,
            formTitle ?? project.FormTitle,
            controls ?? project.Controls,
            project.FormTypeName,
            components ?? project.Components,
            project.FormProperties,
            project.ApplicationInfo,
            project.PlatformId);

    /// <summary>Applies the loader's full validation by saving to JSON and loading it back.</summary>
    private ClassicMacProject Validate(ClassicMacProject project)
    {
        try
        {
            return ClassicMacProjectSerializer.Deserialize(
                ClassicMacProjectSerializer.Serialize(project), _widgets, _components);
        }
        catch (InvalidDataException error)
        {
            throw new ArgumentException(error.Message, error);
        }
    }
}
