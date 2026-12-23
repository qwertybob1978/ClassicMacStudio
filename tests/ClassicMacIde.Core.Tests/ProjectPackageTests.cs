using System.IO.Compression;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Tests;

public sealed class ProjectPackageTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("cms-package-");

    [Theory]
    [InlineData("mac", "mac-plus-68k", "spreadsheet", "ss_mac.c")]
    [InlineData("mac", "mac-plus-68k", "lvgl-form", "form.c")]
    [InlineData("dos-x86", "dos-8088-hercules", "word-processor", "user_events.c")]
    [InlineData("amiga", "amiga-1200", "hello-window", "main.c")]
    [InlineData("c64", "c64-pal", "portable-puzzle", "main.c")]
    [InlineData("apple2", "apple-iie", "spreadsheet", "main.c")]
    [InlineData("cpm-z80", "c128-cpm", "spreadsheet", "main.c")]
    public void TemplateRestoresAWorkspaceWithTheSavedPlatformAndSources(
        string platformId, string profileId, string templateId, string entryPoint)
    {
        var platform = DesignerPlatforms.For(platformId);
        var profile = platform.TargetProfiles.Single(item => item.Id == profileId);
        var original = Path.Combine(_root.FullName, "original");
        var project = GameWorkspace.CreateProject(platform, templateId, profile, Path.Combine(original, "Sample.cmideproj"));
        Directory.CreateDirectory(Path.Combine(original, "assets", "sprites"));
        File.WriteAllText(Path.Combine(original, "assets", "sprites", "notes.txt"), "Palette notes");
        File.WriteAllText(Path.Combine(original, "build", "old.exe"), "Old binary");
        File.WriteAllText(Path.Combine(original, "src", "private.rom"), "Fixture");
        File.WriteAllText(Path.Combine(original, ".env"), "Fixture");

        var package = Path.Combine(_root.FullName, "Reused.cmspkg");
        ProjectPackage.Save(project, package);
        using (var archive = ZipFile.OpenRead(package))
        {
            Assert.NotNull(archive.GetEntry("project.cmideproj"));
            Assert.NotNull(archive.GetEntry("assets/sprites/notes.txt"));
            Assert.Null(archive.GetEntry("src/private.rom"));
            Assert.Null(archive.GetEntry("build/old.exe"));
            Assert.Null(archive.GetEntry(".env"));
        }

        var workspace = Path.Combine(_root.FullName, "FromTemplate");
        var restored = ProjectPackage.CreateProject(package, Path.Combine(workspace, "FromTemplate.cmideproj"));
        var widgets = templateId == MacLvglForm.TemplateId ? MacLvglForm.CreateRegistry() : platform.CreateWidgetRegistry();
        var reopened = ClassicMacProjectSerializer.Load(restored, widgets, platform.CreateComponentRegistry());
        Assert.Equal("FromTemplate", reopened.Name);
        Assert.Equal(platformId, reopened.PlatformId);
        Assert.Equal(profileId, reopened.TargetProfileId);
        Assert.Equal(File.ReadAllText(Path.Combine(original, "src", entryPoint)),
            File.ReadAllText(Path.Combine(workspace, "src", entryPoint)));
        Assert.Equal("Palette notes", File.ReadAllText(Path.Combine(workspace, "assets", "sprites", "notes.txt")));
        Assert.Empty(Directory.GetFiles(Path.Combine(workspace, "build")));
    }

    [Theory]
    [InlineData("src//note.txt")]
    [InlineData("src/./note.txt")]
    [InlineData("assets/reference.rom")]
    [InlineData("src/notes.txt:stream")]
    public void UnsupportedEntriesLeaveNoPartiallyImportedProject(string entryName)
    {
        var package = Path.Combine(_root.FullName, "Invalid.cmspkg");
        using (var archive = ZipFile.Open(package, ZipArchiveMode.Create))
        {
            archive.CreateEntry("assets/readme.txt");
            archive.CreateEntry(entryName);
        }

        var destination = Path.Combine(_root.FullName, "New", "New.cmideproj");
        Assert.Throws<InvalidDataException>(() => ProjectPackage.CreateProject(package, destination));
        Assert.Empty(_root.GetDirectories());
    }

    [Fact]
    public void ATemplateDoesNotOverwriteAnExistingWorkspace()
    {
        var directory = _root.CreateSubdirectory("Existing");
        var existing = Path.Combine(directory.FullName, "Existing.cmideproj");
        File.WriteAllText(existing, "Do not replace");

        Assert.Throws<IOException>(() => ProjectPackage.CreateProject("Unused.cmspkg", existing));
        Assert.Equal("Do not replace", File.ReadAllText(existing));
    }

    public void Dispose() => _root.Delete(recursive: true);
}
