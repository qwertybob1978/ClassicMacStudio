namespace ClassicMacIde.Core.Platforms;

/// <summary>The pages of the New Project wizard, from coarse to fine.</summary>
public enum WizardStep
{
    Platform,
    Version,
    Hardware,
    SoftwareType,
    Template,
}

/// <summary>The finished choice of a wizard run.</summary>
public sealed record WizardSelection(
    IRetroPlatform Platform,
    RetroPlatformVersion Version,
    RetroHardwareSpec Hardware,
    RetroSoftwareType SoftwareType,
    RetroProjectTemplate Template);

/// <summary>
/// The state of the New Project wizard, independent of any UI. Each choice narrows the
/// next: changing an earlier page clears every later one, and a page with a single
/// option is chosen automatically.
/// </summary>
public sealed class NewProjectWizardModel
{
    private readonly RetroPlatformCatalog _catalog;

    /// <summary>Creates a wizard over a platform catalog.</summary>
    public NewProjectWizardModel(RetroPlatformCatalog catalog)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        AutoSelectSingleOptions();
    }

    /// <summary>Gets the chosen platform.</summary>
    public IRetroPlatform? Platform { get; private set; }

    /// <summary>Gets the chosen version.</summary>
    public RetroPlatformVersion? Version { get; private set; }

    /// <summary>Gets the chosen hardware specification.</summary>
    public RetroHardwareSpec? Hardware { get; private set; }

    /// <summary>Gets the chosen software type.</summary>
    public RetroSoftwareType? SoftwareType { get; private set; }

    /// <summary>Gets the chosen template.</summary>
    public RetroProjectTemplate? Template { get; private set; }

    /// <summary>Gets the options for the platform page.</summary>
    public IReadOnlyList<IRetroPlatform> PlatformOptions => _catalog.All;

    /// <summary>Gets the options for the version page (empty until a platform is chosen).</summary>
    public IReadOnlyList<RetroPlatformVersion> VersionOptions => Platform?.Versions ?? [];

    /// <summary>Gets the options for the hardware page.</summary>
    public IReadOnlyList<RetroHardwareSpec> HardwareOptions => Version?.Hardware ?? [];

    /// <summary>Gets the options for the software-type page.</summary>
    public IReadOnlyList<RetroSoftwareType> SoftwareTypeOptions =>
        Platform is not null && Hardware is not null ? Platform.GetSoftwareTypes(Hardware) : [];

    /// <summary>Gets the options for the template page.</summary>
    public IReadOnlyList<RetroProjectTemplate> TemplateOptions =>
        Platform is not null && Version is not null && Hardware is not null && SoftwareType is { } type
            ? Platform.GetTemplates(Version, Hardware, type)
            : [];

    /// <summary>Gets the first page that still needs a choice, or null when the wizard is complete.</summary>
    public WizardStep? CurrentStep =>
        Platform is null ? WizardStep.Platform :
        Version is null ? WizardStep.Version :
        Hardware is null ? WizardStep.Hardware :
        SoftwareType is null ? WizardStep.SoftwareType :
        Template is null ? WizardStep.Template :
        null;

    /// <summary>Gets whether every page has a choice.</summary>
    public bool IsComplete => CurrentStep is null;

    /// <summary>Chooses a platform and clears everything after it.</summary>
    public void SelectPlatform(string platformId)
    {
        Platform = _catalog.Get(platformId);
        Version = null;
        Hardware = null;
        SoftwareType = null;
        Template = null;
        AutoSelectSingleOptions();
    }

    /// <summary>Chooses a version of the current platform.</summary>
    public void SelectVersion(string versionId)
    {
        Version = VersionOptions.FirstOrDefault(option => option.Id == versionId) ??
            throw new ArgumentException($"Unknown version '{versionId}' for this platform.", nameof(versionId));
        Hardware = null;
        SoftwareType = null;
        Template = null;
        AutoSelectSingleOptions();
    }

    /// <summary>Chooses the hardware of the current version.</summary>
    public void SelectHardware(string hardwareId)
    {
        Hardware = HardwareOptions.FirstOrDefault(option => option.Id == hardwareId) ??
            throw new ArgumentException($"Unknown hardware '{hardwareId}' for this version.", nameof(hardwareId));
        SoftwareType = null;
        Template = null;
        AutoSelectSingleOptions();
    }

    /// <summary>Chooses the type of software.</summary>
    public void SelectSoftwareType(RetroSoftwareType type)
    {
        if (!SoftwareTypeOptions.Contains(type))
        {
            throw new ArgumentException($"{type} is not available for this hardware.", nameof(type));
        }

        SoftwareType = type;
        Template = null;
        AutoSelectSingleOptions();
    }

    /// <summary>Chooses a starting template.</summary>
    public void SelectTemplate(string templateId) =>
        Template = TemplateOptions.FirstOrDefault(option => option.Id == templateId) ??
            throw new ArgumentException($"Unknown template '{templateId}' for this selection.", nameof(templateId));

    /// <summary>Returns the finished selection, or throws when a page still needs a choice.</summary>
    public WizardSelection GetSelection() =>
        IsComplete
            ? new WizardSelection(Platform!, Version!, Hardware!, SoftwareType!.Value, Template!)
            : throw new InvalidOperationException($"The wizard still needs a choice on the {CurrentStep} page.");

    private void AutoSelectSingleOptions()
    {
        // Templates are never chosen automatically: the user should see what they start from.
        if (Platform is null && PlatformOptions.Count == 1)
        {
            Platform = PlatformOptions[0];
        }

        if (Platform is not null && Version is null && VersionOptions.Count == 1)
        {
            Version = VersionOptions[0];
        }

        if (Version is not null && Hardware is null && HardwareOptions.Count == 1)
        {
            Hardware = HardwareOptions[0];
        }

        if (Hardware is not null && SoftwareType is null && SoftwareTypeOptions.Count == 1)
        {
            SoftwareType = SoftwareTypeOptions[0];
        }
    }
}
