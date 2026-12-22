using ClassicMacIde.Core;

// cms-test: runs guest test scenarios for a ClassicMacStudio project in an emulator.
//
//   cms-test run  <project.cmideproj> [--scenario file.json]... [--junit report.xml]
//                 [--workspace dir] [--profile id]
//   cms-test init <project.cmideproj>      writes scenarios/default.scenario.json
//
// Exit codes: 0 all scenarios passed, 1 a scenario failed, 2 usage or setup error.
internal static class Program
{
    private const string Usage =
        "Usage:\n" +
        "  cms-test run  <project.cmideproj> [--scenario file.json]... [--junit report.xml] [--workspace dir] [--profile id]\n" +
        "  cms-test init <project.cmideproj>\n";

    public static int Main(string[] args)
    {
        try
        {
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
                Console.Error.WriteLine("Could not find the ClassicMacStudio workspace; pass --workspace.");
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
}

