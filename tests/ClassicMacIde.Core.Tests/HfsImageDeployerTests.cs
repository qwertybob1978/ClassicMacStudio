using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public sealed class HfsImageDeployerTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), "cms-hfs-" + Guid.NewGuid().ToString("N"));

    public HfsImageDeployerTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void QuoteEscapesSingleQuotes() =>
        Assert.Equal("'it'\\''s'", HfsImageDeployer.Quote("it's"));

    [Fact]
    public void FindMacBinarySkipsIntermediateFilesAndPicksTheNewest()
    {
        File.WriteAllText(Path.Combine(_dir, "App.code.bin"), "x");
        File.WriteAllText(Path.Combine(_dir, "x.rsrc.bin"), "x");
        File.WriteAllText(Path.Combine(_dir, "Old.bin"), "x");
        File.SetLastWriteTimeUtc(Path.Combine(_dir, "Old.bin"), new DateTime(2020, 1, 1));
        File.WriteAllText(Path.Combine(_dir, "App.bin"), "x");

        Assert.Equal(Path.Combine(_dir, "App.bin"), HfsImageDeployer.FindMacBinary(_dir));
        Assert.Null(HfsImageDeployer.FindMacBinary(Path.Combine(_dir, "missing")));
    }

    [Fact]
    public async Task CreateRefusesToOverwriteAndValidatesArguments()
    {
        var existing = Path.Combine(_dir, "a.dsk");
        File.WriteAllText(existing, "data");

        await Assert.ThrowsAsync<IOException>(() =>
            HfsImageDeployer.CreateBlankImageAsync(existing, 800, "Vol"));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            HfsImageDeployer.CreateBlankImageAsync(Path.Combine(_dir, "b.dsk"), 10, "Vol"));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            HfsImageDeployer.CreateBlankImageAsync(Path.Combine(_dir, "c.dsk"), 800, "bad:name"));
        Assert.Equal("data", File.ReadAllText(existing));
    }

    [RetroFact]
    public async Task BuiltAppIsCopiedIntoAnHfsImageAndCanBeReplaced()
    {
        var project = ClassicMacProjectSerializer.Load(
            Path.Combine(AppContext.BaseDirectory, "Samples", "Notepad.cmideproj"),
            ClassicMacWidgetCatalog.CreateRegistry());
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "ClassicMacIde.slnx")))
        {
            root = root.Parent!;
        }

        var (success, output) = RetroCompileTests.Compile(
            project,
            Path.Combine(root.FullName, "tutorial", "samples", "notepad", "src"),
            "deploy");
        Assert.True(success, output);
        var bin = HfsImageDeployer.FindMacBinary(
            Path.Combine(root.FullName, ".local-tools", "compile-tests", "deploy", "build"));
        Assert.NotNull(bin);
        var image = Path.Combine(_dir, "disk.dsk");

        await HfsImageDeployer.CreateBlankImageAsync(image, 1600, "Deploy");
        Assert.Empty(await HfsImageDeployer.ListAsync(image));
        await HfsImageDeployer.DeployAsync(image, bin!);
        await HfsImageDeployer.DeployAsync(image, bin!); // replacing must also work

        var files = await HfsImageDeployer.ListAsync(image);
        Assert.Equal([Path.GetFileNameWithoutExtension(bin!)], files);
    }
}
