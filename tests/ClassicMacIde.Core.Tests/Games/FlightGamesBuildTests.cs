using System.Diagnostics;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests.Games;

/// <summary>Builds the flight games with the real cross compilers, each as the wizard creates it; skipped without the tool.</summary>
public class FlightGamesBuildTests
{
    private static string Work(string name)
    {
        var work = Path.Combine(RetroCompileTests.RepoRoot(), ".local-tools", "compile-tests", "flight", name);
        if (Directory.Exists(work)) Directory.Delete(work, true);
        return work;
    }

    [Theory]
    [InlineData("lantern-reach", "dos-80386-vga", "vga")]
    [InlineData("lantern-reach", "dos-8088-hercules", "hercules")]
    [InlineData("thistle-raid", "dos-80386-vga", "vga")]
    [InlineData("thistle-raid", "dos-8088-hercules", "hercules")]
    public async Task DosBuildsWithOpenWatcom(string game, string profile, string mode)
    {
        var watcom = Environment.GetEnvironmentVariable("WATCOM") ?? @"C:\WATCOM";
        if (!OperatingSystem.IsWindows() || !File.Exists(Path.Combine(watcom, "binnt64", "wcl.exe"))) return;
        var work = Work(game + "-" + mode);
        ExampleGames.Create("dos-x86", game + "+gfx", work, profile);
        var info = new ProcessStartInfo(Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe")
        {
            WorkingDirectory = work, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
        };
        var runtime = Path.Combine(RetroCompileTests.RepoRoot(), "platforms", "dos", "runtime", "build.bat");
        foreach (var argument in new[] { "/d", "/c", runtime, work }) info.ArgumentList.Add(argument);
        info.Environment["WATCOM"] = watcom;
        info.Environment["FREERTOSX86_DISPLAY"] = mode;
        info.Environment["RETRO_FPS"] = Environment.GetEnvironmentVariable("CMS_FLIGHT_FPS") ?? "0";
        var edition = File.ReadAllText(Path.Combine(work, "src", "flight_edition.h"));
        Assert.Contains($"#define FLIGHT_MONO {(mode == "hercules" ? 1 : 0)}", edition);
        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        await process.WaitForExitAsync(timeout.Token);
        var log = await output + await errors;
        Assert.True(process.ExitCode == 0 && File.Exists(Path.Combine(work, "build", "FRTOSGUI.EXE")), log);
        // The frame counter build of the shared backend has a warning of its own; the normal build must be clean.
        if (info.Environment["RETRO_FPS"] == "0") Assert.DoesNotContain("Warning!", log);
    }

    [Theory]
    [InlineData("lantern-reach")]
    [InlineData("thistle-raid")]
    public void AmigaBuildsWithAmigaGcc(string game)
    {
        if (AmigaGccToolchain.Locate() is null) return;
        var repository = Environment.GetEnvironmentVariable("CMS_REPO_ROOT") ?? RetroCompileTests.RepoRoot();
        var work = Work(game + "-amiga");
        var profile = ExampleGames.ProfileOf("amiga");
        var project = ExampleGames.Create("amiga", game + "+gfx", work, profile.Id);
        var plan = SourceBuildPlan.Create("amiga", profile.Id, Path.GetFileNameWithoutExtension(project), work, repository);
        Assert.True(plan.CanBuild, string.Join("; ", plan.Missing));
        Directory.CreateDirectory(Path.Combine(work, "build"));
        foreach (var copy in plan.Copies) File.Copy(copy.Source, copy.Destination, true);
        foreach (var file in plan.Files) File.WriteAllText(file.Path, file.Content);
        foreach (var step in plan.Steps)
        {
            var start = new ProcessStartInfo(step.FileName) { WorkingDirectory = step.WorkingDirectory, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in step.Arguments) start.ArgumentList.Add(argument);
            foreach (var (key, value) in step.Environment ?? new Dictionary<string, string>()) start.Environment[key] = value;
            using var process = Process.Start(start)!;
            var text = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, text.Result + errors);
            Assert.DoesNotContain("warning:", errors);
        }
    }

    [RetroTheory]
    [InlineData("lantern-reach", "mac-plus-68k")]
    [InlineData("lantern-reach", "mac-ii-68k")]
    [InlineData("thistle-raid", "mac-plus-68k")]
    [InlineData("thistle-raid", "mac-ii-68k")]
    public void MacBuildsWithRetro68(string game, string profile)
    {
        var work = Work(game + "-" + profile);
        ExampleGames.Create("mac", game + "+gfx", work, profile);
        var source = Path.Combine(work, "src");
        MacProjectSourceWriter.WriteStandaloneGameBuild(source, "Flight");
        var build = Path.Combine(work, "build");
        var (code, output) = RetroToolchain.Bash(
            "set -e; cmake -S '" + RetroToolchain.ToWslPath(source) + "' -B '" + RetroToolchain.ToWslPath(build) +
            "' -DCMAKE_TOOLCHAIN_FILE=$HOME/retro68-build/toolchain/m68k-apple-macos/cmake/retro68.toolchain.cmake" +
            " && cmake --build '" + RetroToolchain.ToWslPath(build) + "' --parallel");
        Assert.True(code == 0 && Directory.GetFiles(build, "*.dsk").Length > 0, output);
    }
}
