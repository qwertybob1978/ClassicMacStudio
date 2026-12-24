using System.Diagnostics;
using System.Text;

namespace ClassicMacIde.Core;

/// <summary>Runs Retro68 tools that live in the Ubuntu WSL distribution.</summary>
public static class Retro68Tools
{
    internal static string BashBinDirectory
    {
        get
        {
            var toolchain = ToolDirectories.Retro68Toolchain.TrimEnd('/');
            var quoted = toolchain switch
            {
                _ when toolchain.StartsWith("~/", StringComparison.Ordinal) => "\"$HOME\"/" + HfsImageDeployer.Quote(toolchain[2..]),
                _ when toolchain.StartsWith("$HOME/", StringComparison.Ordinal) => "\"$HOME\"/" + HfsImageDeployer.Quote(toolchain[6..]),
                _ => HfsImageDeployer.Quote(toolchain),
            };
            return quoted + "/bin";
        }
    }

    /// <summary>Converts <c>D:\dir\file</c> to <c>/mnt/d/dir/file</c>.</summary>
    public static string ToWslPath(string windowsPath)
    {
        var full = Path.GetFullPath(windowsPath);
        return "/mnt/" + char.ToLowerInvariant(full[0]) + full[2..].Replace('\\', '/');
    }

    /// <summary>Runs a bash command in WSL Ubuntu and returns its exit code and combined output.</summary>
    public static async Task<(int ExitCode, string Output)> RunBashAsync(
        string command,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        var info = new ProcessStartInfo("wsl.exe")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (var argument in new[] { "-d", ToolDirectories.WslDistribution, "--", "bash", "-c", command })
        {
            info.ArgumentList.Add(argument);
        }

        using var process = Process.Start(info) ??
            throw new InvalidOperationException("wsl.exe did not start.");
        var output = new StringBuilder();
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) { lock (output) { output.AppendLine(e.Data); } } };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) { lock (output) { output.AppendLine(e.Data); } } };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        try
        {
            await process.WaitForExitAsync(timeoutSource.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            return (-1, output + "\n[timed out or cancelled]");
        }

        process.WaitForExit();
        return (process.ExitCode, output.ToString().Replace("\0", string.Empty));
    }

    /// <summary>
    /// Measures the newest linked program in a build directory with the
    /// toolchain's <c>size</c> tool. Returns null if there is nothing to measure.
    /// </summary>
    public static async Task<MemoryReport?> MeasureBuildAsync(
        string buildDirectory,
        MacApplicationInfo applicationInfo,
        CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(buildDirectory))
        {
            return null;
        }

        var elf = new DirectoryInfo(buildDirectory)
            .GetFiles("*.code.bin.gdb")
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .FirstOrDefault();
        if (elf is null)
        {
            return null;
        }

        var (code, output) = await RunBashAsync(
            $"{BashBinDirectory}/m68k-apple-macos-size {HfsImageDeployer.Quote(ToWslPath(elf.FullName))}",
            TimeSpan.FromSeconds(30),
            cancellationToken);
        var size = code == 0 ? MemoryReport.ParseSize(output) : null;
        if (size is null)
        {
            return null;
        }

        var fork = new DirectoryInfo(buildDirectory)
            .GetFiles("*.rsrc.bin")
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .FirstOrDefault()?.Length;
        return new MemoryReport(
            size.Value.Text,
            size.Value.Data,
            size.Value.Bss,
            applicationInfo.PreferredMemoryKb,
            applicationInfo.MinimumMemoryKb,
            fork);
    }
}
