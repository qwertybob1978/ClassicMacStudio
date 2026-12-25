using System.Diagnostics;

namespace ClassicMacIde.Core.Tests;

/// <summary>Compile-only checks of the portable graphics backends for the 6502 targets (skipped when cc65 is not installed).</summary>
public class GfxBackend6502Tests
{
    [Theory]
    [InlineData("c64", "retro_gfx_c64.c", "")]
    [InlineData("c64", "retro_gfx_c64.c", "-DRETRO_C64_HIRES")]
    [InlineData("c64", "retro_gfx_c64.c", "-DRETRO_C64_SPANS")]
    [InlineData("c64", "retro_gfx_c64.c", "-DRETRO_SOUND_MULTI -DRETRO_C64_SIDS=1")]
    [InlineData("c64", "retro_gfx_c64.c", "-DRETRO_SOUND_MULTI -DRETRO_C64_SIDS=2")]
    [InlineData("c64", "retro_gfx_c64.c", "-DRETRO_SOUND_MULTI -DRETRO_C64_SIDS=4")]
    [InlineData("c64", "retro_gfx_c64.c", "-DRETRO_SOUND_MULTI -DRETRO_C64_SIDS=8")]
    [InlineData("apple2", "retro_gfx_apple2.c", "")]
    [InlineData("apple2enh", "retro_gfx_apple2.c", "")]
    [InlineData("apple2", "retro_gfx_apple2.c", "-DRETRO_A2_PAGEFLIP")]
    [InlineData("apple2enh", "retro_gfx_apple2.c", "-DRETRO_A2_LCX -DRETRO_A2_AUX_SPRITES")]
    public void BackendCompilesWithCc65(string target, string file, string defines)
    {
        var cc65 = FindCc65();
        var games = FindGamesDirectory();
        Assert.NotNull(games);
        if (cc65 is null)
        {
            return; // cc65 is a local, git-ignored tool.
        }

        var directory = Directory.CreateTempSubdirectory("gfx6502");
        try
        {
            var start = new ProcessStartInfo(Path.Combine(cc65.FullName, "bin", "cc65.exe"))
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = directory.FullName,
            };
            start.Environment["CC65_HOME"] = cc65.FullName;
            foreach (var argument in new[] { "-t", target, "-O", "-I", games!, "-o", Path.Combine(directory.FullName, "out.s") }
                         .Concat(defines.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                         .Append(Path.Combine(games!, file)))
            {
                start.ArgumentList.Add(argument);
            }

            using var process = Process.Start(start)!;
            var errors = process.StandardError.ReadToEnd() + process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, errors);
            Assert.DoesNotContain("Warning", errors);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void BackendsImplementEveryGraphicsFunction()
    {
        var games = FindGamesDirectory();
        Assert.NotNull(games);
        // The native 1-bit functions exist only where RETRO_GFX_MONO_ART is defined (Macintosh, DOS Hercules, host).
        var header = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(Path.Combine(games!, "retro_gfx.h")),
            @"#define RETRO_GFX_MONO_ART.*?retro_gfx_mono_active\(void\);", "", System.Text.RegularExpressions.RegexOptions.Singleline);
        header = System.Text.RegularExpressions.Regex.Replace(header, @"#ifdef RETRO_HIRES.*?#endif", "",
            System.Text.RegularExpressions.RegexOptions.Singleline);
        var functions = System.Text.RegularExpressions.Regex.Matches(header, @"^(?:int|void) (retro_gfx_\w+)\(", System.Text.RegularExpressions.RegexOptions.Multiline)
            .Select(match => match.Groups[1].Value)
            .ToList();
        Assert.Contains("retro_gfx_open", functions);
        foreach (var file in new[] { "retro_gfx_c64.c", "retro_gfx_apple2.c" })
        {
            var source = File.ReadAllText(Path.Combine(games!, file));
            foreach (var function in functions)
            {
                Assert.True(System.Text.RegularExpressions.Regex.IsMatch(source, @"^(?:int|void) " + function + @"\(", System.Text.RegularExpressions.RegexOptions.Multiline),
                    $"{file} lacks {function}");
            }
        }
    }

    private static string? FindGamesDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "src", "ClassicMacIde.Core", "Platforms", "Source", "Games");
            if (File.Exists(Path.Combine(candidate, "retro_gfx.h")))
            {
                return candidate;
            }
        }

        return null;
    }

    private static DirectoryInfo? FindCc65()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, ".local-tools", "cc65");
            if (File.Exists(Path.Combine(candidate, "bin", "cc65.exe")))
            {
                return new DirectoryInfo(candidate);
            }
        }

        var fallback = @"D:\Repository\retro\ClassicMacStudio\.local-tools\cc65";
        return File.Exists(Path.Combine(fallback, "bin", "cc65.exe")) ? new DirectoryInfo(fallback) : null;
    }
}
