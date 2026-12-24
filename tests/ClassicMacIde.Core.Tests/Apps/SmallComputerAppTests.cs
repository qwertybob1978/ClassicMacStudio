using System.Diagnostics;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Source.Apps;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests.Apps;

/// <summary>The spreadsheet and word processor on the Atari 8-bit, ZX Spectrum and VIC-20.</summary>
public sealed class SmallComputerAppTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("cms-small-apps-");

    public void Dispose() => _root.Delete(recursive: true);

    public static TheoryData<string, string, string> Offered => new()
    {
        { "atari8", "atari-800xl", "spreadsheet" }, { "atari8", "atari-800xl", "word-processor" },
        { "atari8", "atari-800", "spreadsheet" }, { "atari8", "atari-800", "word-processor" },
        { "zx-spectrum", "zx-48k", "spreadsheet" }, { "zx-spectrum", "zx-48k", "word-processor" },
        { "zx-spectrum", "zx-128k", "spreadsheet" }, { "zx-spectrum", "zx-128k", "word-processor" },
        { "vic20", "vic20-32k", "word-processor" },
    };

    private static IReadOnlyList<string> Templates(string platformId, string profileId)
    {
        var platform = DesignerPlatforms.For(platformId);
        var version = platform.Versions.Single();
        var hardware = version.Hardware.Single(item => item.Id == profileId);
        return platform.GetTemplates(version, hardware, RetroSoftwareType.Desktop).Select(template => template.Id).ToArray();
    }

    [Theory]
    [InlineData("atari-800xl", "atari8", true, true)]
    [InlineData("atari-800", "atari8", true, true)]
    [InlineData("zx-48k", "zx-spectrum", true, true)]
    [InlineData("zx-128k", "zx-spectrum", true, true)]
    [InlineData("vic20-32k", "vic20", true, false)]   // the spreadsheet's code alone does not fit 27 KB
    [InlineData("vic20-8k", "vic20", false, false)]   // the word processor needs about 15 KB
    [InlineData("vic20-3k", "vic20", false, false)]
    [InlineData("vic20-unexpanded", "vic20", false, false)]
    public void AnApplicationIsOfferedOnlyWhereItFits(string profileId, string platformId, bool words, bool sheet)
    {
        var templates = Templates(platformId, profileId);

        Assert.Equal(words, templates.Contains(WordProcessorTemplate.TemplateId));
        Assert.Equal(sheet, templates.Contains(SpreadsheetApp.TemplateId));
    }

    [Theory]
    [MemberData(nameof(Offered))]
    public void TheApplicationIsASourceProjectWithoutEditorsAndBuilds(string platformId, string profileId, string templateId)
    {
        var platform = DesignerPlatforms.For(platformId);
        var profile = platform.TargetProfiles.Single(item => item.Id == profileId);
        var projectFile = GameWorkspace.CreateProject(platform, templateId, profile,
            Path.Combine(_root.FullName, "App.cmideproj"));
        var source = Path.Combine(_root.FullName, "src");

        Assert.True(File.Exists(Path.Combine(source, "main.c")));
        Assert.Equal(ProjectKind.SourceApplication, EditorLayouts.KindOf(_root.FullName, "src", platformId));
        Assert.Empty(EditorLayouts.Resolve(platformId, ProjectKind.SourceApplication, null,
            new EditorPrefs(EditorIds.All, []), profileId).Ids);
        Assert.True(File.Exists(projectFile));

        var repository = new DirectoryInfo(AppContext.BaseDirectory);
        while (repository is not null && !File.Exists(Path.Combine(repository.FullName, "ClassicMacIde.slnx")))
        {
            repository = repository.Parent;
        }

        var plan = SourceBuildPlan.Create(platformId, profileId, "App", _root.FullName, repository!.FullName,
            name => Environment.GetEnvironmentVariable(name));
        if (!plan.CanBuild)
        {
            return; // the compiler is not installed on this machine
        }

        Directory.CreateDirectory(Path.Combine(_root.FullName, "build"));
        foreach (var file in plan.Files)
        {
            File.WriteAllText(file.Path, file.Content);
        }

        foreach (var step in plan.Steps)
        {
            var start = new ProcessStartInfo(step.FileName)
            {
                WorkingDirectory = step.WorkingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            foreach (var argument in step.Arguments) start.ArgumentList.Add(argument);
            foreach (var (key, value) in step.Environment!) start.Environment[key] = value;
            using var process = Process.Start(start)!;
            var errors = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, output + errors.Result);
        }

        Assert.True(new FileInfo(plan.ProgramPath).Length > 8000, plan.ProgramPath);
    }
}
