using System.Diagnostics;
using System.Text;
using Xunit.Sdk;

namespace ClassicMacIde.Core.Tests;

/// <summary>
/// Locates the Retro68 68k toolchain in WSL. Compile tests are skipped (not
/// failed) on machines without it; set CMS_REQUIRE_RETRO68=1 to make a missing
/// toolchain a failure instead.
/// </summary>
public static class RetroToolchain
{
    private static readonly Lazy<string?> Unavailable = new(Probe);

    public static string? SkipReason => Unavailable.Value;

    public static string ToWslPath(string windowsPath)
    {
        var full = Path.GetFullPath(windowsPath);
        return "/mnt/" + char.ToLowerInvariant(full[0]) + full[2..].Replace('\\', '/');
    }

    /// <summary>Runs a bash command in the Ubuntu WSL distribution.</summary>
    public static (int ExitCode, string Output) Bash(string command, int timeoutSeconds = 600)
    {
        var info = new ProcessStartInfo("wsl.exe")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (var argument in new[] { "-d", "Ubuntu", "--", "bash", "-lc", command })
        {
            info.ArgumentList.Add(argument);
        }

        using var process = Process.Start(info)!;
        var output = new StringBuilder();
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) { lock (output) { output.AppendLine(e.Data); } } };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) { lock (output) { output.AppendLine(e.Data); } } };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (!process.WaitForExit(timeoutSeconds * 1000))
        {
            process.Kill(entireProcessTree: true);
            return (-1, output + "\n[timed out]");
        }

        process.WaitForExit();
        return (process.ExitCode, output.ToString().Replace("\0", string.Empty));
    }

    private static string? Probe()
    {
        try
        {
            var (code, _) = Bash(
                "test -f ~/retro68-build/toolchain/m68k-apple-macos/cmake/retro68.toolchain.cmake && command -v cmake", 60);
            if (code == 0)
            {
                return null;
            }
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
        }

        return Environment.GetEnvironmentVariable("CMS_REQUIRE_RETRO68") == "1"
            ? null // let the test run and fail loudly
            : "Retro68 68k toolchain not found in WSL Ubuntu (~/retro68-build).";
    }
}

/// <summary>A fact that is skipped when the Retro68 toolchain is unavailable.</summary>
public sealed class RetroFactAttribute : FactAttribute
{
    public RetroFactAttribute() => Skip = RetroToolchain.SkipReason;
}

/// <summary>A theory that is skipped when the Retro68 toolchain is unavailable.</summary>
public sealed class RetroTheoryAttribute : TheoryAttribute
{
    public RetroTheoryAttribute() => Skip = RetroToolchain.SkipReason;
}
