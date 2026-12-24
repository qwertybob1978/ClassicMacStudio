using System.Diagnostics;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Source.Petwin;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests.Apps;

/// <summary>The text-mode form designer (petwin) on the Atari 8-bit, ZX Spectrum and VIC-20.</summary>
public sealed class SmallComputerFormTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("cms-small-forms-");

    public void Dispose() => _root.Delete(recursive: true);

    [Theory]
    [InlineData("atari8", "atari-800xl", 40, 24)]
    [InlineData("atari8", "atari-800", 40, 24)]
    [InlineData("zx-spectrum", "zx-48k", 32, 24)]
    [InlineData("zx-spectrum", "zx-128k", 32, 24)]
    [InlineData("vic20", "vic20-32k", 22, 23)]
    public void TheFormFitsTheScreenIsGeneratedAndBuilds(string platformId, string profileId, int columns, int rows)
    {
        var platform = DesignerPlatforms.For(platformId);
        var profile = platform.TargetProfiles.Single(item => item.Id == profileId);
        var projectFile = GameWorkspace.CreateProject(platform, PetwinFormSupport.FormTemplateId, profile,
            Path.Combine(_root.FullName, "Form.cmideproj"));
        var source = Path.Combine(_root.FullName, "src");
        var project = ClassicMacProjectSerializer.Load(projectFile, platform.CreateWidgetRegistry());

        Assert.NotEmpty(project.Controls);
        Assert.All(project.Controls, control =>
        {
            var (x, y) = (PetwinGeometry.ToCells(control.X), PetwinGeometry.ToCells(control.Y));
            var (w, h) = (PetwinGeometry.ToCells(control.Width), PetwinGeometry.ToCells(control.Height));
            Assert.True(x >= 0 && y >= 0 && x + w <= columns && y + h <= rows, control.Id);
        });
        Assert.True(File.Exists(Path.Combine(source, "petwin_form.c")));
        Assert.Equal(ProjectKind.Application, EditorLayouts.KindOf(_root.FullName, "src", platformId));
        Assert.Equal([EditorIds.Designer], EditorLayouts.Resolve(platformId, ProjectKind.Application, null,
            new EditorPrefs(EditorIds.All, []), profileId).Ids);

        var repository = new DirectoryInfo(AppContext.BaseDirectory);
        while (repository is not null && !File.Exists(Path.Combine(repository.FullName, "ClassicMacIde.slnx")))
        {
            repository = repository.Parent;
        }

        var plan = SourceBuildPlan.Create(platformId, profileId, "Form", _root.FullName, repository!.FullName,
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

        var keep = Environment.GetEnvironmentVariable("CMS_KEEP_FORMS");
        if (keep is not null)
        {
            Directory.CreateDirectory(keep);
            File.Copy(plan.ProgramPath, Path.Combine(keep, profileId + Path.GetExtension(plan.ProgramPath)), overwrite: true);
        }

        Assert.True(new FileInfo(plan.ProgramPath).Length > 8000, plan.ProgramPath);
    }

    [Theory]
    [InlineData("vic20-unexpanded")]
    [InlineData("vic20-3k")]
    [InlineData("vic20-8k")]
    public void TheSmallerVic20ConfigurationsHaveNoDesigner(string profileId)
    {
        var platform = DesignerPlatforms.For("vic20");
        var version = platform.Versions.Single();
        var hardware = version.Hardware.Single(item => item.Id == profileId);

        Assert.DoesNotContain(platform.GetTemplates(version, hardware, RetroSoftwareType.Desktop),
            template => template.Id == PetwinFormSupport.FormTemplateId);
        Assert.False(EditorLayouts.Capabilities("vic20", profileId).Designer);
    }
}
