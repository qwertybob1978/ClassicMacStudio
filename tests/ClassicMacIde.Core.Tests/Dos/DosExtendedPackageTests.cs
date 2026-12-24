using System.Diagnostics;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Dos;
using Xunit;

namespace ClassicMacIde.Core.Tests.Dos;

/// <summary>The opt-in "Extended PC" package (PicoMEM and EMS API): adding and removing it, the library's logic against a
/// simulated card and EMS driver (compiled with Open Watcom and run on the host), and DOS builds that link it.</summary>
public sealed class DosExtendedPackageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "dosxpc-" + Guid.NewGuid().ToString("N"));

    public DosExtendedPackageTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }

    private static string? WatcomRoot()
    {
        var watcom = Environment.GetEnvironmentVariable("WATCOM");
        if (string.IsNullOrWhiteSpace(watcom))
        {
            watcom = @"C:\WATCOM";
        }

        return OperatingSystem.IsWindows() && File.Exists(Path.Combine(watcom, "binnt64", "wcl386.exe")) ? watcom : null;
    }

    private static (int ExitCode, string Log) Run(string file, string directory, IEnumerable<string> arguments,
        params (string Name, string Value)[] environment)
    {
        var info = new ProcessStartInfo(file)
        {
            WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true,
            UseShellExecute = false, CreateNoWindow = true,
        };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        foreach (var (name, value) in environment)
        {
            info.Environment[name] = value;
        }

        using var process = Process.Start(info)!;
        var errors = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output + errors.Result);
    }

    [Fact]
    public void EnableAddsTheApiWithItsLicenceHeaderAndDisableKeepsUserFiles()
    {
        Assert.False(DosExtendedPackage.IsEnabled(_root));

        var written = DosExtendedPackage.Enable(_root);

        Assert.True(DosExtendedPackage.IsEnabled(_root));
        Assert.Equal(DosExtendedPackage.FileNames.Count, written.Count);
        var header = File.ReadAllText(Path.Combine(_root, "extended", "xpc.h"));
        Assert.True(LicenseHeader.HasHeader(header));
        Assert.Contains("int xpc_ems_alloc(", header);
        Assert.Contains("int xpc_command(", header);
        Assert.Empty(DosExtendedPackage.Enable(_root));
        Assert.Empty(DosExtendedPackage.ModifiedFiles(_root));

        File.AppendAllText(Path.Combine(_root, "extended", "xpc_card.c"), "/* mine */\n");
        File.WriteAllText(Path.Combine(_root, "extended", "own.c"), "int own;\n");
        Assert.Equal(["extended/xpc_card.c"], DosExtendedPackage.ModifiedFiles(_root));

        DosExtendedPackage.Disable(_root);

        Assert.False(DosExtendedPackage.IsEnabled(_root));
        Assert.Equal(["own.c"], Directory.GetFiles(Path.Combine(_root, "extended")).Select(Path.GetFileName));
    }

    [Fact]
    public void EveryShippedSourceIsEmbedded()
    {
        var shipped = Directory.GetFiles(Path.Combine(RepoRoot(), "platforms", "dos", "runtime", "extended"))
            .Select(Path.GetFileName).Order(StringComparer.Ordinal);
        Assert.Equal(DosExtendedPackage.FileNames.Order(StringComparer.Ordinal), shipped);
    }

    [Fact]
    public void ProjectTemplatesKeepThePackage()
    {
        var workspace = Path.Combine(_root, "work");
        Directory.CreateDirectory(workspace);
        var project = Path.Combine(workspace, "Demo.cmideproj");
        File.WriteAllText(project, "{}");
        DosExtendedPackage.Enable(workspace);
        var package = Path.Combine(_root, "demo" + ProjectPackage.Extension);

        ProjectPackage.Save(project, package);

        using var archive = System.IO.Compression.ZipFile.OpenRead(package);
        Assert.Contains(archive.Entries, entry => entry.FullName == "extended/xpc.h");
    }

    [Theory]
    [InlineData("none")]
    [InlineData("card")]
    [InlineData("ems")]
    public void LibraryPassesAgainstASimulatedCardAndEmsDriver(string part)
    {
        var watcom = WatcomRoot();
        if (watcom is null)
        {
            return; // Open Watcom is not installed: the compile-and-run check is skipped
        }

        foreach (var name in new[] { "xpc.h", "xpc_hw.h", "xpc_card.c", "xpc_ems.c" })
        {
            File.Copy(Path.Combine(RepoRoot(), "platforms", "dos", "runtime", "extended", name), Path.Combine(_root, name));
        }

        File.Copy(Path.Combine(RepoRoot(), "tests", "dos-extended", "xpc_sim_test.c"), Path.Combine(_root, "t.c"));
        var bin = Path.Combine(watcom, "binnt64");
        var (exit, log) = Run(Path.Combine(bin, "wcl386.exe"), _root,
            ["-q", "-bt=nt", "-l=nt", "-za99", "-we", "-fe=t.exe", "t.c", "xpc_card.c", "xpc_ems.c"],
            ("WATCOM", watcom),
            ("INCLUDE", Path.Combine(watcom, "h", "nt") + ";" + Path.Combine(watcom, "h")),
            ("PATH", bin + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH")));
        Assert.True(exit == 0, log);

        var (testExit, output) = Run(Path.Combine(_root, "t.exe"), _root, [part]);
        Assert.True(testExit == 0, output);
        Assert.Contains("0 failures", output);
    }

    [Fact]
    public void DosCheckProgramCompilesForAnEightyEightySix()
    {
        var watcom = WatcomRoot();
        if (watcom is null)
        {
            return;
        }

        DosExtendedPackage.Enable(_root);
        File.Copy(Path.Combine(RepoRoot(), "tests", "dos-extended", "xpc_dos_check.c"), Path.Combine(_root, "extended", "check.c"));
        var bin = Path.Combine(watcom, "binnt64");
        var (exit, log) = Run(Path.Combine(bin, "wcl.exe"), Path.Combine(_root, "extended"),
            ["-q", "-we", "-za99", "-bt=dos", "-0", "-ml", "-os", "-fe=CHECK.EXE", "check.c", "xpc_card.c", "xpc_ems.c", "xpc_hw.c"],
            ("WATCOM", watcom),
            ("INCLUDE", Path.Combine(watcom, "h")),
            ("PATH", bin + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH")));
        Assert.True(exit == 0, log);
    }

    /// <summary>build.bat links the package into every kind of DOS program (the FreeRTOS GUI when the kernel is there).</summary>
    [Theory]
    [InlineData("portable-puzzle", "dos-8088-hercules", "main.c", false)]
    [InlineData("depot-shift+gfx", "dos-8088-hercules", "main.c", false)]
    [InlineData("spreadsheet", "dos-80386-vga", "ss_dos.c", false)]
    [InlineData("word-processor-text", "dos-8088-hercules", "wp_dos_text.c", false)]
    [InlineData("hello", "dos-8088-hercules", "user_events.c", true)]
    public void BuildScriptLinksThePackageForUserCode(string templateId, string profileId, string userFileName, bool needsKernel)
    {
        var tools = DosToolchain.Locate([AppContext.BaseDirectory]);
        if (!OperatingSystem.IsWindows() || tools.GetMissing(needsKernel).Count > 0)
        {
            return;
        }

        var platform = new DosRetroPlatform();
        var profile = TargetProfileCatalog.Find(profileId)!;
        var template = platform.CreateProject(templateId, "Demo", profile);
        var source = Path.Combine(_root, "generated");
        Directory.CreateDirectory(source);
        foreach (var (name, content) in template.SourceFiles)
        {
            File.WriteAllText(Path.Combine(source, name), content);
        }

        platform.WriteGeneratedSources(template.Project, _root);
        DosExtendedPackage.Enable(_root);
        const string call = "\n#include \"xpc.h\"\nint demo_probe(void) { unsigned short h; xpc_init(); " +
            "return xpc_ems_alloc(4, &h) + xpc_mouse_enable(1); }\n";
        var userFile = Path.Combine(source, userFileName);
        File.AppendAllText(userFile, call);

        var (exit, log) = Run(Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe", _root,
            ["/d", "/c", Path.Combine(tools.RuntimeDirectory!, "build.bat"), _root],
            ("WATCOM", tools.WatcomDirectory!),
            ("FREERTOS_KERNEL", tools.KernelDirectory ?? ""));

        Assert.True(exit == 0, log);
        Assert.True(File.Exists(Path.Combine(_root, "build", "FRTOSGUI.EXE")), log);
        Assert.True(File.Exists(Path.Combine(_root, "build", "xpc_card.obj")), log);
    }
}
