using System.Diagnostics;
using ClassicMacIde.Core.Platforms.Dos;
using Xunit;

namespace ClassicMacIde.Core.Tests.Dos;

public sealed class DosCompilerOptionsTests
{
    [Fact]
    public void TheChoiceIsKeptInTheProjectFolderAndUnknownValuesAreIgnored()
    {
        var directory = Directory.CreateTempSubdirectory("cms-cpu-");
        try
        {
            Assert.Equal(new DosCompilerOptions(), DosCompilerOptions.Load(directory.FullName));
            Assert.Equal(new DosCompilerOptions(DosProcessor.NecV20, DosCoprocessor.Intel8087), DosCompilerOptions.Load(directory.FullName, "hercules"));
            Assert.Equal(new DosCompilerOptions(), DosCompilerOptions.Load(directory.FullName, "vga"));
            var chosen = new DosCompilerOptions(DosProcessor.NecV20, DosCoprocessor.None);
            chosen.Save(directory.FullName);
            Assert.Equal(chosen, DosCompilerOptions.Load(directory.FullName, "hercules"));   // the project's choice wins
            Assert.Equal("cpu=v20\r\nfpu=none\r\n", File.ReadAllText(Path.Combine(directory.FullName, DosCompilerOptions.FileName)));

            File.WriteAllText(Path.Combine(directory.FullName, DosCompilerOptions.FileName), "cpu=z80\nfpu=387\nnonsense\n");
            Assert.Equal(new DosCompilerOptions(DosProcessor.Intel8088, DosCoprocessor.Intel80387), DosCompilerOptions.Load(directory.FullName));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void TheBuildScriptReadsTheChoiceAndUsesItOnEveryCompile()
    {
        var script = File.ReadAllLines(Path.Combine(GuestEmulator.RepoRoot(), "platforms", "dos", "runtime", "build.bat"));

        Assert.Contains(script, line => line.Contains("dos-compiler.cfg", StringComparison.Ordinal));
        Assert.All(script.Where(line => line.TrimStart().StartsWith("wcc ", StringComparison.Ordinal) || line.TrimStart().StartsWith("wcl ", StringComparison.Ordinal)),
            line => Assert.True(line.Contains("%CPU_ARGS% %FPU_ARGS%", StringComparison.Ordinal) || line.Contains("%GFX_CPU%", StringComparison.Ordinal), line));
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("-1 -fpc")]
    [InlineData("-2 -fpi87 -fp2")]
    [InlineData("-0 -fpi87 -fp3")]
    public void OpenWatcomAcceptsTheFlagsAndTheV20Header(string flags)
    {
        var watcom = Environment.GetEnvironmentVariable("WATCOM") ?? @"C:\WATCOM";
        var compiler = Path.Combine(watcom, "binnt64", "wcl.exe");
        if (!File.Exists(compiler))
        {
            return;
        }

        var work = Directory.CreateTempSubdirectory("cms-v20-");
        try
        {
            File.WriteAllText(Path.Combine(work.FullName, "p.c"), """
                #include <stdio.h>
                #include "nec_v20.h"
                int main(void)
                {
                    unsigned char to[2] = { 0x19, 0x00 }, from[2] = { 0x03, 0x00 };
                    double half = 1.0 / 2;
                    if (nec_v20_present()) {
                        nec_add4s(to, from, 4);
                        nec_sub4s(to, from, 4);
                        printf("%u %u %u %u\n", nec_test1(5, 2), nec_set1(0, 3), nec_clr1(15, 0), nec_not1(1, 1));
                    }
                    printf("%f %u\n", half, to[0]);
                    return 0;
                }
                """ + "\n");
            var start = new ProcessStartInfo(compiler) { WorkingDirectory = work.FullName, RedirectStandardOutput = true, RedirectStandardError = true };
            start.Environment["WATCOM"] = watcom;
            start.Environment["INCLUDE"] = Path.Combine(watcom, "h");
            start.Environment["PATH"] = Path.Combine(watcom, "binnt64") + ";" + Environment.GetEnvironmentVariable("PATH");
            foreach (var argument in (string[])["-q", "-we", "-bt=dos", "-l=dos", "-ml",
                         "-i=" + Path.Combine(GuestEmulator.RepoRoot(), "platforms", "dos", "runtime", "v20"), .. flags.Split(' '), "p.c"])
            {
                start.ArgumentList.Add(argument);
            }

            using var process = Process.Start(start)!;
            var errors = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, output + errors.Result);
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }
}
