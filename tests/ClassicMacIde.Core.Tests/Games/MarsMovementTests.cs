using System.Diagnostics;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Testing;

namespace ClassicMacIde.Core.Tests.Games;

/// <summary>Simulates many ticks on every campaign map: units with a reachable order have to get there.</summary>
public class MarsMovementTests
{
    [Theory]
    [InlineData("dos-80386-vga")]
    [InlineData("dos-8088-hercules")]
    [InlineData("c64-pal")]
    [InlineData("mac-plus-68k")]
    [InlineData("amiga-1200")]
    [InlineData("c64u-u64")]
    public void UnitsReachWhereTheyAreSentOnEveryMission(string profile)
    {
        if (HostGameTestDriver.FindGcc() is not { } gcc) return;
        var files = PortableGameTemplate.ReadSourceFiles("retro_gfx_host.c", "mars-conquest+gfx", profile);
        var probe = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Games", "MarsMovementProbe.c"));
        var directory = Directory.CreateTempSubdirectory("mars-movement-");
        try
        {
            var exe = new HostGameTestDriver(files, directory.FullName, probe).Build();
            var info = new ProcessStartInfo(exe) { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
            info.Environment["PATH"] = Path.GetDirectoryName(gcc) + Path.PathSeparator + info.Environment["PATH"];
            using var process = Process.Start(info)!;
            var output = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(120_000))
            {
                process.Kill(entireProcessTree: true);
                Assert.Fail("The movement probe did not finish.");
            }

            Assert.True(output.Result.TrimEnd().EndsWith("failures=0", StringComparison.Ordinal), output.Result);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
