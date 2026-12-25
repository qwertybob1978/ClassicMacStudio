// Builds every starting template of every platform and publishes the disk, ROM or tape images under
// output/<platform>/<example>/, each with a thumbnail and a README.
//
//   export-output <repository> <work folder> [platform,platform...] [example,example...]
//   export-output <repository> --index          rewrites the index pages only
using System.Collections.Concurrent;
using System.Diagnostics;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Basic;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Dos;
using ClassicMacIde.Core.Platforms.Toolchains;
using ExportOutput;

if (args.Length < 2) { Console.Error.WriteLine("export-output <repository> <work folder>|--index [platforms] [examples]"); return 2; }
var repository = Path.GetFullPath(args[0]);
var output = Path.Combine(repository, "output");
if (args[1] == "--index") { Pages.WriteIndexes(repository); return 0; }

var work = Path.GetFullPath(args[1]);
var onlyPlatforms = args.Length > 2 && args[2] != "*" ? args[2].Split(',').ToHashSet() : null;
var onlyExamples = args.Length > 3 ? args[3].Split(',').ToHashSet() : null;

// Nothing of the machine owner's own system software may end up in an image.
var withheld = new[] { MsxDisk.SystemFilesVariable, OsborneDisk.SystemDiskVariable, "CPM128_SYSTEM_DISK" };
foreach (var variable in withheld)
{
    Environment.SetEnvironmentVariable(variable, null);
    if (!string.IsNullOrWhiteSpace(ToolDirectories.Environment(variable)))
    {
        Console.Error.WriteLine($"{variable} is set in the IDE settings; clear it before exporting, so no system files are published.");
        return 2;
    }
}

var catalog = RetroPlatformCatalog.CreateDefault();
var jobs = new List<Job>();
foreach (var platform in catalog.All)
{
    if (platform is not IDesignerPlatform designer || onlyPlatforms?.Contains(platform.Id) == false) continue;
    var templates = new Dictionary<string, RetroProjectTemplate>();
    foreach (var version in platform.Versions)
        foreach (var hardware in version.Hardware)
            foreach (var type in platform.GetSoftwareTypes(hardware))
                foreach (var template in platform.GetTemplates(version, hardware, type))
                    templates.TryAdd(template.Id, template);
    // A game that has a graphical and a text edition is published once, as the graphical one.
    foreach (var template in templates.Values.Where(t => t.Id != "blank" && !templates.ContainsKey(t.Id + "+gfx")))
    {
        var slug = template.Id.EndsWith("+gfx") ? template.Id[..^4] : template.Id;
        if (onlyExamples?.Contains(slug) == false) continue;
        jobs.Add(new Job(designer, template, slug, Profiles.For(designer, template.Id)));
    }
}

Console.WriteLine($"{jobs.Count} examples to build.");
var failures = new ConcurrentBag<string>();
var done = 0;
var results = new ConcurrentBag<(Job Job, MacTargetProfile Profile, List<string> Files)>();
Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = 4 }, job =>
{
    var target = Path.Combine(output, job.Platform.Id, job.Slug);
    var errors = new List<string>();
    foreach (var profile in job.Profiles)
    {
        try
        {
            var files = Exporter.Build(repository, Path.Combine(work, job.Platform.Id, job.Slug), target, job, profile);
            results.Add((job, profile, files));
            Console.WriteLine($"[{Interlocked.Increment(ref done)}/{jobs.Count}] {job.Platform.Id}/{job.Slug} ({profile.Id}): {string.Join(", ", files)}");
            return;
        }
        catch (Exception error)
        {
            errors.Add($"{profile.Id}: {error.Message}");
        }
    }

    if (Directory.Exists(target)) Directory.Delete(target, recursive: true);
    failures.Add($"{job.Platform.Id}/{job.Slug}: {string.Join(" | ", errors)}");
    Console.WriteLine($"[{Interlocked.Increment(ref done)}/{jobs.Count}] FAILED {job.Platform.Id}/{job.Slug}");
});

var pictures = new Thread(() =>
{
    foreach (var (job, profile, files) in results)
    {
        Pages.WriteExample(repository, Path.Combine(output, job.Platform.Id, job.Slug), job, profile, files);
    }
});
pictures.SetApartmentState(ApartmentState.STA);
pictures.Start();
pictures.Join();
Pages.WriteIndexes(repository);

Console.WriteLine($"Built {results.Count} of {jobs.Count}.");
foreach (var failure in failures.Order()) Console.WriteLine("FAILED " + failure);
return 0;
