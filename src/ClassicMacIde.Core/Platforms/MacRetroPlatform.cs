namespace ClassicMacIde.Core.Platforms;

/// <summary>
/// The Macintosh platform module. It wraps the existing target profile table and
/// project templates, so the wizard sees the same machines the IDE already builds for.
/// </summary>
public sealed class MacRetroPlatform : IDesignerPlatform
{
    private static readonly string[] MonochromeFamily = ["mac-plus-68k", "mac-se-68k"];

    public string Id => ClassicMacProject.DefaultPlatformId;

    public string SourceFolderName => "src";

    public IReadOnlyList<MacTargetProfile> TargetProfiles => MacTargetProfiles.All;

    public DesignerWidgetRegistry CreateWidgetRegistry() => ClassicMacWidgetCatalog.CreateRegistry();

    public DesignerNonVisualComponentRegistry CreateComponentRegistry() =>
        ClassicMacNonVisualComponentCatalog.CreateRegistry();

    public MacTemplateOutput CreateProject(string templateId, string projectName, MacTargetProfile profile) =>
        Source.Apps.SpreadsheetApp.IsSpreadsheet(templateId)
            ? new(new ClassicMacProject(projectName, profile.Id, projectName, [], "MainForm", null, new MacFormProperties(), null, Id),
                Source.Apps.SpreadsheetApp.SourceFiles(Id))
            : Source.Apps.WordProcessorTemplate.Handles(templateId)
            ? Source.Apps.WordProcessorTemplate.Create(Id, templateId, projectName, profile)
            : Source.LvglExamples.Handles(templateId)
            ? Source.MacLvglForm.CreateExample(templateId, projectName, profile)
            : templateId is Source.MacLvglForm.TemplateId or Source.MacLvglForm.FullScreenTemplateId
            ? Source.MacLvglForm.CreateProject(projectName, profile, templateId == Source.MacLvglForm.FullScreenTemplateId)
            : MacProjectTemplates.Get(templateId).Create(projectName, profile);

    public IReadOnlyList<string> WriteGeneratedSources(ClassicMacProject project, string projectDirectory)
    {
        ArgumentNullException.ThrowIfNull(project);
        var sourceDirectory = Path.Combine(projectDirectory, SourceFolderName);
        if (Source.MacLvglForm.IsLvglProject(project))
        {
            return Source.MacLvglForm.WriteSources(project, sourceDirectory);
        }

        if (MacProjectSourceWriter.FindStandaloneBackend(sourceDirectory) is not null)
        {
            return MacProjectSourceWriter.WriteStandaloneGameBuild(sourceDirectory, "DesignerForm");
        }

        var profile = MacTargetProfiles.All.Single(item => item.Id == project.TargetProfileId);
        var generated = MacFormCodeGenerator.Generate(
            profile,
            "DesignerForm",
            project.FormTitle,
            project.FormTypeName,
            project.Controls.ToArray(),
            CreateWidgetRegistry(),
            project.Components.ToArray(),
            CreateComponentRegistry(),
            project.FormProperties,
            project.ApplicationInfo);
        return MacProjectSourceWriter.WriteGeneratedFiles(
            generated, sourceDirectory);
    }

    public string DisplayName => "Classic Macintosh";

    public string Description =>
        "Applications for the 68k Macintosh (System 6 and 7) built with Retro68, with a visual designer.";

    public string? KernelLayer => null;

    public IReadOnlyList<RetroPlatformVersion> Versions { get; } = CreateVersions();

    public IReadOnlyList<string> SupportedEditors { get; } = [RetroEditorIds.Designer];

    public IReadOnlyList<RetroSoftwareType> GetSoftwareTypes(RetroHardwareSpec hardware)
    {
        ArgumentNullException.ThrowIfNull(hardware);
        return [RetroSoftwareType.Desktop, RetroSoftwareType.Game];
    }

    public IReadOnlyList<RetroProjectTemplate> GetTemplates(
        RetroPlatformVersion version,
        RetroHardwareSpec hardware,
        RetroSoftwareType softwareType)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(hardware);
        var lvgl = softwareType == RetroSoftwareType.Desktop && hardware.CanBuildAndRun
            ? [new RetroProjectTemplate(
                Source.MacLvglForm.TemplateId, "LVGL form",
                "A window built from LVGL widgets (the same widget set as DOS and the Amiga), drawn through QuickDraw. " +
                "1-bit on the Plus and SE, 256 colours on colour Macs.", RetroSoftwareType.Desktop),
              new RetroProjectTemplate(
                Source.MacLvglForm.FullScreenTemplateId, "LVGL form (full screen)",
                "The same form on the whole screen, menu bar covered; Command-Q or Esc leaves.", RetroSoftwareType.Desktop),
              .. Source.LvglExamples.Templates()]
            : Array.Empty<RetroProjectTemplate>();
        if (softwareType == RetroSoftwareType.Desktop && hardware.CanBuildAndRun)
        {
            lvgl = [.. lvgl, Source.Apps.SpreadsheetApp.Template(Id)];
        }

        return hardware.CanBuildAndRun
            ? MacProjectTemplates.All
                .Where(template => softwareType == (Source.PortableGameTemplate.IsGame(template.Id) ? RetroSoftwareType.Game : RetroSoftwareType.Desktop))
                .Where(template => !Source.PortableGameTemplate.IsGraphics(template.Id) || Source.PortableGameTemplate.GraphicsAvailable(Id))
                .Select(template => new RetroProjectTemplate(
                    template.Id, template.DisplayName, template.Description, softwareType))
                .Concat(lvgl)
                .Concat(Source.Apps.WordProcessorTemplate.For(Id, hardware, softwareType))
                .ToArray()
            : [];
    }

    private static IReadOnlyList<RetroPlatformVersion> CreateVersions()
    {
        var profiles = MacTargetProfiles.All;
        var m68k = profiles.Where(profile => profile.Architecture == MacArchitecture.M68k).ToArray();
        return
        [
            new RetroPlatformVersion(
                "system-6",
                "System 6",
                m68k.Where(profile => MonochromeFamily.Contains(profile.Id)).Select(ToHardware).ToArray()),
            new RetroPlatformVersion(
                "system-7",
                "System 7",
                m68k.Select(ToHardware).ToArray()),
        ];
    }

    private static RetroHardwareSpec ToHardware(MacTargetProfile profile) =>
        new(
            profile.Id,
            profile.DisplayName,
            "Motorola 68000 family",
            MemoryKilobytes: profile.ColorMode == DisplayColorMode.Monochrome ? 4096 : 8192,
            GraphicsDescription:
                $"{profile.ScreenWidth}x{profile.ScreenHeight}, {profile.ColorDepthBits}-bit {profile.ColorMode.ToString().ToLowerInvariant()}",
            new GraphicsProfile(
                profile.ScreenWidth,
                profile.ScreenHeight,
                profile.ColorDepthBits,
                profile.ColorDepthBits == 1 ? PaletteModel.Fixed : PaletteModel.Clut),
            CanBuildAndRun: profile.CanBuild && profile.SupportsBuildAndTest,
            Notes: profile.VerificationState == TargetVerificationState.Candidate
                ? "Candidate target: it builds but has not been verified in an emulator."
                : null);
}
