namespace ClassicMacIde.Core.Platforms;

/// <summary>
/// A platform module that the visual designer can drive: it supplies the widget and component
/// catalogs, the target profiles, new-project templates, and the code generator. The shell
/// asks the project's platform for these instead of using the Mac catalogs directly.
/// </summary>
public interface IDesignerPlatform : IRetroPlatform
{
    /// <summary>Gets the target profiles (screen size, depth, graphics backend) of this platform.</summary>
    IReadOnlyList<MacTargetProfile> TargetProfiles { get; }

    /// <summary>Gets the folder, relative to the project file, that holds the user's editable sources.</summary>
    string SourceFolderName { get; }

    /// <summary>Creates the registry of widgets the designer can place.</summary>
    DesignerWidgetRegistry CreateWidgetRegistry();

    /// <summary>Creates the registry of nonvisual components.</summary>
    DesignerNonVisualComponentRegistry CreateComponentRegistry();

    /// <summary>Creates a new project and the editable source files that go with it.</summary>
    MacTemplateOutput CreateProject(string templateId, string projectName, MacTargetProfile profile);

    /// <summary>
    /// Writes the generated sources next to the project (rewriting only changed files, creating the
    /// user files only when missing) and returns the names of the files that were written.
    /// </summary>
    IReadOnlyList<string> WriteGeneratedSources(ClassicMacProject project, string projectDirectory);
}

/// <summary>Finds the designer platform of a project.</summary>
public static class DesignerPlatforms
{
    private static readonly RetroPlatformCatalog Catalog = RetroPlatformCatalog.CreateDefault();

    public static IDesignerPlatform For(string platformId) =>
        Catalog.Get(platformId) as IDesignerPlatform ??
        throw new ArgumentException($"Platform '{platformId}' has no visual designer.", nameof(platformId));

    public static IDesignerPlatform For(ClassicMacProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        return For(project.PlatformId);
    }
}
