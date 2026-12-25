using System.Diagnostics;
using System.Text;
using System.Text.Json;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Basic;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Dos;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ExportOutput;

internal sealed record Job(IDesignerPlatform Platform, RetroProjectTemplate Template, string Slug, IReadOnlyList<MacTargetProfile> Profiles);

internal static class Profiles
{
    /// <summary>The profile an example is built for, followed by the ones to try when it does not fit that machine.</summary>
    public static IReadOnlyList<MacTargetProfile> For(IDesignerPlatform platform, string templateId)
    {
        var all = platform.TargetProfiles;
        var preferred = platform.Id == "dos-x86"
            ? templateId.EndsWith("+gfx") || templateId == "spreadsheet" ? "dos-80386-vga" : "dos-8088-hercules"
            : all[0].Id;
        return [.. all.OrderByDescending(profile => profile.Id == preferred).Take(4)];
    }
}

internal static class Exporter
{
    public static List<string> Build(string repository, string work, string target, Job job, MacTargetProfile profile)
    {
        if (Directory.Exists(work)) Directory.Delete(work, recursive: true);
        Directory.CreateDirectory(work);
        var name = string.Concat(job.Slug.Split('-').Select(word => char.ToUpperInvariant(word[0]) + word[1..]));
        var projectFile = Path.Combine(work, name + ".cmideproj");
        GameWorkspace.CreateProject(job.Platform, job.Template.Id, profile, projectFile);
        // Only the language is needed, so the form itself (with its platform's own widgets) is not loaded.
        using var json = JsonDocument.Parse(File.ReadAllText(projectFile));
        var basic = json.RootElement.EnumerateObject().Any(property =>
            property.Name.Equals("language", StringComparison.OrdinalIgnoreCase) && property.Value.GetString() == ClassicMacProject.BasicLanguage);
        var platformId = job.Platform.Id;

        var built = new List<string>();
        if (platformId == "mac" && !basic)
        {
            var build = Path.Combine(work, "build");
            Run(work, "powershell.exe", ["-NoProfile", "-ExecutionPolicy", "Bypass", "-File",
                Path.Combine(repository, "scripts", "windows", "build-and-run-mac-se.ps1"),
                "-TargetProfileId", profile.Id, "-SourceDirectory", Path.Combine(work, "src"), "-BuildDirectory", build,
                "-AppName", "DesignerForm", "-Retro68Toolchain", ToolDirectories.Retro68Toolchain, "-BuildOnly"],
                ToolDirectories.MacScriptEnvironment().ToDictionary(pair => pair.Key, pair => pair.Value));
        }
        else if (platformId == "dos-x86" && !basic)
        {
            Run(work, "cmd.exe", ["/c", Path.Combine(repository, "platforms", "dos", "runtime", "build.bat"), work],
                new Dictionary<string, string> { ["FREERTOSX86_DISPLAY"] = PcemInstall.DisplayBackendFor(profile) });
        }
        else
        {
            SourceBuildPlan plan;
            if (basic)
            {
                var result = BasicBuild.Create(platformId, profile.Id, name, work, repository);
                plan = result.Plan ?? throw new InvalidOperationException(result.Problem ?? string.Join("; ", result.Diagnostics));
            }
            else
            {
                plan = SourceBuildPlan.Create(platformId, profile.Id, name, work, repository);
            }

            if (!plan.CanBuild) throw new InvalidOperationException("missing " + string.Join("; ", plan.Missing));
            Directory.CreateDirectory(Path.Combine(work, "build"));
            var apple = platformId == "apple2";
            foreach (var copy in plan.Copies)
            {
                if (apple && Path.GetFileName(copy.Source).StartsWith("ProDOS", StringComparison.OrdinalIgnoreCase))
                {
                    BlankProDosDisk(plan, copy.Destination);
                }
                else
                {
                    File.Copy(copy.Source, copy.Destination, overwrite: true);
                }
            }

            foreach (var file in plan.Files) File.WriteAllText(file.Path, file.Content);
            foreach (var step in plan.Steps)
            {
                // The blank disk has no system files for the plan to delete.
                if (apple && step.Arguments.Contains("-d")) continue;
                Run(step.WorkingDirectory, step.FileName, step.Arguments, step.Environment, step.StdinFile);
            }

            foreach (var action in plan.PostSteps ?? []) action();
            if (apple)
            {
                // AppleCommander writes a boot block; a data disk needs none.
                var disk = File.ReadAllBytes(plan.ProgramPath);
                Array.Clear(disk, 0, 1024);
                File.WriteAllBytes(plan.ProgramPath, disk);
            }

            built.AddRange(new[] { plan.ProgramPath, plan.RunPath, plan.CartridgePath }.OfType<string>().Where(File.Exists));
        }

        var published = new List<(string Name, byte[] Data)>();
        // What Create Disk Image in the IDE would take: the program, or the disk the build already wrote.
        var program = ProjectDiskImage.FindBuild(projectFile, platformId) ?? built.FirstOrDefault()
            ?? throw new InvalidOperationException("the build left no program");
        if (platformId == "mac")
        {
            published.Add((job.Slug + ".dsk", File.ReadAllBytes(program)));
        }
        else
        {
            if (ProjectDiskImage.ForPlatform(platformId) is { } medium && platformId != "apple2")
            {
                var image = ProjectDiskImage.Create(platformId, program, medium);
                published.Add((job.Slug + medium.Extension, image.Data));
            }

            foreach (var file in built.Count > 0 ? built : new List<string> { program })
            {
                var extension = Path.GetExtension(file).ToLowerInvariant();
                // Intermediate files are not downloads; a program file is, beside its disk.
                if (extension is ".com" or ".exe" or ".xex" or ".bin" or "" or ",ff8" && published.Count > 0) continue;
                if (published.All(item => item.Name != job.Slug + extension)) published.Add((job.Slug + extension, File.ReadAllBytes(file)));
            }
        }

        // Only what the machine can load: these builds also leave intermediate files.
        if (platformId == "msx" && program.EndsWith(".rom", StringComparison.OrdinalIgnoreCase))
        {
            published = [(job.Slug + ".rom", File.ReadAllBytes(program))];
        }
        else if (platformId == "cpc")
        {
            published.RemoveAll(item => !item.Name.EndsWith(".dsk", StringComparison.OrdinalIgnoreCase));
        }
        else if (platformId == "sorcerer")
        {
            var stem = Path.Combine(Path.GetDirectoryName(program)!, Path.GetFileNameWithoutExtension(program));
            published =
            [
                (job.Slug + ".srr", File.ReadAllBytes(stem + ".srr")),
                (job.Slug + "-quick.bin", File.ReadAllBytes(stem + "-quick.bin")),
            ];
        }

        if (published.Count == 0) throw new InvalidOperationException("nothing to publish");
        if (Directory.Exists(target)) Directory.Delete(target, recursive: true);
        Directory.CreateDirectory(target);
        foreach (var (file, data) in published) File.WriteAllBytes(Path.Combine(target, file), data);
        return [.. published.Select(item => item.Name)];
    }

    /// <summary>A new, empty ProDOS volume instead of the copy of Apple's ProDOS disk that the IDE runs programs from.</summary>
    private static void BlankProDosDisk(SourceBuildPlan plan, string path)
    {
        var step = plan.Steps.First(item => Path.GetFileName(item.FileName).Equals("ac.exe", StringComparison.OrdinalIgnoreCase));
        Run(Path.GetDirectoryName(path)!, step.FileName, ["-pro140", path, "CLASSIC"], step.Environment);
    }

    private static void Run(string directory, string fileName, IEnumerable<string> arguments,
        IReadOnlyDictionary<string, string>? environment = null, string? stdinFile = null)
    {
        var start = new ProcessStartInfo(fileName)
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        foreach (var (key, value) in environment ?? new Dictionary<string, string>()) start.Environment[key] = value;
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (stdinFile is not null)
        {
            using var input = File.OpenRead(stdinFile);
            input.CopyTo(process.StandardInput.BaseStream);
        }

        process.StandardInput.Close();
        if (!process.WaitForExit(TimeSpan.FromMinutes(10)))
        {
            process.Kill(entireProcessTree: true);
            throw new InvalidOperationException($"{Path.GetFileName(fileName)} did not finish in ten minutes");
        }

        if (process.ExitCode != 0)
        {
            var text = (output.Result + error.Result).Trim();
            throw new InvalidOperationException($"{Path.GetFileName(fileName)} exit {process.ExitCode}: {text[Math.Max(0, text.Length - 300)..].ReplaceLineEndings(" ")}");
        }
    }
}
