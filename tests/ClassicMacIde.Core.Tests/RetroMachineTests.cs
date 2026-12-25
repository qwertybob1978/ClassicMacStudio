using System.Diagnostics;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests;

/// <summary>The text-stage machines of the expansion plan (<see cref="RetroMachines"/>).</summary>
public sealed class RetroMachineTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("cms-machine-");

    public void Dispose() => _root.Delete(recursive: true);

    public static TheoryData<string, string> Profiles
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var machine in RetroMachines.All)
            foreach (var profile in machine.Profiles)
                data.Add(machine.PlatformId, profile.Id);
            return data;
        }
    }

    private static IReadOnlyList<string> Templates(string platformId, string profileId)
    {
        var platform = RetroPlatformCatalog.CreateDefault().Get(platformId);
        var version = platform.Versions[0];
        var hardware = version.Hardware.Single(item => item.Id == profileId);
        var designer = DesignerPlatforms.For(platformId);
        return platform.GetSoftwareTypes(hardware)
            .SelectMany(type => designer.GetTemplates(version, hardware, type))
            .Select(template => template.Id).ToArray();
    }

    private SourceBuildPlan CreateProject(string platformId, string profileId, string templateId, Func<string, string?> environment, out DirectoryInfo project)
    {
        project = _root.CreateSubdirectory(templateId.Replace('+', '-'));
        var source = project.CreateSubdirectory("src");
        var output = DesignerPlatforms.For(platformId).CreateProject(templateId, "Probe", TargetProfileCatalog.Find(profileId)!);
        foreach (var (name, content) in output.SourceFiles)
        {
            File.WriteAllText(Path.Combine(source.FullName, name), content);
        }

        return SourceBuildPlan.Create(platformId, profileId, "Probe", project.FullName, RepositoryRoot(), environment);
    }

    private static string RepositoryRoot()
    {
        var repository = new DirectoryInfo(AppContext.BaseDirectory);
        while (repository is not null && !File.Exists(Path.Combine(repository.FullName, "ClassicMacIde.slnx")))
        {
            repository = repository.Parent;
        }

        return repository!.FullName;
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void TheWizardOffersTextProgramsAndOnlyDocumentEditors(string platformId, string profileId)
    {
        var wizard = new NewProjectWizardModel(RetroPlatformCatalog.CreateDefault());
        wizard.SelectPlatform(platformId);
        wizard.SelectHardware(profileId);

        Assert.Contains("text-screen", Templates(platformId, profileId));
        Assert.Equivalent(RetroMachines.EditorsOf(platformId), EditorLayouts.Capabilities(platformId, profileId).Ids);
        Assert.Equal(platformId, TargetProfileCatalog.Find(profileId)!.PlatformId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void EveryProfileHasARunnerAndAMissingCompilerIsReported(string platformId, string profileId)
    {
        var profile = TargetProfileCatalog.Find(profileId)!;
        var runner = EmulatorRunners.For(profile);
        Assert.IsType<MachineRunner>(runner);
        var launch = runner.CreateLaunch("emulator.exe", new EmulatorRunRequest("p", "a.bin", profile));
        Assert.Contains("a.bin", launch.Arguments);

        var plan = CreateProject(platformId, profileId, "text-screen", _ => null, out _);
        Assert.EndsWith(RetroMachines.Find(platformId)!.Profile(profileId).Extension, plan.ProgramPath);
        Assert.Equal(platformId, plan.RunnerPlatformId);
    }

    [Fact]
    public void EditingAGameDocumentChangesTheHeaderTheBuildCompiles()
    {
        var platform = DesignerPlatforms.For("pet");
        var path = Path.Combine(_root.FullName, "harbor", "Harbor.cmideproj");
        GameWorkspace.CreateProject(platform, "harbor-management", TargetProfileCatalog.Find("pet-4032")!, path);
        var directory = Path.GetDirectoryName(path)!;
        var header = Path.Combine(directory, "src", "harbor_data.h");
        var document = GameWorkspace.FindData(directory, "src", "harbor.cmdata")!;
        var data = DataSet.FromJson(File.ReadAllText(document));
        var table = data.Tables[0];
        var column = table.Columns.FindIndex(item => item.Type == DataColumnType.String);
        table.Rows[0][column] = "ZANZIBAR";
        File.WriteAllText(document, data.ToJson());

        var written = platform.WriteGeneratedSources(ClassicMacProjectSerializer.Load(path, platform.CreateWidgetRegistry()), directory);

        Assert.Contains("harbor_data.h", written);
        Assert.Contains("ZANZIBAR", File.ReadAllText(header));
    }

    /// <summary>Builds every offered template with the installed compiler; a machine without it is skipped.</summary>
    [Theory]
    [MemberData(nameof(Profiles))]
    public void EveryOfferedTemplateBuildsWithTheRealToolchain(string platformId, string profileId)
    {
        var failures = new List<string>();
        foreach (var templateId in Templates(platformId, profileId))
        {
            var plan = CreateProject(platformId, profileId, templateId, name => Environment.GetEnvironmentVariable(name), out var project);
            if (!plan.CanBuild)
            {
                return; // the compiler is not installed on this machine
            }

            project.CreateSubdirectory("build");
            foreach (var file in plan.Files)
            {
                File.WriteAllText(file.Path, file.Content);
            }

            var log = string.Empty;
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
                if (process.ExitCode != 0)
                {
                    log += output + errors.Result;
                }
            }

            if (log.Length > 0 || !File.Exists(plan.ProgramPath))
            {
                var lines = log.Split('\n').Where(line => line.Contains("rror", StringComparison.Ordinal) || line.Contains("overflow", StringComparison.Ordinal)).Take(4);
                var message = string.Join(" | ", lines);
                failures.Add($"{templateId}: {(message.Length > 0 ? message : log[..Math.Min(300, log.Length)])}");
                continue;
            }

            try
            {
                foreach (var step in plan.PostSteps ?? [])
                {
                    step();
                }
            }
            catch (InvalidDataException exception)
            {
                failures.Add($"{templateId}: {exception.Message}");
                continue;
            }

            Assert.True(File.Exists(plan.EmulatorPath), templateId);
            if (platformId == "trs80")
            {
                // The Model 4P ROM takes a boot sector that calls into page zero (CD xx 00) for a Model III package.
                var boot = File.ReadAllBytes(plan.EmulatorPath).AsSpan(Trs80Disk.HeaderSize, 256).ToArray();
                Assert.DoesNotContain(Enumerable.Range(0, 254), i => boot[i] == 0xCD && boot[i + 2] == 0);
            }
        }

        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }
}
