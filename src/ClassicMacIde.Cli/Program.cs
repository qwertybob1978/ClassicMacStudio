using ClassicMacIde.Core;
using ClassicMacIde.Core.Basic;

// cms-test: runs guest test scenarios for a ClassicStudio project in an emulator.
//
//   cms-test run  <project.cmideproj> [--scenario file.json]... [--junit report.xml]
//                 [--workspace dir] [--profile id]
//   cms-test init <project.cmideproj>      writes scenarios/default.scenario.json
//
//   cms-test basic check <project.cmideproj> [--profile id]   checks a RetroBASIC project
//   cms-test basic build <project.cmideproj> [--profile id]   builds it with the platform's toolchain
//
// Exit codes: 0 all scenarios passed, 1 a scenario failed, 2 usage or setup error.
internal static class Program
{
    private const string Usage =
        "Usage:\n" +
        "  cms-test run  <project.cmideproj> [--scenario file.json]... [--junit report.xml] [--workspace dir] [--profile id]\n" +
        "  cms-test init <project.cmideproj>\n" +
        "  cms-test basic check|build <project.cmideproj> [--profile id]\n";

    public static int Main(string[] args)
    {
        try
        {
            if (args.Length >= 3 && args[0] == "basic" && args[1] is "check" or "build")
            {
                return Basic(args);
            }

            if (args.Length < 2 || args[0] is not ("run" or "init"))
            {
                Console.Error.Write(Usage);
                return 2;
            }

            var projectPath = Path.GetFullPath(args[1]);
            if (!File.Exists(projectPath))
            {
                Console.Error.WriteLine($"Project not found: {projectPath}");
                return 2;
            }

            var widgets = ClassicMacIde.Core.Platforms.Source.MacLvglForm.RegistryForProjectJson(File.ReadAllText(projectPath));
            var project = ClassicMacProjectSerializer.Load(projectPath, widgets);
            var projectDirectory = Path.GetDirectoryName(projectPath)!;
            var scenarioDirectory = Path.Combine(projectDirectory, "scenarios");
            if (args[0] == "init")
            {
                var path = Path.Combine(scenarioDirectory, "default.scenario.json");
                if (File.Exists(path))
                {
                    Console.Error.WriteLine($"{path} already exists; it was left unchanged.");
                    return 2;
                }

                Directory.CreateDirectory(scenarioDirectory);
                File.WriteAllText(
                    path,
                    MacGuestScenario.CreateDefault("Click every control", project.Controls, widgets).ToJson());
                Console.WriteLine($"Wrote {path}");
                return 0;
            }

            var scenarioFiles = new List<string>();
            string? junitPath = null;
            string? workspace = null;
            var profile = MacGuestTestRunner.DefaultProfileId;
            for (var index = 2; index < args.Length; index++)
            {
                if (index + 1 >= args.Length)
                {
                    Console.Error.Write(Usage);
                    return 2;
                }

                switch (args[index])
                {
                    case "--scenario":
                        scenarioFiles.Add(Path.GetFullPath(args[++index]));
                        break;
                    case "--junit":
                        junitPath = Path.GetFullPath(args[++index]);
                        break;
                    case "--workspace":
                        workspace = Path.GetFullPath(args[++index]);
                        break;
                    case "--profile":
                        profile = args[++index];
                        break;
                    default:
                        Console.Error.Write(Usage);
                        return 2;
                }
            }

            workspace ??= MacGuestTestRunner.FindWorkspaceRoot(AppContext.BaseDirectory) ??
                MacGuestTestRunner.FindWorkspaceRoot(Directory.GetCurrentDirectory());
            if (workspace is null)
            {
                Console.Error.WriteLine("Could not find the ClassicStudio workspace; pass --workspace.");
                return 2;
            }

            if (scenarioFiles.Count == 0 && Directory.Exists(scenarioDirectory))
            {
                scenarioFiles.AddRange(Directory.GetFiles(scenarioDirectory, "*.scenario.json").Order());
            }

            var scenarios = scenarioFiles.Count == 0
                ? [MacGuestScenario.CreateDefault("Click every control", project.Controls, widgets)]
                : scenarioFiles.Select(file => MacGuestScenario.Parse(File.ReadAllText(file))).ToList();

            var results = new List<MacGuestTestResult>();
            foreach (var scenario in scenarios)
            {
                Console.WriteLine($"Running '{scenario.Name}' on {profile}...");
                var work = Path.Combine(workspace, ".local-tools", "cms-test", Path.GetFileNameWithoutExtension(projectPath));
                var result = MacGuestTestRunner.Run(
                    workspace, project, Path.Combine(projectDirectory, "src"), work, scenario, profile);
                results.Add(result);
                Console.WriteLine(result.Passed
                    ? $"  PASS ({result.Duration.TotalSeconds:0}s)"
                    : $"  FAIL ({result.Duration.TotalSeconds:0}s)");
                foreach (var error in result.Errors)
                {
                    Console.WriteLine($"    {error}");
                }
            }

            if (junitPath is not null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(junitPath)!);
                File.WriteAllText(
                    junitPath,
                    MacGuestTestRunner.ToJUnitXml(Path.GetFileNameWithoutExtension(projectPath), results));
                Console.WriteLine($"JUnit report: {junitPath}");
            }

            return results.All(result => result.Passed) ? 0 : 1;
        }
        catch (Exception error) when (error is IOException or FormatException or ArgumentException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(error.Message);
            return 2;
        }
    }

    private static int Basic(string[] args)
    {
        var projectPath = Path.GetFullPath(args[2]);
        if (!File.Exists(projectPath))
        {
            Console.Error.WriteLine($"Project not found: {projectPath}");
            return 2;
        }

        var project = ClassicMacProjectSerializer.Load(projectPath, new DesignerWidgetRegistry([]));
        if (project.Language != ClassicMacProject.BasicLanguage)
        {
            Console.Error.WriteLine("This is not a RetroBASIC project.");
            return 2;
        }

        var profile = args.Length == 5 && args[3] == "--profile" ? args[4] : project.TargetProfileId;
        var directory = Path.GetDirectoryName(projectPath)!;
        if (args[1] == "check")
        {
            if (BasicTargets.Unsupported(project.PlatformId, profile) is { } reason)
            {
                Console.Error.WriteLine(reason);
                return 2;
            }

            var analysis = BasicFrontEnd.Analyze(directory, BasicTargets.For(project.PlatformId, profile));
            foreach (var diagnostic in analysis.Diagnostics) Console.WriteLine(diagnostic);
            return analysis.HasErrors ? 1 : 0;
        }

        var root = MacGuestTestRunner.FindWorkspaceRoot(AppContext.BaseDirectory) ??
            MacGuestTestRunner.FindWorkspaceRoot(Directory.GetCurrentDirectory()) ?? Directory.GetCurrentDirectory();
        var result = BasicBuild.Create(
            project.PlatformId, profile, Path.GetFileNameWithoutExtension(projectPath), directory, root);
        foreach (var diagnostic in result.Diagnostics) Console.WriteLine(diagnostic);
        if (result.Plan is null)
        {
            if (result.Problem is not null) Console.Error.WriteLine(result.Problem);
            return result.Problem is null ? 1 : 2;
        }

        if (!result.Plan.CanBuild)
        {
            Console.Error.WriteLine("Cannot build, missing: " + string.Join("; ", result.Plan.Missing));
            return 2;
        }

        if (!BasicBuildRunner.Execute(result.Plan, Console.WriteLine)) return 1;
        Console.WriteLine($"Built {result.Plan.ProgramPath}");
        return 0;
    }
}
