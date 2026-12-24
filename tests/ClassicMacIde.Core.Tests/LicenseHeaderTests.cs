using ClassicMacIde.Core.Platforms;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class LicenseHeaderTests
{
    private static string StartsOf(string content)
    {
        var text = content.TrimStart('\uFEFF');
        return text[..Math.Min(text.Length, 400)];
    }

    private static void AssertHeader(string name, string content)
    {
        if (!LicenseHeader.Supports(name)) return;
        Assert.True(LicenseHeader.HasHeader(content), name + " lacks the licence header");
        Assert.Contains("GPLv3", StartsOf(content));
        Assert.Contains("ClassicStudio", StartsOf(content));
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    [Theory]
    [InlineData("a.c", "/*")]
    [InlineData("a.h", "/*")]
    [InlineData("a.r", "/*")]
    [InlineData("a.s", ";")]
    [InlineData("CMakeLists.txt", "#")]
    public void HeaderUsesTheCommentSyntaxOfTheFile(string name, string start)
    {
        Assert.StartsWith(start, LicenseHeader.Apply(name, "int x;\n"));
    }

    [Theory]
    [InlineData("a.cmdata")]
    [InlineData("a.cmsprites")]
    [InlineData("a.json")]
    public void DataFilesGetNoHeader(string name)
    {
        Assert.Equal("{}", LicenseHeader.Apply(name, "{}"));
    }

    [Fact]
    public void ApplyIsIdempotentAndKeepsBomShebangAndLineEndings()
    {
        var once = LicenseHeader.Apply("a.c", "int x;\r\n");
        Assert.Equal(once, LicenseHeader.Apply("a.c", once));
        Assert.DoesNotContain("\n", once.Replace("\r\n", ""));
        var bom = LicenseHeader.Apply("a.c", "\uFEFFint x;");
        Assert.StartsWith("\uFEFF/*", bom);
        Assert.EndsWith("int x;", bom);
        var script = LicenseHeader.Apply("a.inc", "#!/bin/sh\nrun\n");
        Assert.StartsWith("#!/bin/sh\n; Built using", script);
    }

    [Fact]
    public void EveryTemplateSourceOfEveryPlatformCarriesTheHeader()
    {
        var checkedFiles = 0;
        foreach (var platformId in ExampleGames.PlatformIds)
        {
            var platform = DesignerPlatforms.For(platformId);
            foreach (var example in ExampleGames.For(platformId))
            {
                var profile = ExampleGames.ProfileOf(platformId);
                var output = platform.CreateProject(example.TemplateId, "demo", profile);
                foreach (var (name, content) in output.SourceFiles)
                {
                    AssertHeader(platformId + "/" + example.TemplateId + "/" + name, content);
                    if (LicenseHeader.Supports(name)) AssertHeader(name, content);
                    checkedFiles++;
                }
            }

            foreach (var profile in platform.TargetProfiles)
            {
                foreach (var template in new[] { "blank", "hello", "counter" })
                {
                    MacTemplateOutput output;
                    try { output = platform.CreateProject(template, "demo", profile); }
                    catch (ArgumentException) { continue; }
                    foreach (var (name, content) in output.SourceFiles)
                    {
                        AssertHeader(platformId + "/" + profile.Id + "/" + template + "/" + name, content);
                        checkedFiles++;
                    }
                }
            }
        }

        Assert.True(checkedFiles > 100, "checked " + checkedFiles);
    }

    [Fact]
    public void MacTemplatesCarryTheHeaderAndWriteTheNotice()
    {
        var root = Path.Combine(Path.GetTempPath(), "lic-" + Guid.NewGuid());
        try
        {
            foreach (var template in MacProjectTemplates.All)
            {
                var directory = Path.Combine(root, template.Id);
                var output = template.Create("demo", MacTargetProfiles.All[0]);
                MacProjectTemplates.WriteProject(output, Path.Combine(directory, "demo.cmideproj"));
                foreach (var file in Directory.GetFiles(Path.Combine(directory, "src")))
                {
                    AssertHeader(file, File.ReadAllText(file));
                }

                Assert.True(File.Exists(Path.Combine(directory, LicenseHeader.NoticeFileName)), template.Id);
            }
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void GeneratedSourcesKeepOneHeaderAcrossRegeneration()
    {
        var root = Path.Combine(Path.GetTempPath(), "lic-" + Guid.NewGuid());
        try
        {
            Directory.CreateDirectory(root);
            var path = Path.Combine(root, "form.c");
            Assert.True(MacProjectSourceWriter.WriteIfChanged(path, "/* generated */\nint a;\n"));
            Assert.False(MacProjectSourceWriter.WriteIfChanged(path, "/* generated */\nint a;\n"));
            var text = File.ReadAllText(path);
            AssertHeader(path, text);
            Assert.Equal(2, text.Split("Licensed under the GNU General Public License v3").Length);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void TutorialSamplesCarryTheHeaderAndNotice()
    {
        var samples = Path.Combine(RepositoryRoot(), "tutorial", "samples");
        foreach (var sample in Directory.GetDirectories(samples))
        {
            Assert.True(File.Exists(Path.Combine(sample, LicenseHeader.NoticeFileName)), sample);
            // build/ holds what a local build of a sample leaves behind; it is not part of the sample.
            var build = Path.Combine(sample, "build") + Path.DirectorySeparatorChar;
            foreach (var file in Directory.GetFiles(sample, "*", SearchOption.AllDirectories)
                         .Where(f => !f.StartsWith(build, StringComparison.OrdinalIgnoreCase)))
            {
                AssertHeader(file, File.ReadAllText(file));
            }
        }

        Assert.True(File.Exists(Path.Combine(RepositoryRoot(), "tutorial", "games", LicenseHeader.NoticeFileName)));
    }

    [Fact]
    public void ScaffoldWritesTheNoticeAndMentionsTheLicenseInTheReadme()
    {
        var root = Path.Combine(Path.GetTempPath(), "lic-" + Guid.NewGuid());
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "src"));
            GameWorkspace.Scaffold(root, "c64", "src", "Demo");
            var notice = File.ReadAllText(Path.Combine(root, LicenseHeader.NoticeFileName));
            Assert.Contains("GPLv3", notice);
            Assert.Contains("GPLv3", File.ReadAllText(Path.Combine(root, "README.md")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
