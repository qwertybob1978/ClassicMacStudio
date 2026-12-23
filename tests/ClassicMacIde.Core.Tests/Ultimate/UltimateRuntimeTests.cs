using System.Diagnostics;
using System.Text.RegularExpressions;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;
using ClassicMacIde.Core.Platforms.Ultimate;
using Xunit;

namespace ClassicMacIde.Core.Tests.Ultimate;

/// <summary>The runtime modules of the Ultimate: they compile with cc65, and their pure logic runs in the sim65 simulator.</summary>
public sealed class UltimateRuntimeTests : IDisposable
{
    private readonly string _work = Path.Combine(Path.GetTempPath(), "u64rt-" + Guid.NewGuid().ToString("N"));

    public UltimateRuntimeTests()
    {
        Directory.CreateDirectory(_work);
        foreach (var (name, content) in UltimateRuntime.Files())
        {
            File.WriteAllText(Path.Combine(_work, name), content);
        }
    }

    public void Dispose() => Directory.Delete(_work, recursive: true);

    private static string? Cc65Bin()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var bin = Path.Combine(directory.FullName, ".local-tools", "cc65", "bin");
            if (File.Exists(Path.Combine(bin, "cl65.exe")))
            {
                return bin;
            }
        }

        return null;
    }

    private static (int ExitCode, string Output) Run(string file, string arguments, string workingDirectory, string cc65Bin)
    {
        var start = new ProcessStartInfo(file, arguments)
        {
            WorkingDirectory = workingDirectory, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
        };
        start.Environment["CC65_HOME"] = Path.GetDirectoryName(cc65Bin)!;
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output);
    }

    [Fact]
    public void TheRuntimeShipsHeadersAndSourcesOfEveryModule()
    {
        Assert.Equal(["u64_detect", "u64_turbo", "u64_reu", "u64_bank", "u64_overlay", "u64_frame"], UltimateRuntime.Modules);
        var files = UltimateRuntime.Files();
        Assert.Equal(UltimateRuntime.Modules.Count * 2, files.Count);
        Assert.Contains("u64_present", files["u64_detect.h"]);
        Assert.Contains("u64_measure_mhz", files["u64_turbo.h"]);
        Assert.Contains("0x90", files["u64_reu.h"], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("0x91", files["u64_reu.h"], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("0xDF00", files["u64_reu.h"], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("0xD031", files["u64_detect.h"], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheSpeedTablesInTheCSourceEqualTheIdeTables()
    {
        string Table(string name)
        {
            var match = Regex.Match(UltimateRuntime.Read("u64_turbo.c"), name + @"\[16\] = \{([^}]*)\}");
            Assert.True(match.Success, name);
            return string.Join(",", match.Groups[1].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
        }

        Assert.Equal(string.Join(",", UltimateBoards.U64Mhz), Table("U64_MHZ"));
        Assert.Equal(string.Join(",", UltimateBoards.Elite2Mhz), Table("ELITE2_MHZ"));
        // the documented tables, written out once more as the test's own reference
        Assert.Equal("1,2,3,4,5,6,8,10,12,14,16,20,24,32,40,48", Table("U64_MHZ"));
        Assert.Equal("1,2,3,4,6,8,10,12,14,16,20,24,32,40,48,64", Table("ELITE2_MHZ"));
    }

    [Theory]
    [InlineData("detect")]
    [InlineData("turbo")]
    [InlineData("reu")]
    [InlineData("bank")]
    [InlineData("overlay")]
    [InlineData("frame")]
    public void EveryModuleCompilesWithCc65ForTheC64Target(string module)
    {
        if (Cc65Bin() is not { } bin)
        {
            return;
        }

        var (code, output) = Run(Path.Combine(bin, "cl65.exe"), $"-t c64 -O -c -o {module}.o u64_{module}.c", _work, bin);
        Assert.True(code == 0, output);
        Assert.True(File.Exists(Path.Combine(_work, module + ".o")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("-DC64U=1 -DU64_BOARD_ELITE2=1")]
    public void AllModulesLinkIntoOneProgramThatFitsTheC64(string defines)
    {
        if (Cc65Bin() is not { } bin)
        {
            return;
        }

        File.WriteAllText(Path.Combine(_work, "main.c"),
            "#include \"u64_detect.h\"\n#include \"u64_turbo.h\"\n#include \"u64_reu.h\"\n#include \"u64_bank.h\"\n#include \"u64_overlay.h\"\n#include \"u64_frame.h\"\n" +
            "static const U64Overlay table[1] = {{ 0x10000UL, 0xC000u, 256u, 0 }};\n" +
            "int main(void)\n{\n    unsigned char mhz = 1;\n    if (u64_present()) {\n        u64_turbo_set(u64_turbo_for_mhz(U64_DEFAULT_BOARD, 16));\n        mhz = u64_measure_mhz();\n    }\n" +
            "    if (reu_present()) {\n        reu_stash((void *)0x0400, reu_addr24(1, 0), 1000);\n        reu_fetch((void *)0x0400, reu_addr24(1, 0), 1000);\n    }\n" +
            "    overlay_set_table(table, 1);\n    U64_OVERLAY_CALL(0, bank_select(1));\n    wait_frame();\n" +
            "    u64_turbo_restore();\n    return (int)(work_units(mhz, 100, 1000UL, 500) + reu_banks() + bank_current());\n}\n");
        var (code, output) = Run(Path.Combine(bin, "cl65.exe"), $"-t c64 -O {defines} -m main.map -o main.prg main.c u64_detect.c u64_turbo.c u64_reu.c u64_bank.c u64_overlay.c u64_frame.c", _work, bin);
        Assert.True(code == 0, output);
        var size = new FileInfo(Path.Combine(_work, "main.prg")).Length;
        Assert.InRange(size, 500, 6000); // every module together costs a few KB, not tens
    }

    [Fact]
    public void ThePureLogicRunsInTheSimulator()
    {
        if (Cc65Bin() is not { } bin || !File.Exists(Path.Combine(bin, "sim65.exe")))
        {
            return;
        }

        File.WriteAllText(Path.Combine(_work, "logic.c"), """
            #include "u64_turbo.h"
            #include "u64_reu.h"
            #include "u64_frame.h"
            #include "u64_bank.h"

            static const unsigned char u64_ref[16] = { 1, 2, 3, 4, 5, 6, 8, 10, 12, 14, 16, 20, 24, 32, 40, 48 };
            static const unsigned char e2_ref[16] = { 1, 2, 3, 4, 6, 8, 10, 12, 14, 16, 20, 24, 32, 40, 48, 64 };

            int main(void)
            {
                unsigned char i;
                unsigned long a;
                for (i = 0; i < 16; ++i) {
                    if (U64_MHZ[i] != u64_ref[i]) return 1;
                    if (ELITE2_MHZ[i] != e2_ref[i]) return 2;
                    if (u64_turbo_mhz(U64_BOARD_ID_U64, i) != u64_ref[i]) return 3;
                    if (u64_turbo_mhz(U64_BOARD_ID_ELITE2, (unsigned char)(i + 16)) != e2_ref[i]) return 4;
                    /* an exact clock maps back to its own index on both boards */
                    if (u64_turbo_for_mhz(U64_BOARD_ID_U64, u64_ref[i]) != i) return 5;
                    if (u64_turbo_for_mhz(U64_BOARD_ID_ELITE2, e2_ref[i]) != i) return 6;
                }
                /* a speed that does not exist picks the next lower one */
                if (u64_turbo_for_mhz(U64_BOARD_ID_U64, 9) != 6) return 10;
                if (u64_turbo_for_mhz(U64_BOARD_ID_ELITE2, 5) != 3) return 11;
                if (u64_turbo_for_mhz(U64_BOARD_ID_U64, 0) != 0) return 12;
                if (u64_turbo_for_mhz(U64_BOARD_ID_U64, 255) != 15) return 13;
                if (u64_turbo_for_mhz(U64_BOARD_ID_ELITE2, 63) != 14) return 14;
                if (u64_turbo_for_mhz(U64_BOARD_ID_ELITE2, 64) != 15) return 15;
                /* the same index is a different clock on the two boards */
                if (u64_turbo_mhz(U64_BOARD_ID_U64, 4) != 5 || u64_turbo_mhz(U64_BOARD_ID_ELITE2, 4) != 6) return 16;

                /* 24-bit REU address helper */
                a = reu_addr24(0x12, 0xABCD);
                if (a != 0x12ABCDUL) return 20;
                if (reu_addr24(255, 0xFFFF) != 0xFFFFFFUL) return 21;
                if (reu_addr24(0, 0) != 0UL) return 22;

                /* frame budget */
                if (work_budget(1) != 19656UL) return 30;
                if (work_budget(48) != 19656UL * 48UL) return 31;
                if (work_budget(0) != 19656UL) return 32;
                if (work_units(1, 100, 0UL, 5000) != 196) return 33;
                if (work_units(16, 100, 1000UL, 65535u) != 3134) return 34;
                if (work_units(16, 100, 1000UL, 500) != 500) return 35;
                if (work_units(1, 100, 30000UL, 500) != 0) return 36;
                if (work_units(1, 0, 0UL, 500) != 0) return 37;

                /* bank register */
                if (bank_register_value(0x41) != 0x01 || bank_register_value(63) != 63) return 40;
                return 0;
            }
            """);
        var (compile, output) = Run(Path.Combine(bin, "cl65.exe"), "-t sim6502 -O -o logic.bin logic.c u64_turbo.c u64_reu.c u64_frame.c u64_bank.c", _work, bin);
        Assert.True(compile == 0, output);
        var (run, simulated) = Run(Path.Combine(bin, "sim65.exe"), "logic.bin", _work, bin);
        Assert.True(run == 0, $"sim65 exit code {run}: the check with that number in logic.c failed. {simulated}");
    }

    [Theory]
    [InlineData("portable-puzzle")]
    [InlineData("harbor-management+gfx")]
    [InlineData("word-processor")]
    public void TheC64ProjectsBuildForTheUltimateExactlyAsForTheC64(string template)
    {
        if (Cc65Bin() is not { } bin)
        {
            return;
        }

        var root = new DirectoryInfo(Path.GetDirectoryName(bin)!).Parent!.Parent!.FullName;
        var c64 = BuildExample("c64", "c64-pal", template, root);
        var ultimate = BuildExample("c64u", "c64u-u64", template, root);
        var elite = BuildExample("c64u", "c64u-elite2", template, root);
        Assert.Equal(c64, ultimate);
        Assert.Equal(c64, elite);
    }

    private byte[] BuildExample(string platform, string profile, string template, string repositoryRoot)
    {
        var directory = Path.Combine(_work, platform + "-" + profile + "-" + template.Replace('+', '_'));
        if (template == "word-processor")
        {
            WordProcessorTemplateHelper(platform, template, directory, profile);
        }
        else
        {
            ExampleGames.Create(platform, template, directory, profile);
        }

        var plan = SourceBuildPlan.Create(platform, profile, "Example", directory, repositoryRoot, _ => null);
        Assert.True(plan.CanBuild, string.Join(";", plan.Missing));
        Directory.CreateDirectory(Path.Combine(directory, "build"));
        foreach (var step in plan.Steps)
        {
            var start = new ProcessStartInfo(step.FileName) { WorkingDirectory = step.WorkingDirectory, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in step.Arguments)
            {
                start.ArgumentList.Add(argument);
            }

            foreach (var (key, value) in step.Environment ?? new Dictionary<string, string>())
            {
                start.Environment[key] = value;
            }

            using var process = Process.Start(start)!;
            var text = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, text);
        }

        return File.ReadAllBytes(plan.ProgramPath);
    }

    private static void WordProcessorTemplateHelper(string platform, string template, string directory, string profile)
    {
        ClassicMacIde.Core.Platforms.Source.Apps.WordProcessorTemplate.CreateWorkspace(platform, template, directory, profile);
    }
}
