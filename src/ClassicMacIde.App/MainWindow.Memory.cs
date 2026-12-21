using System.IO;
using ClassicMacIde.Core;

namespace ClassicMacIde.App;

/// <summary>Memory tab: code, globals and partition after a build (W2 D3).</summary>
public partial class MainWindow
{
    private async Task ShowMemoryReportAsync(string buildDirectory)
    {
        try
        {
            var report = await Retro68Tools.MeasureBuildAsync(buildDirectory, EffectiveApplicationInfo);
            if (report is null)
            {
                MemoryReportText.Text = "No linked program was found to measure.";
                return;
            }

            ShowMemoryReport(report);
        }
        catch (Exception error) when (
            error is InvalidOperationException or System.ComponentModel.Win32Exception or IOException)
        {
            MemoryReportText.Text = $"Could not measure the build: {error.Message}";
        }
    }

    private void ShowMemoryReport(MemoryReport report)
    {
        MemoryReportText.Text = report.Format();
        var worst = report.Evaluate().Max(finding => finding.Level);
        if (worst >= MemoryFindingLevel.Warning)
        {
            SetBuildOutputVisible(true);
            BuildPane.SelectedIndex = 1;
            StatusText.Text = report.Evaluate().First(f => f.Level == worst).Message;
        }
    }

    /// <summary>Startup self-check used by <c>--smoke-test</c>. Returns null on success.</summary>
    internal string? SelfTestMemoryReport()
    {
        ShowMemoryReport(new MemoryReport(12864, 1648, 992, 256, 256));
        if (!MemoryReportText.Text.Contains("12,864", StringComparison.Ordinal))
        {
            return "the memory report did not show the code size";
        }

        MemoryReportText.Text = "Build the project to see its memory report.";
        return null;
    }
}
