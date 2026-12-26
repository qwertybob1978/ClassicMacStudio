using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source.Apps;
using ClassicMacIde.Core.Platforms.Toolchains;
using Xunit;

namespace ClassicMacIde.Core.Tests.Apps;

/// <summary>The spreadsheet application template: registration on every platform and the portable engine on the host.</summary>
public sealed class SpreadsheetAppTests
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

    [Theory]
    [InlineData("mac", "mac-plus-68k")]
    [InlineData("dos-x86", "dos-80386-vga")]
    [InlineData("amiga", "amiga-1200")]
    [InlineData("c64", "c64-pal")]
    [InlineData("c64", "c128-native-80")]
    [InlineData("c64u", PlatformFamily.UltimateU64)]
    [InlineData("apple2", "apple-iie")]
    [InlineData("cpm-z80", "c128-cpm")]
    public void EveryPlatformOffersTheSpreadsheetAndReopensItsWorkspace(string platformId, string profileId)
    {
        var platform = DesignerPlatforms.For(platformId);
        var found = platform.Versions
            .SelectMany(version => version.Hardware.Select(hardware => (version, hardware)))
            .Where(pair => pair.hardware.Id == profileId)
            .SelectMany(pair => platform.GetTemplates(pair.version, pair.hardware, RetroSoftwareType.Desktop))
            .Any(template => template.Id == SpreadsheetApp.TemplateId);
        Assert.True(found, $"{platformId}/{profileId}");

        var profile = platform.TargetProfiles.Single(item => item.Id == profileId);
        var directory = Directory.CreateTempSubdirectory("cms-sheet-");
        try
        {
            var file = GameWorkspace.CreateProject(platform, SpreadsheetApp.TemplateId, profile,
                Path.Combine(directory.FullName, "Sheet.cmideproj"));
            var project = ClassicMacProjectSerializer.Load(file, platform.CreateWidgetRegistry(), platform.CreateComponentRegistry());
            Assert.Equal(platformId, project.PlatformId);
            Assert.Equal(profileId, project.TargetProfileId);
            var source = Path.Combine(directory.FullName, "src");
            Assert.True(File.Exists(Path.Combine(source, "sheet.c")));
            Assert.True(File.Exists(Path.Combine(source, "sheet.h")));

            var entry = platformId switch { "mac" => "ss_mac.c", "dos-x86" => "ss_dos.c", _ => "main.c" };
            Assert.False(string.IsNullOrWhiteSpace(File.ReadAllText(Path.Combine(source, entry))));
            if (platformId == "mac")
            {
                Assert.True(File.Exists(Path.Combine(source, "CMakeLists.txt")));
                Assert.False(File.Exists(Path.Combine(source, "main.c")));
                Assert.False(File.Exists(Path.Combine(source, "user_events.c")));
            }
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("amiga-a1200-hires-lace-256", true)]
    [InlineData("amiga-a4000-hires-lace-256", true)]
    [InlineData("amiga-a1200-productivity-256", true)]
    [InlineData("amiga-a500plus-hires-lace", true)]
    [InlineData("amiga-1200", false)]
    [InlineData("amiga-500", false)]
    [InlineData("amiga-a600-hires", false)]
    [InlineData("amiga-a2000-lores", false)]
    public void AmigaSpreadsheetAndWordProcessorUseTheHighResolutionVariantOnlyOnHighResolutionProfiles(string profileId, bool high)
    {
        var platform = DesignerPlatforms.For("amiga");
        var profile = platform.TargetProfiles.Single(item => item.Id == profileId);
        Assert.Equal(high, SpreadsheetApp.IsAmigaHighResolution(profile));
        var sheet = platform.CreateProject(SpreadsheetApp.TemplateId, "Sheet", profile).SourceFiles["ss_config.h"];
        Assert.Equal(high, sheet.Contains("#define SS_HIRES_LACE", StringComparison.Ordinal));
        Assert.Contains("/* #define SS_SELFTEST */", sheet);   // off by default, the live tests switch it on
        if (high)
        {
            Assert.Contains("#define SS_SCREEN_H " + profile.ScreenHeight, sheet);
        }

        var wp = platform.CreateProject(WordProcessorTemplate.TemplateId, "Words", profile).SourceFiles;
        Assert.Equal(high, wp["wp_config.h"].Contains("#define WP_HIRES", StringComparison.Ordinal));
        Assert.Equal(high, wp.ContainsKey("gui_config.h"));
        Assert.Contains("/* #define WP_SELFTEST */", wp["wp_config.h"]);
        if (high)
        {
            Assert.Contains("#define GUI_HEIGHT " + profile.ScreenHeight, wp["gui_config.h"]);
        }
    }

    [Fact]
    public void OlderDosSpreadsheetOpensFromGeneratedFolderWithFullScreenProperties()
    {
        var directory = Directory.CreateTempSubdirectory("cms-sheet-");
        try
        {
            var platform = DesignerPlatforms.For("dos-x86");
            var source = Directory.CreateDirectory(Path.Combine(directory.FullName, "generated"));
            File.WriteAllText(Path.Combine(source.FullName, "ss_dos.c"), "int main(void) { return 0; }");
            var file = Path.Combine(directory.FullName, "Sheet.cmideproj");
            ClassicMacProjectSerializer.Save(file, new ClassicMacProject("Sheet", "dos-80386-vga", "Sheet", [], platformId: platform.Id));

            var project = ClassicMacProjectSerializer.Load(file, platform.CreateWidgetRegistry(), platform.CreateComponentRegistry());
            Assert.False(project.FormProperties.ShowTitleBar);
            Assert.Empty(platform.WriteGeneratedSources(project, directory.FullName));
            Assert.False(File.Exists(Path.Combine(source.FullName, "gui_task.c")));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void MacSpreadsheetUsesItsOwnStandaloneBuild()
    {
        var directory = Path.Combine(Path.GetTempPath(), "sheet-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "ss_mac.c"), "int x;");
            Assert.Equal("ss_mac.c", MacProjectSourceWriter.FindStandaloneBackend(directory));
            Assert.Equal(["CMakeLists.txt"], MacProjectSourceWriter.WriteStandaloneGameBuild(directory, "Sheet"));
            Assert.Contains("add_application(Sheet ${APP_SOURCES})", File.ReadAllText(Path.Combine(directory, "CMakeLists.txt")));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("-DSS_FIXED")]
    [InlineData("-DSS_FIXED -DSS_FORCE_RAWIO")]   // the file code of the cc65 machines (C64, C128, Apple II): open / read / write
    public void EngineSelfTestPassesOnTheHost(string define)
    {
        // Compiled as strict C89 with the host gcc (WSL on Windows); skipped when no gcc is available.
        var root = RepoRoot();
        var engine = Path.Combine(root, "src", "ClassicMacIde.Core", "Platforms", "Source", "Apps");
        var test = Path.Combine(root, "tests", "ClassicMacIde.Core.Tests", "Apps", "sheet_selftest.c");
        var exe = "/tmp/sheet_selftest_" + (define.Length == 0 ? "double" : define.Contains("RAWIO") ? "rawio" : "fixed");
        (int ExitCode, string Output) result;
        try
        {
            result = RetroToolchain.Bash("command -v gcc >/dev/null || exit 77; " +
                $"gcc -std=c89 -pedantic -Wall -Wextra -DSS_TRACE {define} -I'{RetroToolchain.ToWslPath(engine)}' " +
                $"-o {exe} '{RetroToolchain.ToWslPath(test)}' '{RetroToolchain.ToWslPath(Path.Combine(engine, "sheet.c"))}' && {exe}", 300);
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return; // no WSL on this machine
        }

        if (result.ExitCode == 77)
        {
            return; // no gcc
        }

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains("ALL PASS", result.Output);
    }

    [RetroFact]
    public void MacSpreadsheetBuildsWithRetro68()
    {
        var work = Path.Combine(RepoRoot(), ".local-tools", "compile-tests", "sheet-mac-" + Guid.NewGuid().ToString("N"));

        var platform = DesignerPlatforms.For("mac");
        GameWorkspace.CreateProject(platform, SpreadsheetApp.TemplateId,
            platform.TargetProfiles.Single(item => item.Id == "mac-plus-68k"), Path.Combine(work, "Sheet.cmideproj"));
        var source = Path.Combine(work, "src");
        // Projects made by the old wizard still have these two files.
        MacProjectSourceWriter.EnsureUserSourceFiles(source);
        Assert.True(File.Exists(Path.Combine(source, "CMakeLists.txt")));
        var build = Path.Combine(work, "build");
        var (code, text) = RetroToolchain.Bash(
            "set -e; cmake -S '" + RetroToolchain.ToWslPath(source) + "' -B '" + RetroToolchain.ToWslPath(build) +
            "' -DCMAKE_TOOLCHAIN_FILE=$HOME/retro68-build/toolchain/m68k-apple-macos/cmake/retro68.toolchain.cmake" +
            " && cmake --build '" + RetroToolchain.ToWslPath(build) + "' --parallel");
        Assert.True(code == 0 && Directory.GetFiles(build, "*.APPL").Length > 0, text);
    }

    [Theory]
    [InlineData("c128-native-80", true)]
    [InlineData("c128-native-40", false)]
    public void TheC128EightyColumnProfileSwitchesTheTerminalToTheVdc(string profileId, bool eighty)
    {
        var directory = Path.Combine(RepoRoot(), ".local-tools", "compile-tests", "ss-switch-" + profileId);
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
        var platform = DesignerPlatforms.For("c64");
        var project = GameWorkspace.CreateProject(platform, SpreadsheetApp.TemplateId,
            platform.TargetProfiles.First(item => item.Id == profileId), Path.Combine(directory, "Sheet.cmideproj"));
        var plan = SourceBuildPlan.Create("c64", profileId, Path.GetFileNameWithoutExtension(project), directory, RepoRoot());
        if (!plan.CanBuild) { return; } // cc65 not installed
        Assert.Equal(eighty, plan.Steps.Any(step => step.Arguments.Contains("-DTERM_C128_80")));
    }

    [Fact]
    public void DosSpreadsheetBuildsWithOpenWatcom()
    {
        var watcom = Environment.GetEnvironmentVariable("WATCOM");
        watcom = string.IsNullOrWhiteSpace(watcom) ? @"C:\WATCOM" : watcom;
        var bin = Directory.Exists(Path.Combine(watcom, "binnt64")) ? "binnt64" : "binnt";
        if (!OperatingSystem.IsWindows() || !File.Exists(Path.Combine(watcom, bin, "wcl.exe")))
        {
            return; // Open Watcom is not installed
        }

        var work = Path.Combine(RepoRoot(), ".local-tools", "compile-tests", "sheet-dos-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(work);
        var platform = DesignerPlatforms.For("dos-x86");
        var output = platform.CreateProject(SpreadsheetApp.TemplateId, "Sheet", platform.TargetProfiles.Single(item => item.Id == "dos-80386-vga"));
        foreach (var file in output.SourceFiles)
        {
            File.WriteAllText(Path.Combine(work, file.Key), file.Value);
        }

        var info = new System.Diagnostics.ProcessStartInfo(Path.Combine(watcom, bin, "wcl.exe"))
        {
            WorkingDirectory = work,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in new[] { "-q", "-bt=dos", "-0", "-ml", "-os", "-i=" + Path.Combine(RepoRoot(), "platforms", "dos", "runtime"), "-fe=sheet.exe", "sheet.c", "ss_dos.c" })
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment["WATCOM"] = watcom;
        info.Environment["INCLUDE"] = Path.Combine(watcom, "h");
        info.Environment["PATH"] = Path.Combine(watcom, bin) + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");
        using var process = System.Diagnostics.Process.Start(info)!;
        var text = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0 && File.Exists(Path.Combine(work, "sheet.exe")), text);
    }

    /// <summary>Per platform: pixels per character and the padding a label needs inside its button (proportional Mac font is measured conservatively).</summary>
    [Theory]
    [InlineData("ss_mac.c", 6, 8, 512)]
    [InlineData("ss_dos.c", 8, 8, 640)]
    [InlineData("ss_amiga.c", 8, 8, 640)]
    public void ToolbarLabelsFitTheirButtons(string file, int pixelsPerCharacter, int padding, int screenWidth)
    {
        var source = File.ReadAllText(Path.Combine(
            RepoRoot(), "src", "ClassicMacIde.Core", "Platforms", "Source", "Apps", file));
        var buttons = System.Text.RegularExpressions.Regex.Matches(source, "\\{ \"([^\"]+)\", (\\d+), CMD_");
        Assert.True(buttons.Count >= 12, file);
        var total = 6;
        foreach (System.Text.RegularExpressions.Match button in System.Text.RegularExpressions.Regex.Matches(source, "\\{ (?:\"[^\"]*\"|0), (\\d+), (?:CMD_\\w+|0) \\}"))
        {
            total += int.Parse(button.Groups[1].Value) + (button.Value.StartsWith("{ 0,", StringComparison.Ordinal) ? 0 : 4);
        }

        Assert.True(total <= screenWidth, $"{file}: the toolbar is {total}px wide, the screen {screenWidth}px");
        if (file == "ss_amiga.c")
        {
            // the high-resolution variant makes every button 2 pixels wider (tool_w in ss_amiga.c)
            Assert.True(total + 2 * buttons.Count <= screenWidth, $"{file}: the hires toolbar is {total + 2 * buttons.Count}px wide, the screen {screenWidth}px");
        }

        foreach (System.Text.RegularExpressions.Match button in buttons)
        {
            var label = button.Groups[1].Value;
            var width = int.Parse(button.Groups[2].Value);
            Assert.True(label.Length * pixelsPerCharacter + padding <= width,
                $"{file}: label '{label}' needs {label.Length * pixelsPerCharacter + padding}px but the button is {width}px wide");
        }
    }

    [Fact]
    public void TextModeToolbarsFitTheScreenWidth()
    {
        var source = File.ReadAllText(Path.Combine(
            RepoRoot(), "src", "ClassicMacIde.Core", "Platforms", "Source", "Apps", "ss_text.c"));
        var lines = System.Text.RegularExpressions.Regex.Matches(source, "fit\\(line, \" (/[^\"]*)\", W\\)");
        Assert.Equal(2, lines.Count);
        Assert.True(lines[0].Groups[1].Value.Length + 1 <= 80, "80-column toolbar");
        Assert.True(lines[1].Groups[1].Value.Length + 1 <= 40, "40-column toolbar");
    }
}
