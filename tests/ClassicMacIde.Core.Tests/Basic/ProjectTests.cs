using ClassicMacIde.Core.Basic;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.Core.Tests.Basic;

/// <summary>New BASIC projects: templates, workspace layout, project file and the editors shown.</summary>
public sealed class ProjectTests : IDisposable
{
    private readonly List<IDisposable> _folders = [];

    public void Dispose() => _folders.ForEach(folder => folder.Dispose());

    private string Create(string platformId, string profileId, string templateId)
    {
        var platform = (IDesignerPlatform)RetroPlatformCatalog.CreateDefault().All.First(item => item.Id == platformId);
        var profile = platform.TargetProfiles.First(item => item.Id == profileId);
        var folder = Directory.CreateTempSubdirectory("retrobasic-project-").FullName;
        _folders.Add(BasicTestTools.Cleanup(folder));
        return GameWorkspace.CreateProject(platform, templateId, profile, Path.Combine(folder, "Demo.cmideproj"));
    }

    [Fact]
    public void ABasicProjectHasAWorkspaceAndRemembersItsLanguage()
    {
        var path = Create("c64", "c64-pal", BasicTemplates.ProgramId);
        var directory = Path.GetDirectoryName(path)!;

        Assert.Equal(["main.bas"], Directory.GetFiles(Path.Combine(directory, "src")).Select(Path.GetFileName));
        Assert.All(["docs", "build"], folder => Assert.True(Directory.Exists(Path.Combine(directory, folder)), folder));
        Assert.Contains("\"language\": \"retrobasic\"", File.ReadAllText(path));
        Assert.Equal(ClassicMacProject.BasicLanguage, ClassicMacProjectSerializer.Load(path, new DesignerWidgetRegistry([])).Language);
        Assert.StartsWith("' " + LicenseHeader.ProductLine, File.ReadAllText(Path.Combine(directory, "src", "main.bas")));
    }

    [Fact]
    public void ABasicProjectShowsNoDesignEditors()
    {
        var directory = Path.GetDirectoryName(Create("c64", "c64-pal", BasicTemplates.ProgramId))!;

        Assert.Equal(ProjectKind.SourceApplication, EditorLayouts.KindOf(directory, "src", "c64"));
    }

    [Fact]
    public void CProjectsDoNotStoreALanguage()
    {
        var path = Create("c64", "c64-pal", BasicTemplates.CConsoleId);

        Assert.DoesNotContain("\"language\"", File.ReadAllText(path));
    }

    [Fact]
    public void TemplatesAreOfferedOnlyWhereBasicBuilds()
    {
        Assert.Empty(BasicTemplates.For("mac", "", RetroSoftwareType.Desktop));
        Assert.Empty(BasicTemplates.For("vic20", "vic20-unexpanded", RetroSoftwareType.Desktop));
        Assert.Empty(BasicTemplates.For("c64", "c64-pal", RetroSoftwareType.Game));
        Assert.NotEmpty(BasicTemplates.For("vic20", "vic20-8k", RetroSoftwareType.Desktop));
    }

    [BasicTheory(BasicHost.Gcc)]
    [InlineData(BasicTemplates.ProgramId, "Ann\n50\n", "Guess my number")]
    [InlineData(BasicTemplates.AdventureId, "n\ntake\ns\ne\ntake\nw\nw\nn\nquit\n", "You found the treasure")]
    public void TheTemplateProgramsPlay(string templateId, string input, string expected)
    {
        var directory = Path.GetDirectoryName(Create("dos-x86", FirstDosProfile(), templateId))!;

        var run = BasicTestTools.Run(BasicHost.Gcc, directory, input);

        Assert.Contains(expected, run.Output);
    }

    private static string FirstDosProfile() =>
        ((IDesignerPlatform)RetroPlatformCatalog.CreateDefault().All.First(item => item.Id == "dos-x86")).TargetProfiles[0].Id;
}
