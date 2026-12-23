using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public sealed class MacBuildFilesTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), "cms-build-" + Guid.NewGuid().ToString("N"));

    public MacBuildFilesTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static GeneratedMacForm Form(string c = "c") =>
        new(c, "h", "r", "cmake", "main");

    [Fact]
    public void UnchangedGeneratedFilesAreNotRewrittenSoTheirTimestampsHold()
    {
        MacProjectSourceWriter.WriteGeneratedFiles(Form(), _dir);
        var path = Path.Combine(_dir, "designer_form.c");
        var stamp = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(path, stamp);

        var written = MacProjectSourceWriter.WriteGeneratedFiles(Form(), _dir);

        Assert.Empty(written);
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(path));
    }

    [Fact]
    public void OnlyChangedFilesAreRewritten()
    {
        MacProjectSourceWriter.WriteGeneratedFiles(Form("one"), _dir);

        var written = MacProjectSourceWriter.WriteGeneratedFiles(Form("two"), _dir);

        Assert.Equal(["designer_form.c"], written);
        Assert.EndsWith("two", File.ReadAllText(Path.Combine(_dir, "designer_form.c")));
    }

    [Fact]
    public void UserFilesAreCreatedOnceAndNeverOverwritten()
    {
        MacProjectSourceWriter.WriteGeneratedFiles(Form(), _dir);
        File.WriteAllText(Path.Combine(_dir, "main.c"), "mine");

        MacProjectSourceWriter.WriteGeneratedFiles(Form("other"), _dir);

        Assert.Equal("mine", File.ReadAllText(Path.Combine(_dir, "main.c")));
        Assert.True(File.Exists(Path.Combine(_dir, "user_events.c")));
    }

    [Fact]
    public void CleanRemovesOnlyTheBuildDirectoryAndReportsBytes()
    {
        var project = Path.Combine(_dir, "P.cmideproj");
        File.WriteAllText(project, "{}");
        Directory.CreateDirectory(Path.Combine(_dir, "src"));
        File.WriteAllText(Path.Combine(_dir, "src", "main.c"), "keep");
        var build = Path.Combine(_dir, ".build", "sub");
        Directory.CreateDirectory(build);
        File.WriteAllText(Path.Combine(build, "a.bin"), new string('x', 1000));

        var freed = MacBuildCleaner.Clean(project);

        Assert.Equal(1000, freed);
        Assert.False(Directory.Exists(Path.Combine(_dir, ".build")));
        Assert.True(File.Exists(Path.Combine(_dir, "src", "main.c")));
        Assert.True(File.Exists(project));
    }

    [Fact]
    public void CleanWithNothingToCleanIsHarmless() =>
        Assert.Equal(0, MacBuildCleaner.Clean(Path.Combine(_dir, "P.cmideproj")));

    [Fact]
    public void CleanRefusesADriveRoot() =>
        Assert.Throws<InvalidOperationException>(() =>
            MacBuildCleaner.Clean(Path.Combine(Path.GetPathRoot(_dir)!, "P.cmideproj")));

    [RetroFact]
    public async Task WorkspaceBuildReusesRetro68ObjectsUntilCleaned()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "ClassicMacIde.slnx")))
        {
            root = root.Parent!;
        }

        var work = Path.Combine(root.FullName, ".local-tools", "compile-tests", "incremental " + Guid.NewGuid().ToString("N"));

        var project = ClassicMacProjectSerializer.Load(
            Path.Combine(root.FullName, "tutorial", "samples", "notepad", "Notepad.cmideproj"),
            ClassicMacWidgetCatalog.CreateRegistry());
        var source = Path.Combine(work, "src");
        Directory.CreateDirectory(source);
        foreach (var file in Directory.GetFiles(
                     Path.Combine(root.FullName, "tutorial", "samples", "notepad", "src")))
        {
            File.Copy(file, Path.Combine(source, Path.GetFileName(file)));
        }

        var projectPath = Path.Combine(work, "Notepad.cmideproj");
        var build = MacBuildCleaner.BuildDirectoryFor(projectPath);
        var script = Path.Combine(root.FullName, "scripts", "windows", "build-and-run-mac-se.ps1");
        try
        {
            MacProjectSourceWriter.Write(
                project, source, "DesignerForm",
                ClassicMacWidgetCatalog.CreateRegistry(),
                ClassicMacNonVisualComponentCatalog.CreateRegistry());

            var first = await Build(script, source, build);
            Assert.Contains("Building C object", first, StringComparison.Ordinal);
            Assert.True(File.Exists(Path.Combine(build, "DesignerForm.dsk")));
            Assert.True(File.Exists(Path.Combine(build, "DesignerForm.code.bin.gdb")));
            Assert.NotNull(HfsImageDeployer.FindMacBinary(build));

            var second = await Build(script, source, build);
            Assert.DoesNotContain("Building C object", second, StringComparison.Ordinal);

            Assert.True(MacBuildCleaner.Clean(projectPath) > 0);
            Assert.False(Directory.Exists(build));
            Assert.Contains("Building C object", await Build(script, source, build), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(work, recursive: true);
        }
    }

    private static async Task<string> Build(string script, string source, string build)
    {
        var start = new System.Diagnostics.ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in new[]
        {
            "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", script, "-BuildOnly",
            "-SourceDirectory", source, "-BuildDirectory", build, "-AppName", "DesignerForm",
            "-Retro68Toolchain", "~/retro68-build/toolchain",
        })
        {
            start.ArgumentList.Add(argument);
        }

        using var process = System.Diagnostics.Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            throw;
        }

        var output = await stdout + await stderr;
        Assert.True(process.ExitCode == 0, output);
        return output;
    }
}
