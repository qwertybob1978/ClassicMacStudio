using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public sealed class ClassicMacProjectMigrationTests : IDisposable
{
    private readonly DesignerWidgetRegistry _registry =
        ClassicMacWidgetCatalog.CreateRegistry();
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(), "cms-migrate-" + Guid.NewGuid().ToString("N"));

    public ClassicMacProjectMigrationTests() => Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    public static IEnumerable<object[]> SampleNames() =>
    [
        ["Notepad"], ["TextAdventure"], ["SerialTerminal"], ["RetroTerm"],
    ];

    private string SamplePath(string name) =>
        Path.Combine(AppContext.BaseDirectory, "Samples", name + ".cmideproj");

    [Theory]
    [MemberData(nameof(SampleNames))]
    public void ShippedSampleProjectsMigrateAndRoundTripAsCurrentSchema(string name)
    {
        var original = File.ReadAllText(SamplePath(name));
        Assert.Equal(1, ClassicMacProjectSerializer.DetectSchemaVersion(original));
        Assert.Equal(4, ClassicMacProjectSerializer.CurrentSchemaVersion);

        var project = ClassicMacProjectSerializer.Deserialize(original, _registry);
        var saved = ClassicMacProjectSerializer.Serialize(project);
        var reloaded = ClassicMacProjectSerializer.Deserialize(saved, _registry);

        Assert.Equal(
            ClassicMacProjectSerializer.CurrentSchemaVersion,
            ClassicMacProjectSerializer.DetectSchemaVersion(saved));
        Assert.Equal(project.Controls.Count, reloaded.Controls.Count);
        Assert.Equal(project.Components.Count, reloaded.Components.Count);
        Assert.Equal(project.FormTitle, reloaded.FormTitle);
        Assert.Equal(project.FormProperties, reloaded.FormProperties);
        // A second save is byte-identical: the format is stable.
        Assert.Equal(saved, ClassicMacProjectSerializer.Serialize(reloaded));
    }

    [Fact]
    public void OlderFilesMigrateToTheMacPlatformAndNewFilesKeepTheirPlatform()
    {
        var original = File.ReadAllText(SamplePath("Notepad"));

        var migrated = ClassicMacProjectSerializer.Deserialize(original, _registry);
        Assert.Equal("mac", migrated.PlatformId);
        Assert.Contains(
            "\"platformId\": \"mac\"",
            ClassicMacProjectSerializer.Serialize(migrated),
            StringComparison.Ordinal);

        var other = new ClassicMacProject("P", "dos-8088-hercules", "T", [], formProperties:
            new MacFormProperties { ShowTitleBar = false, Movable = false });
        Assert.Equal("dos-x86", other.PlatformId);
        var reloaded = ClassicMacProjectSerializer.Deserialize(
            ClassicMacProjectSerializer.Serialize(other), _registry);
        Assert.Equal("dos-x86", reloaded.PlatformId);
    }

    [Fact]
    public void SavedFileCarriesTheIdeStamp()
    {
        var project = new ClassicMacProject("P", "mac-se-68k", "T", []);

        var json = ClassicMacProjectSerializer.Serialize(project);

        Assert.Contains("\"ide\": \"ClassicMacStudio ", json, StringComparison.Ordinal);
    }

    [Fact]
    public void NewerSchemaIsRejectedWithAClearMessage()
    {
        var error = Assert.Throws<NotSupportedException>(() =>
            ClassicMacProjectSerializer.Deserialize(
                """{"schemaVersion":99}""", _registry));

        Assert.Contains("newer ClassicMacStudio", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"name":"x"}""")]
    [InlineData("""{"schemaVersion":0}""")]
    public void MissingOrZeroSchemaIsRejected(string json)
    {
        Assert.Throws<NotSupportedException>(() =>
            ClassicMacProjectSerializer.Deserialize(json, _registry));
    }

    [Fact]
    public void InvalidJsonIsReportedAsInvalidData()
    {
        Assert.Throws<InvalidDataException>(() =>
            ClassicMacProjectSerializer.Deserialize("{ nope", _registry));
    }

    [Fact]
    public void SavingOverAnOlderFileKeepsAOneTimeBackup()
    {
        var path = Path.Combine(_directory, "Old.cmideproj");
        File.Copy(SamplePath("Notepad"), path);
        var original = File.ReadAllText(path);
        var project = ClassicMacProjectSerializer.Load(path, _registry);

        ClassicMacProjectSerializer.Save(path, project);
        ClassicMacProjectSerializer.Save(path, project);

        var backup = path + ".v1.bak";
        Assert.True(File.Exists(backup));
        Assert.Equal(original, File.ReadAllText(backup));
        Assert.Equal(
            ClassicMacProjectSerializer.CurrentSchemaVersion,
            ClassicMacProjectSerializer.DetectSchemaVersion(File.ReadAllText(path)));
    }

    [Fact]
    public void SavingOverACurrentFileMakesNoBackup()
    {
        var path = Path.Combine(_directory, "New.cmideproj");
        var project = new ClassicMacProject("P", "mac-se-68k", "T", []);

        ClassicMacProjectSerializer.Save(path, project);
        ClassicMacProjectSerializer.Save(path, project);

        Assert.Empty(Directory.GetFiles(_directory, "*.bak"));
    }
}
