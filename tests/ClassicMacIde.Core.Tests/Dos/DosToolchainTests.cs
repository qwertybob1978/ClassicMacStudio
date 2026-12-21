using ClassicMacIde.Core.Platforms.Dos;

namespace ClassicMacIde.Core.Tests.Dos;

public sealed class DosToolchainTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "cms-dostool-" + Guid.NewGuid().ToString("N"));

    public DosToolchainTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void LocatesRuntimeAndKernelBelowTheRepositoryRoot()
    {
        var runtime = Path.Combine(_root, "platforms", "dos", "runtime");
        Directory.CreateDirectory(runtime);
        File.WriteAllText(Path.Combine(runtime, "build.bat"), "@echo off");
        var kernel = Path.Combine(_root, ".local-tools", "FreeRTOS-LTS", "FreeRTOS", "FreeRTOS-Kernel");
        Directory.CreateDirectory(kernel);
        File.WriteAllText(Path.Combine(kernel, "tasks.c"), "");
        var watcom = Path.Combine(_root, "wat");
        Directory.CreateDirectory(watcom);
        File.WriteAllText(Path.Combine(watcom, "owsetenv.bat"), "");

        var tools = DosToolchain.Locate(
            [Path.Combine(_root, "src", "deep")],
            name => name == "WATCOM" ? watcom : null);

        Assert.Equal(runtime, tools.RuntimeDirectory);
        Assert.Equal(kernel, tools.KernelDirectory);
        Assert.Equal(watcom, tools.WatcomDirectory);
        Assert.True(tools.CanBuild);
        Assert.Null(tools.DosboxPath);
    }

    [Fact]
    public void ReportsWhatIsMissing()
    {
        var tools = DosToolchain.Locate([_root], _ => null);

        Assert.Null(tools.RuntimeDirectory);
        Assert.False(tools.CanBuild);
        Assert.Contains(tools.Missing, item => item.Contains("DOS runtime"));
        Assert.Contains(tools.Missing, item => item.Contains("FreeRTOS"));
    }
}
