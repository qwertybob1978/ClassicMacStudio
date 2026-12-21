using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public sealed class MacProjectTemplatesTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), "cms-tpl-" + Guid.NewGuid().ToString("N"));

    public MacProjectTemplatesTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    public static IEnumerable<object[]> TemplateIds() =>
        MacProjectTemplates.All.Select(t => new object[] { t.Id });

    private static MacTargetProfile Se => MacTargetProfiles.All.Single(p => p.Id == "mac-se-68k");

    [Fact]
    public void TemplateIdsAreUnique() =>
        Assert.Equal(
            MacProjectTemplates.All.Count,
            MacProjectTemplates.All.Select(t => t.Id).Distinct().Count());

    [Theory]
    [MemberData(nameof(TemplateIds))]
    public void EveryTemplateYieldsAValidProjectForEveryProfile(string id)
    {
        var template = MacProjectTemplates.Get(id);
        var widgets = ClassicMacWidgetCatalog.CreateRegistry();
        foreach (var profile in MacTargetProfiles.All)
        {
            var output = template.Create("Sample", profile);
            var json = ClassicMacProjectSerializer.Serialize(output.Project);
            var loaded = ClassicMacProjectSerializer.Deserialize(json, widgets);

            Assert.Equal(profile.Id, loaded.TargetProfileId);
            Assert.NotEmpty(template.Description);
        }
    }

    [Fact]
    public void WriteProjectCreatesFilesAndNeverOverwritesUserCode()
    {
        var output = MacProjectTemplates.Get("counter").Create("Counter", Se);
        var file = Path.Combine(_dir, "Counter.cmideproj");

        MacProjectTemplates.WriteProject(output, file);
        File.WriteAllText(Path.Combine(_dir, "src", "user_events.c"), "mine");
        MacProjectTemplates.WriteProject(output, file);

        Assert.True(File.Exists(file));
        Assert.True(File.Exists(Path.Combine(_dir, "src", "main.c")));
        Assert.Equal("mine", File.ReadAllText(Path.Combine(_dir, "src", "user_events.c")));
    }

    [Fact]
    public void UnknownTemplateIsRejected() =>
        Assert.Throws<ArgumentException>(() => MacProjectTemplates.Get("nope"));

    // An empty form is not buildable by design ("Add at least one widget").
    public static IEnumerable<object[]> BuildableTemplateIds() =>
        MacProjectTemplates.All.Where(t => t.Id != "blank").Select(t => new object[] { t.Id });

    [RetroTheory]
    [MemberData(nameof(BuildableTemplateIds))]
    public void EveryBuildableTemplateCompilesWithRetro68(string id)
    {
        var output = MacProjectTemplates.Get(id).Create("Sample", Se);
        var source = Path.Combine(_dir, id);
        Directory.CreateDirectory(source);
        foreach (var (name, content) in output.SourceFiles)
        {
            File.WriteAllText(Path.Combine(source, name), content);
        }

        var (success, text) = RetroCompileTests.Compile(output.Project, source, "template-" + id);

        Assert.True(success, text);
    }
}
