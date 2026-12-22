using ClassicMacIde.Core.Platforms;
using Xunit;

namespace ClassicMacIde.Core.Tests;

/// <summary>Every Commodore desktop-application project (all models and modes) must open with the form designer.</summary>
public sealed class C64DesktopDesignerTests
{
    [Fact]
    public void EveryC64AndC128DesktopTemplateGetsTheDesigner()
    {
        var catalog = RetroPlatformCatalog.CreateDefault();
        var platform = catalog.Get("c64");
        var designer = Assert.IsAssignableFrom<IDesignerPlatform>(platform);
        var checkedCount = 0;
        foreach (var version in platform.Versions)
        {
            foreach (var hardware in version.Hardware)
            {
                foreach (var type in platform.GetSoftwareTypes(hardware).Where(item => item == RetroSoftwareType.Desktop))
                {
                    foreach (var template in platform.GetTemplates(version, hardware, type))
                    {
                        var profile = designer.TargetProfiles.FirstOrDefault(item => item.Id == hardware.Id);
                        Assert.True(profile is not null, $"{hardware.Id}: no target profile");
                        var output = designer.CreateProject(template.Id, "Demo", profile!);
                        var folder = Path.Combine(Path.GetTempPath(), "c64dd-" + Guid.NewGuid().ToString("N"));
                        try
                        {
                            Directory.CreateDirectory(Path.Combine(folder, designer.SourceFolderName));
                            foreach (var (name, content) in output.SourceFiles)
                            {
                                File.WriteAllText(Path.Combine(folder, designer.SourceFolderName, name), content);
                            }

                            designer.WriteGeneratedSources(output.Project, folder);
                            GameWorkspace.Scaffold(folder, designer.Id, designer.SourceFolderName, "Demo");
                            var kind = EditorLayouts.KindOf(folder, designer.SourceFolderName);
                            Assert.Equal(ProjectKind.Application, kind);
                            var layout = EditorLayouts.Resolve(designer.Id, kind, GameProfile.Detect(folder, designer.SourceFolderName), EditorPrefs.Empty);
                            var where = $"{hardware.Id}/{template.Id}";
                            Assert.True(layout.Designer, where + ": designer hidden");
                            Assert.True(designer.CreateWidgetRegistry().Definitions.Count > 0, where + ": no widgets");
                            checkedCount++;
                        }
                        finally
                        {
                            if (Directory.Exists(folder)) Directory.Delete(folder, true);
                        }
                    }
                }
            }
        }

        Assert.True(checkedCount >= 10, "checked " + checkedCount);
    }
}
