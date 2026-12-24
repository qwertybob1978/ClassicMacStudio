using System.Diagnostics;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests;

/// <summary>The Acorn Archimedes and Risc PC platforms.</summary>
public sealed class AcornTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("cms-acorn-");

    public void Dispose() => _root.Delete(recursive: true);

    private static MacTargetProfile Profile(string id) => TargetProfileCatalog.Find(id)!;

    public static IEnumerable<string> Templates(string platformId, string profileId)
    {
        var platform = RetroPlatformCatalog.CreateDefault().Get(platformId);
        var version = platform.Versions[0];
        var hardware = version.Hardware.First(item => item.Id == profileId);
        var designer = DesignerPlatforms.For(platformId);
        return platform.GetSoftwareTypes(hardware)
            .SelectMany(type => designer.GetTemplates(version, hardware, type)).Select(template => template.Id);
    }

    /// <summary>
    /// Builds every template with the real compiler when CMS_RISCOS_BUILD is set (to a folder that keeps the results);
    /// RISCOS_GCC names the compiler.
    /// </summary>
    [Theory]
    [InlineData("archimedes", "arc-a3000")]
    [InlineData("riscpc", "riscpc-610")]
    public void EveryTemplateCompilesAndLinksWhenACompilerIsNamed(string platformId, string profileId)
    {
        var keep = Environment.GetEnvironmentVariable("CMS_RISCOS_BUILD");
        if (string.IsNullOrEmpty(keep)) return;
        var only = Environment.GetEnvironmentVariable("CMS_RISCOS_ONLY");
        var failures = new List<string>();
        foreach (var template in Templates(platformId, profileId))
        {
            if (!string.IsNullOrEmpty(only) && !only.Split(',').Contains(template)) continue;
            var folder = Path.Combine(keep, platformId, template.Replace('+', '-'));
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
            Directory.CreateDirectory(folder);
            try
            {
                var name = new string(template.Where(char.IsAsciiLetterOrDigit).ToArray());
                GameWorkspace.CreateProject(DesignerPlatforms.For(platformId), template, Profile(profileId),
                    Path.Combine(folder, name + ".cmideproj"));
                var plan = SourceBuildPlan.Create(platformId, profileId, name, folder, folder);
                Assert.True(plan.CanBuild, string.Join("; ", plan.Missing));
                foreach (var file in plan.Files)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(file.Path)!);
                    File.WriteAllText(file.Path, file.Content);
                }

                foreach (var step in plan.Steps)
                {
                    var start = new ProcessStartInfo(step.FileName) { RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = step.WorkingDirectory };
                    foreach (var argument in step.Arguments) start.ArgumentList.Add(argument);
                    using var process = Process.Start(start)!;
                    var output = process.StandardOutput.ReadToEndAsync();
                    var errors = process.StandardError.ReadToEnd();
                    process.WaitForExit();
                    File.WriteAllText(Path.Combine(folder, "build.log"), output.Result + errors);
                    Assert.True(process.ExitCode == 0, errors.Length > 1500 ? errors[..1500] : errors);
                }

                foreach (var post in plan.PostSteps ?? []) post();
                Assert.True(File.Exists(plan.RunPath));
            }
            catch (Exception exception)
            {
                failures.Add(template + ": " + exception.Message);
            }
        }

        Assert.True(failures.Count == 0, string.Join("\n\n", failures));
    }
}
