using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public class MemoryReportTests
{
    // Output of m68k-apple-macos-size on the real Notepad build.
    private const string RealSize =
        "   text\t   data\t    bss\t    dec\t    hex\tfilename\n" +
        "  12864\t   1648\t    992\t  15504\t   3c90\tDesignerForm.code.bin.gdb\n";

    [Fact]
    public void ParsesRealBerkeleySizeOutput()
    {
        var size = MemoryReport.ParseSize(RealSize);

        Assert.Equal((12864L, 1648L, 992L), size);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("size: 'x': No such file")]
    public void UnparseableOutputIsNull(string? output) =>
        Assert.Null(MemoryReport.ParseSize(output));

    [Fact]
    public void RealNotepadFitsComfortablyInTheDefaultPartition()
    {
        var report = new MemoryReport(12864, 1648, 992, 256, 256);

        Assert.Equal(15504, report.StaticBytes);
        Assert.Equal((256 * 1024) - 15504 - (24 * 1024), report.EstimatedHeapBytes(256));
        var finding = Assert.Single(report.Evaluate());
        Assert.Equal(MemoryFindingLevel.Info, finding.Level);
    }

    [Fact]
    public void TinyMinimumPartitionIsAnError()
    {
        var report = new MemoryReport(60_000, 5_000, 5_000, 256, 64);

        var finding = Assert.Single(report.Evaluate(), f => f.Level == MemoryFindingLevel.Error);
        Assert.Contains("minimum partition (64 KB)", finding.Message);
    }

    [Fact]
    public void LowButPositiveHeapIsAWarning()
    {
        // 64 KB partition: 64K - 24K stack - 20K static = 20K heap (< 32K).
        var report = new MemoryReport(15_000, 3_000, 2_480, 64, 64);

        Assert.Contains(report.Evaluate(), f => f.Level == MemoryFindingLevel.Warning);
        Assert.DoesNotContain(report.Evaluate(), f => f.Level == MemoryFindingLevel.Error);
    }

    [Fact]
    public void FormatIncludesTheNumbersAndFindings()
    {
        var text = new MemoryReport(12864, 1648, 992, 256, 256, 4096).Format();

        Assert.Contains("12,864", text);
        Assert.Contains("15,504", text);
        Assert.Contains("Resource fork", text);
        Assert.Contains("preferred 256 KB, minimum 256 KB", text);
        Assert.Contains("Info:", text);
    }

    [RetroFact]
    public async Task MeasuresARealRetro68BuildAndMatchesTheLinkedProgram()
    {
        var project = ClassicMacProjectSerializer.Load(
            Path.Combine(AppContext.BaseDirectory, "Samples", "Notepad.cmideproj"),
            ClassicMacWidgetCatalog.CreateRegistry());
        var source = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "tutorial", "samples", "notepad", "src");
        var (success, output) = RetroCompileTests.Compile(project, Path.GetFullPath(source), "memory");
        Assert.True(success, output);
        var buildDirectory = Path.Combine(
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..")),
            ".local-tools", "compile-tests", "memory", "build");

        var report = await Retro68Tools.MeasureBuildAsync(buildDirectory, MacApplicationInfo.Default);

        Assert.NotNull(report);
        Assert.InRange(report!.TextBytes, 5_000, 200_000);
        Assert.InRange(report.StaticBytes, report.TextBytes, 400_000);
        Assert.NotNull(report.ResourceForkBytes);
        Assert.Contains("Code (text)", report.Format());
    }
}
