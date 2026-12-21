using System.Diagnostics;
using Xunit;

namespace ClassicMacIde.Core.Tests.Dos;

/// <summary>
/// Compiles the Amiga runtime's chunky-to-planar code (platforms/amiga/runtime/c2p.c) with a host gcc and checks it.
/// The tests return silently when gcc is not installed.
/// </summary>
public sealed class AmigaC2pTests : IDisposable
{
    private const string Harness = """
        #include <stdio.h>
        #include <string.h>
        #include "c2p.h"

        static int fail;
        #define CHECK(c) do { if (!(c)) { printf("FAIL line %d: %s\n", __LINE__, #c); fail = 1; } } while (0)

        int main(void)
        {
            uint8_t chunky[64], back[64], planes[8][8], *rows[8];
            int depth, i, p;
            /* the round trip must return the chunky bytes, reduced to 'depth' bits, for every depth */
            for (depth = 1; depth <= 8; depth++) {
                for (i = 0; i < 64; i++) chunky[i] = (uint8_t)(i * 37 + 11);
                for (p = 0; p < 8; p++) rows[p] = planes[p];
                c2p_row(chunky, rows, 64, depth, NULL);
                p2c_row(rows, back, 64, depth);
                for (i = 0; i < 64; i++) CHECK(back[i] == (chunky[i] & ((1 << depth) - 1)));
            }
            /* pixel 0 is the most significant bit of byte 0; plane 0 holds bit 0 */
            memset(chunky, 0, sizeof chunky);
            chunky[0] = 1; chunky[9] = 2;
            for (p = 0; p < 8; p++) rows[p] = planes[p];
            c2p_row(chunky, rows, 16, 2, NULL);
            CHECK(planes[0][0] == 0x80 && planes[0][1] == 0x00);
            CHECK(planes[1][0] == 0x00 && planes[1][1] == 0x40);
            /* a lookup is applied before the split */
            { uint8_t lut[256]; for (i = 0; i < 256; i++) lut[i] = (uint8_t)(i ^ 3);
              memset(chunky, 1, 8); c2p_row(chunky, rows, 8, 2, lut);
              CHECK(planes[0][0] == 0x00 && planes[1][0] == 0xFF); }
            /* RGB332 decode: LVGL on a big-endian CPU stores BBGGGRRR */
            { uint8_t r, g, b; c2p_rgb332(0xE1, &r, &g, &b); CHECK(r == 36 && g == 145 && b == 255);
              c2p_rgb332(0xFF, &r, &g, &b); CHECK(r == 255 && g == 255 && b == 255);
              c2p_rgb332(0x00, &r, &g, &b); CHECK(r == 0 && g == 0 && b == 0); }
            /* the 32 colour palette maps white and black exactly and LVGL's blue to a blue entry */
            { uint8_t pal[96], lut[256]; c2p_ocs_palette(pal); c2p_build_lut(pal, 32, lut);
              CHECK(pal[lut[0xFF] * 3] == 255 && pal[lut[0xFF] * 3 + 1] == 255 && pal[lut[0xFF] * 3 + 2] == 255);
              CHECK(pal[lut[0x00] * 3] == 0 && pal[lut[0x00] * 3 + 2] == 0);
              { int e = lut[0xE1]; CHECK(pal[e * 3 + 2] > pal[e * 3] && pal[e * 3 + 2] > 200); } }
            printf(fail ? "FAILED\n" : "OK\n");
            return fail;
        }
        """;

    private readonly string _work = Path.Combine(Path.GetTempPath(), "c2p-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_work))
        {
            Directory.Delete(_work, recursive: true);
        }
    }

    private static string? FindGcc() =>
        new[] { @"C:\msys64\mingw64\bin\gcc.exe", "/usr/bin/gcc" }.FirstOrDefault(File.Exists);

    private static string? FindRuntime()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "platforms", "amiga", "runtime");
            if (File.Exists(Path.Combine(candidate, "c2p.c")))
            {
                return candidate;
            }
        }

        return null;
    }

    [Fact]
    public void ChunkyToPlanarRoundTripsAndPaletteMappingIsSane()
    {
        if (FindGcc() is not { } gcc || FindRuntime() is not { } runtime)
        {
            return;
        }

        Directory.CreateDirectory(_work);
        var harness = Path.Combine(_work, "harness.c");
        File.WriteAllText(harness, Harness);
        var exe = Path.Combine(_work, OperatingSystem.IsWindows() ? "c2p-test.exe" : "c2p-test");
        var compile = Run(gcc, ["-O1", "-I", runtime, harness, Path.Combine(runtime, "c2p.c"), "-o", exe], _work);
        Assert.True(compile.ExitCode == 0, compile.Output);
        var run = Run(exe, [], _work);
        Assert.True(run.ExitCode == 0 && run.Output.Trim() == "OK", run.Output);
    }

    private static (int ExitCode, string Output) Run(string file, string[] arguments, string workingDirectory)
    {
        var start = new ProcessStartInfo(file)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        var gccDirectory = Path.GetDirectoryName(file);
        if (!string.IsNullOrEmpty(gccDirectory))
        {
            start.Environment["PATH"] = gccDirectory + Path.PathSeparator + start.Environment["PATH"];
        }

        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        process.WaitForExit(60_000);
        return (process.ExitCode, output.Result + error.Result);
    }
}
