using System.Diagnostics;
using System.Text.RegularExpressions;
using ClassicMacIde.Core.Basic;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Dos;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Tests.Games;
using Xunit;

namespace ClassicMacIde.Core.Tests;

/// <summary>
/// Keeps the code of the programming courses (docs/courses) from rotting. An HTML comment before a fenced block says
/// what the block is:
/// <list type="bullet">
/// <item><c>&lt;!-- quote: path --&gt;</c>: an excerpt that must appear unchanged in that file of the repository.</item>
/// <item><c>&lt;!-- program: group/file.c [dos] [ml] --&gt;</c>: a source file of a complete program. All files of a group are
/// compiled together with gcc (unless <c>dos</c>) and Open Watcom, warnings are errors. With <c>rtos</c> the single file is a
/// FreeRTOS program, built with the build file of course 3; this needs Open Watcom and the FreeRTOS kernel.</item>
/// <item><c>&lt;!-- input: group --&gt;</c> and <c>&lt;!-- output: group --&gt;</c>: keyboard input and the exact output of that program.</item>
/// <item><c>&lt;!-- project: name templateId profileId --&gt;</c>: a fresh DOS project of the IDE, followed by any number of
/// <c>&lt;!-- edit: file --&gt;</c> (a block to find and a block that replaces it) and <c>&lt;!-- new: file --&gt;</c>.</item>
/// <item><c>&lt;!-- basic: name [c64] --&gt;</c>: the <c>src/main.bas</c> of a RetroBASIC program. It must pass the check. It is
/// translated to C and compiled with gcc; with an <c>output</c> block it is also run (the <c>input</c> block is what is typed),
/// and Open Watcom builds it for MS-DOS. With <c>c64</c> it is only checked and translated for the Commodore 64.</item>
/// </list>
/// The compilers are optional on a machine: without them the text checks still run.
/// </summary>
public sealed class CourseTests
{
    private sealed record Program(string Id, List<(string Name, string Text)> Files, bool DosOnly, string Model, bool Rtos)
    {
        public string? Input { get; set; }
        public string? Output { get; set; }
    }

    private sealed record Change(string File, string? Find, string Text);

    private sealed record Basic(string Id, string Text, bool C64)
    {
        public string? Input { get; set; }
        public string? Output { get; set; }
    }

    private sealed record Project(string Id, string TemplateId, string Profile, List<Change> Changes);

    private sealed record Course(
        List<Program> Programs, List<Project> Projects, List<(string Page, string Source, string Text)> Quotes, List<string> Pages)
    {
        public List<Basic> BasicPrograms { get; } = [];
    }

    private static readonly Regex Marker = new(@"^<!--\s*(quote|program|basic|input|output|project|edit|new)\s*:\s*(.*?)\s*-->$");
    private static readonly Lazy<Course> Content = new(Read);

    private static string? Root
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx")))
            {
                directory = directory.Parent;
            }

            return directory?.FullName;
        }
    }

    private static string Normalise(string text) => text.Replace("\r\n", "\n");

    private static Course Read()
    {
        var course = new Course([], [], [], []);
        var folder = Root is null ? null : Path.Combine(Root, "docs", "courses");
        if (folder is null || !Directory.Exists(folder))
        {
            return course;
        }

        var programs = new Dictionary<string, Program>(StringComparer.Ordinal);
        var texts = new List<(string Kind, string Id, string Text)>();
        foreach (var path in Directory.EnumerateFiles(folder, "*.md", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var page = Path.GetRelativePath(folder, path).Replace('\\', '/');
            var courseName = page.Contains('/') ? page[..page.IndexOf('/')] : "";
            course.Pages.Add(page);
            var lines = Normalise(File.ReadAllText(path)).Split('\n');
            Project? project = null;
            for (var index = 0; index < lines.Length; index++)
            {
                var match = Marker.Match(lines[index].Trim());
                if (!match.Success)
                {
                    continue;
                }

                var kind = match.Groups[1].Value;
                var words = match.Groups[2].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                switch (kind)
                {
                    case "quote":
                        course.Quotes.Add((page, words[0], Block(page, lines, ref index)));
                        break;
                    case "program":
                        var parts = words[0].Split('/', 2);
                        var id = courseName + "/" + parts[0];
                        if (!programs.TryGetValue(id, out var program))
                        {
                            program = new Program(id, [], words.Contains("dos"), words.Contains("ml") ? "ml" : "ms",
                                words.Contains("rtos"));
                            programs.Add(id, program);
                        }

                        Assert.DoesNotContain(program.Files, file => file.Name == parts[1]);
                        program.Files.Add((parts[1], Block(page, lines, ref index)));
                        break;
                    case "basic":
                        var basicId = courseName + "/" + words[0];
                        Assert.DoesNotContain(course.BasicPrograms, existing => existing.Id == basicId);
                        course.BasicPrograms.Add(new Basic(basicId, Block(page, lines, ref index), words.Contains("c64")));
                        break;
                    case "input":
                    case "output":
                        texts.Add((kind, courseName + "/" + words[0], Block(page, lines, ref index)));
                        break;
                    case "project":
                        project = new Project(courseName + "/" + words[0], words[1], words[2], []);
                        Assert.DoesNotContain(course.Projects, existing => existing.Id == project.Id);
                        course.Projects.Add(project);
                        break;
                    case "edit":
                        Assert.True(project is not null, $"{page}: 'edit' without a 'project' before it");
                        var find = Block(page, lines, ref index);
                        project.Changes.Add(new Change(words[0], find, Block(page, lines, ref index)));
                        break;
                    default:
                        Assert.True(project is not null, $"{page}: 'new' without a 'project' before it");
                        project.Changes.Add(new Change(words[0], null, Block(page, lines, ref index)));
                        break;
                }
            }
        }

        foreach (var (kind, id, text) in texts)
        {
            if (course.BasicPrograms.FirstOrDefault(item => item.Id == id) is { } basic)
            {
                if (kind == "input")
                {
                    basic.Input = text;
                }
                else
                {
                    basic.Output = text;
                }

                continue;
            }

            Assert.True(programs.ContainsKey(id), $"'{kind}' for unknown program '{id}'");
            if (kind == "input")
            {
                programs[id].Input = text;
            }
            else
            {
                programs[id].Output = text;
            }
        }

        course.Programs.AddRange(programs.Values);
        return course;
    }

    /// <summary>Reads the fenced block after line <paramref name="index"/> and leaves it on the closing fence.</summary>
    private static string Block(string page, string[] lines, ref int index)
    {
        var start = index + 1;
        while (start < lines.Length && lines[start].Trim().Length == 0)
        {
            start++;
        }

        Assert.True(start < lines.Length && lines[start].TrimStart().StartsWith("```", StringComparison.Ordinal),
            $"{page}: a fenced block is expected after line {index + 1}");
        var indent = lines[start].Length - lines[start].TrimStart().Length;
        var body = new List<string>();
        var end = start + 1;
        while (end < lines.Length && !lines[end].TrimStart().StartsWith("```", StringComparison.Ordinal))
        {
            body.Add(lines[end].Length >= indent ? lines[end][indent..] : "");
            end++;
        }

        index = end;
        return string.Join('\n', body) + "\n";
    }

    public static TheoryData<string> ProgramIds()
    {
        var data = new TheoryData<string>();
        foreach (var program in Content.Value.Programs)
        {
            data.Add(program.Id);
        }

        return data;
    }

    public static TheoryData<string> BasicIds()
    {
        var data = new TheoryData<string>();
        foreach (var program in Content.Value.BasicPrograms)
        {
            data.Add(program.Id);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(BasicIds))]
    public void CourseBasicProgramBuildsAndPrintsWhatThePageSays(string id)
    {
        var program = Content.Value.BasicPrograms.Single(item => item.Id == id);
        var directory = Directory.CreateTempSubdirectory("cms-course-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(directory, "src"));
            File.WriteAllText(BasicFrontEnd.MainPath(directory), program.Text);
            var target = program.C64 ? BasicTargets.For("c64", "c64-pal") : BasicTargets.For("dos-x86", "");
            var analysis = BasicFrontEnd.Analyze(directory, target);
            Assert.True(analysis.Program is not null, string.Join(Environment.NewLine, analysis.Diagnostics));
            var files = new Dictionary<string, string>(BasicBuild.Translate(analysis.Program, program.C64 ? "cbm" : "stdio"));
            if (program.C64 || GameHost.Gcc is not { } gcc)
            {
                return;
            }

            var keys = (program.Input ?? "").Replace("\\e", "\u001b").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n");
            files["rcon_script.h"] = "static const char rcon_script[] = \"" + keys.Replace("\u001b", "\\033") + "\";\n";
            var stage = BasicBuild.StageDirectory(directory);
            BasicBuild.WriteStage(stage, files);
            var source = Path.Combine(stage, "src");
            var executable = Path.Combine(source, "program.exe");
            var compile = Run(gcc, source, ["-std=c89", "-w", "-fwrapv", "-DRCON_SCRIPT=1", "-o", executable,
                .. Directory.GetFiles(source, "*.c")]);
            Assert.True(compile.ExitCode == 0, compile.Output);
            if (program.Output is not null)
            {
                var run = Run(executable, directory, []);
                Assert.Equal(program.Output.TrimEnd(), TrimLines(run.Output));
            }

            if (Watcom is not null && OperatingSystem.IsWindows())
            {
                var build = BasicBuild.Create("dos-x86", "dos-8088-hercules", "course", directory, Root!);
                Assert.True(build.Plan is not null, build.Problem ?? string.Join(Environment.NewLine, build.Diagnostics));
                if (build.Plan.CanBuild)
                {
                    var log = new List<string>();
                    Assert.True(BasicBuildRunner.Execute(build.Plan, log.Add), string.Join(Environment.NewLine, log));
                }
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>The output with Unix line ends and without spaces at the ends of lines.</summary>
    private static string TrimLines(string text) =>
        string.Join('\n', Normalise(text).Split('\n').Select(line => line.TrimEnd())).TrimEnd();

    public static TheoryData<string> ProjectIds()
    {
        var data = new TheoryData<string>();
        foreach (var project in Content.Value.Projects)
        {
            data.Add(project.Id);
        }

        return data;
    }

    [Fact]
    public void QuotedCodeIsStillInTheRepository()
    {
        var problems = new List<string>();
        foreach (var (page, source, text) in Content.Value.Quotes)
        {
            var path = Path.Combine(Root!, source);
            if (!File.Exists(path))
            {
                problems.Add($"{page}: '{source}' does not exist");
            }
            else if (!Normalise(File.ReadAllText(path)).Contains(text.TrimEnd('\n'), StringComparison.Ordinal))
            {
                problems.Add($"{page}: the excerpt that starts '{text.Split('\n')[0]}' is not in {source}");
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void EveryPageNamesTheAuthorAndTheCodeFollowsTheLayoutRules()
    {
        var problems = new List<string>();
        foreach (var page in Content.Value.Pages)
        {
            if (!File.ReadAllText(Path.Combine(Root!, "docs", "courses", page)).Contains("Maarten Roest", StringComparison.Ordinal))
            {
                problems.Add($"{page}: the author credit is missing");
            }
        }

        // The course's own programs follow docs/coding-standard.md. Edits of sample projects keep the older style of the
        // templates, so only the tab rule applies to them.
        foreach (var program in Content.Value.Programs)
        {
            foreach (var (name, text) in program.Files)
            {
                if (text.Contains('\t') || text.Split('\n').Any(line => line.Length > 100))
                {
                    problems.Add($"{program.Id}/{name}: tab character or a line over 100 characters");
                }
            }
        }

        foreach (var program in Content.Value.BasicPrograms)
        {
            if (program.Text.Contains('\t') || program.Text.Split('\n').Any(line => line.Length > 100))
            {
                problems.Add($"{program.Id}: tab character or a line over 100 characters");
            }
        }

        foreach (var project in Content.Value.Projects.Where(project => project.Changes.Any(change => change.Text.Contains('\t'))))
        {
            problems.Add($"{project.Id}: tab character");
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Theory]
    [MemberData(nameof(ProgramIds))]
    public void CourseProgramBuildsAndPrintsWhatThePageSays(string id)
    {
        var program = Content.Value.Programs.Single(item => item.Id == id);
        var directory = Directory.CreateTempSubdirectory("cms-course-").FullName;
        try
        {
            foreach (var (name, text) in program.Files)
            {
                File.WriteAllText(Path.Combine(directory, name), text);
            }

            if (program.Rtos)
            {
                BuildRtosProgram(Assert.Single(program.Files).Name, directory);
                return;
            }

            var sources = program.Files.Select(file => file.Name).Where(name => name.EndsWith(".c", StringComparison.Ordinal)).ToArray();
            if (!program.DosOnly && GameHost.Gcc is { } gcc)
            {
                var compile = Run(gcc, directory, ["-std=c99", "-Wall", "-Wextra", "-Werror", "-o", "host.exe", .. sources]);
                Assert.True(compile.ExitCode == 0, compile.Output);
                if (program.Output is not null)
                {
                    var run = Run(Path.Combine(directory, "host.exe"), directory, [], program.Input);
                    Assert.Equal(program.Output.TrimEnd(), Normalise(run.Output).TrimEnd());
                }
            }

            if (Watcom is { } watcom)
            {
                var compile = Run(Path.Combine(watcom, "binnt64", "wcl.exe"), directory,
                    ["-q", "-bt=dos", "-za99", "-wx", "-we", "-m" + program.Model[1], "-fe=dos.exe", .. sources], environment: WatcomEnvironment(watcom));
                Assert.True(compile.ExitCode == 0, compile.Output);
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static void BuildRtosProgram(string source, string directory)
    {
        var kernel = DosToolchain.Locate([AppContext.BaseDirectory]).KernelDirectory;
        if (Watcom is not { } watcom || kernel is null || !OperatingSystem.IsWindows())
        {
            return;
        }

        var environment = WatcomEnvironment(watcom);
        environment["FREERTOS_KERNEL"] = kernel;
        var build = Run(Path.Combine(Environment.SystemDirectory, "cmd.exe"), directory,
            ["/d", "/c", Path.Combine(Root!, "docs", "courses", "03-freertos", "code", "build.bat"), source], environment: environment);
        Assert.True(build.ExitCode == 0, build.Output);
        Assert.True(File.Exists(Path.Combine(directory, Path.ChangeExtension(source, ".exe"))), build.Output);
    }

    [Theory]
    [MemberData(nameof(ProjectIds))]
    public void CourseProjectChangesApplyAndBuild(string id)
    {
        var project = Content.Value.Projects.Single(item => item.Id == id);
        var directory = Directory.CreateTempSubdirectory("cms-course-").FullName;
        try
        {
            ExampleGames.Create("dos-x86", project.TemplateId, directory, project.Profile);
            foreach (var change in project.Changes)
            {
                var path = Path.Combine(directory, change.File);
                if (change.Find is null)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    File.WriteAllText(path, change.Text);
                    continue;
                }

                var text = Normalise(File.ReadAllText(path));
                var find = change.Find.TrimEnd('\n');
                var first = text.IndexOf(find, StringComparison.Ordinal);
                Assert.True(first >= 0 && text.IndexOf(find, first + 1, StringComparison.Ordinal) < 0,
                    $"{id}: the text to find must occur exactly once in {change.File}:\n{find}");
                File.WriteAllText(path, text[..first] + change.Text.TrimEnd('\n') + text[(first + find.Length)..]);
            }

            var source = Path.Combine(directory, "src");
            if (project.TemplateId.EndsWith("+gfx", StringComparison.Ordinal) && GameHost.Gcc is { } gcc)
            {
                var host = Directory.CreateDirectory(Path.Combine(directory, "host")).FullName;
                foreach (var name in new[] { "retro_gfx_host.h", "retro_gfx_host.c" })
                {
                    using var stream = typeof(PortableGameTemplate).Assembly.GetManifestResourceStream("ClassicMacIde.Games." + name)!;
                    using var reader = new StreamReader(stream);
                    File.WriteAllText(Path.Combine(host, name), reader.ReadToEnd());
                }

                var sources = Directory.GetFiles(source, "*.c")
                    .Where(file => !Path.GetFileName(file).StartsWith("retro_gfx_", StringComparison.Ordinal));
                var compile = Run(gcc, host, ["-std=gnu99", "-DRETRO_GRAPHICS=1", "-I", source, "-I", host, "-o", "game.exe",
                    .. sources, "retro_gfx_host.c"]);
                Assert.True(compile.ExitCode == 0, compile.Output);
            }

            // New files under tests/ are test programs of the reader: they must build, and pass on this PC.
            foreach (var test in project.Changes.Where(change => change.Find is null && change.File.StartsWith("tests/", StringComparison.Ordinal)))
            {
                if (GameHost.Gcc is { } hostCompiler)
                {
                    var compile = Run(hostCompiler, directory, ["-std=gnu99", "-I", source, "-o", "check.exe", test.File]);
                    Assert.True(compile.ExitCode == 0, compile.Output);
                    var run = Run(Path.Combine(directory, "check.exe"), directory, []);
                    Assert.True(run.ExitCode == 0, run.Output);
                }

                if (Watcom is { } compiler)
                {
                    var compile = Run(Path.Combine(compiler, "binnt64", "wcl.exe"), directory,
                        ["-q", "-za99", "-bt=dos", "-ml", "-i=src", "-fe=check.exe", test.File], environment: WatcomEnvironment(compiler));
                    Assert.True(compile.ExitCode == 0, compile.Output);
                }
            }

            if (Watcom is { } watcom && OperatingSystem.IsWindows())
            {
                var profile = DesignerPlatforms.For("dos-x86").TargetProfiles.First(item => item.Id == project.Profile);
                var environment = WatcomEnvironment(watcom);
                environment["FREERTOSX86_DISPLAY"] = PcemInstall.DisplayBackendFor(profile);
                var tools = DosToolchain.Locate([AppContext.BaseDirectory]);
                if (tools.KernelDirectory is { } kernel)
                {
                    environment["FREERTOS_KERNEL"] = kernel;
                }
                else if (!File.Exists(Path.Combine(source, "retro_game.h")) && !File.Exists(Path.Combine(source, "retro_gfx.h")))
                {
                    return; // a form project needs the FreeRTOS kernel
                }

                var build = Run(Path.Combine(Environment.SystemDirectory, "cmd.exe"), directory,
                    ["/d", "/c", Path.Combine(Root!, "platforms", "dos", "runtime", "build.bat"), directory], environment: environment);
                Assert.True(build.ExitCode == 0, build.Output);
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string? Watcom
    {
        get
        {
            var home = Environment.GetEnvironmentVariable("WATCOM");
            home = string.IsNullOrWhiteSpace(home) ? @"C:\WATCOM" : home;
            return File.Exists(Path.Combine(home, "binnt64", "wcl.exe")) ? home : null;
        }
    }

    private static Dictionary<string, string> WatcomEnvironment(string watcom) => new()
    {
        ["WATCOM"] = watcom,
        ["INCLUDE"] = Path.Combine(watcom, "h"),
        ["PATH"] = Path.Combine(watcom, "binnt64") + Path.PathSeparator + Path.Combine(watcom, "binw") +
            Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"),
    };

    private static (int ExitCode, string Output) Run(string file, string directory, string[] arguments,
        string? input = null, Dictionary<string, string>? environment = null)
    {
        var info = new ProcessStartInfo(file)
        {
            WorkingDirectory = directory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        // MinGW's cc1 and the programs it builds load their DLLs from the compiler folder.
        if (GameHost.Gcc is { } gcc && Path.GetDirectoryName(gcc) is { } bin)
        {
            info.Environment["PATH"] = bin + Path.PathSeparator + info.Environment["PATH"];
        }

        foreach (var (name, value) in environment ?? [])
        {
            info.Environment[name] = value;
        }

        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        process.StandardInput.Write(input ?? "");
        process.StandardInput.Close();
        if (!process.WaitForExit(180_000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException(file);
        }

        return (process.ExitCode, output.Result + error.Result);
    }
}
