using System.Diagnostics;
using System.Text;
using ClassicMacIde.Core.Platforms;
using Xunit.Sdk;

namespace ClassicMacIde.Core.Tests;

/// <summary>
/// Compiles the graphics-level backends of the portable game layer (retro_gfx.h) with the real toolchains
/// together with the self-contained tests/gfx/retro_gfx_test.c. Skipped when the toolchain is missing.
/// </summary>
public class GfxBackendCompileTests
{
    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }

    private static string GamesSource(string root) =>
        Path.Combine(root, "src", "ClassicMacIde.Core", "Platforms", "Source", "Games");

    private static string? WatcomRoot()
    {
        var watcom = Environment.GetEnvironmentVariable("WATCOM");
        if (string.IsNullOrWhiteSpace(watcom))
        {
            watcom = @"C:\WATCOM";
        }

        return File.Exists(Path.Combine(watcom, "binnt64", "wcl.exe")) ||
               File.Exists(Path.Combine(watcom, "binnt", "wcl.exe"))
            ? watcom
            : null;
    }

    public sealed class WatcomFactAttribute : TheoryAttribute
    {
        public WatcomFactAttribute()
        {
            if (!OperatingSystem.IsWindows() || WatcomRoot() is null)
            {
                Skip = "Open Watcom is not installed.";
            }
        }
    }

    [RetroFact]
    public void MacBackendCompilesWithRetro68()
    {
        var root = RepoRoot();
        var games = GamesSource(root);
        var work = Path.Combine(root, ".local-tools", "compile-tests", "gfx-mac");
        if (Directory.Exists(work))
        {
            Directory.Delete(work, recursive: true);
        }

        var source = Path.Combine(work, "src");
        Directory.CreateDirectory(source);
        foreach (var file in new[]
                 {
                     Path.Combine(games, "retro_gfx.h"), Path.Combine(games, "retro_game.h"),
                     Path.Combine(games, "retro_gfx_dirty.h"), Path.Combine(games, "retro_gfx_fps.h"), Path.Combine(games, "retro_mono_canvas.h"),
                     Path.Combine(games, "retro_gfx_mac.c"), Path.Combine(root, "tests", "gfx", "retro_gfx_test.c"),
                 })
        {
            File.Copy(file, Path.Combine(source, Path.GetFileName(file)));
        }

        File.WriteAllText(
            Path.Combine(source, "CMakeLists.txt"),
            "cmake_minimum_required(VERSION 3.13)\nproject(GfxTest C)\n" +
            "add_application(GfxTest retro_gfx_test.c retro_gfx_mac.c)\n");
        var build = Path.Combine(work, "build");
        var (code, output) = RetroToolchain.Bash(
            "set -e; cmake -S '" + RetroToolchain.ToWslPath(source) + "' -B '" + RetroToolchain.ToWslPath(build) +
            "' -DCMAKE_TOOLCHAIN_FILE=$HOME/retro68-build/toolchain/m68k-apple-macos/cmake/retro68.toolchain.cmake" +
            " && cmake --build '" + RetroToolchain.ToWslPath(build) + "' --parallel");
        Assert.True(code == 0 && Directory.GetFiles(build, "*.APPL").Length > 0, output);
    }

    [WatcomFact]
    [InlineData("GFX_VGA")]
    [InlineData("GFX_CGA4")]
    [InlineData("GFX_CGA2")]
    [InlineData("GFX_HERC")]
    public void DosBackendCompilesWithOpenWatcom(string mode)
    {
        var root = RepoRoot();
        var games = GamesSource(root);
        var watcom = WatcomRoot()!;
        var work = Path.Combine(root, ".local-tools", "compile-tests", "gfx-dos-" + mode);
        if (Directory.Exists(work))
        {
            Directory.Delete(work, recursive: true);
        }

        Directory.CreateDirectory(work);
        foreach (var file in new[]
                 {
                     Path.Combine(games, "retro_gfx.h"), Path.Combine(games, "retro_game.h"),
                     Path.Combine(games, "retro_gfx_dirty.h"), Path.Combine(games, "retro_gfx_fps.h"), Path.Combine(games, "retro_mono_canvas.h"),
                     Path.Combine(games, "retro_gfx_dos.c"), Path.Combine(root, "tests", "gfx", "retro_gfx_test.c"),
                     Path.Combine(root, "platforms", "dos", "runtime", "dos_mouse.h"),
                 })
        {
            File.Copy(file, Path.Combine(work, Path.GetFileName(file)));
        }

        var bin = Directory.Exists(Path.Combine(watcom, "binnt64")) ? "binnt64" : "binnt";
        var info = new ProcessStartInfo(Path.Combine(watcom, bin, "wcl.exe"))
        {
            WorkingDirectory = work,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in new[]
                 {
                     "-q", "-ml", "-bt=dos", "-ox", "-we", "-d" + mode, "-fe=gfx.exe",
                     "retro_gfx_test.c", "retro_gfx_dos.c",
                 })
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment["WATCOM"] = watcom;
        info.Environment["INCLUDE"] = Path.Combine(watcom, "h");
        info.Environment["PATH"] = Path.Combine(watcom, bin) + Path.PathSeparator +
                                   Environment.GetEnvironmentVariable("PATH");
        using var process = Process.Start(info)!;
        var output = new StringBuilder();
        output.Append(process.StandardOutput.ReadToEnd());
        output.Append(process.StandardError.ReadToEnd());
        process.WaitForExit();
        Assert.True(process.ExitCode == 0 && File.Exists(Path.Combine(work, "gfx.exe")), output.ToString());
    }

    [WatcomFact]
    [InlineData("dos-80386-vga", "vga")]
    [InlineData("dos-8088-cga-640", "cga640")]
    public async Task HcmWorkspaceBuildsWithOpenWatcom(string profile, string mode)
    {
        var root = RepoRoot();
        var work = Path.Combine(root, ".local-tools", "compile-tests", "hcm-" + mode);
        ExampleGames.Create("dos-x86", "hcm+gfx", work, profile);
        var runtime = Path.Combine(root, "platforms", "dos", "runtime", "build.bat");
        var info = new ProcessStartInfo(Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe")
        {
            WorkingDirectory = work,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in new[] { "/d", "/c", runtime, work }) info.ArgumentList.Add(argument);
        info.Environment["WATCOM"] = WatcomRoot()!;
        info.Environment["FREERTOSX86_DISPLAY"] = mode;
        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        await process.WaitForExitAsync(timeout.Token);
        Assert.True(process.ExitCode == 0 && File.Exists(Path.Combine(work, "build", "FRTOSGUI.EXE")), await output + await errors);
    }
}
