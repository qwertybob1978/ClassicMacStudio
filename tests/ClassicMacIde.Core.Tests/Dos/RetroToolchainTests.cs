using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Toolchains;
using Xunit;

namespace ClassicMacIde.Core.Tests.Dos;

public sealed class RetroToolchainTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "rt-" + Guid.NewGuid().ToString("N"));

    public RetroToolchainTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void Touch(params string[] parts)
    {
        var path = Path.Combine([_root, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "x");
    }

    [Fact]
    public void Cc65IsFoundInLocalToolsAndBuildsAnEnvironment()
    {
        Assert.Null(Cc65Toolchain.Locate(_root, _ => null));
        Touch(".local-tools", "cc65", "bin", "cl65.exe");
        var toolchain = Cc65Toolchain.Locate(_root, _ => null);
        Assert.NotNull(toolchain);
        var command = toolchain!.CreateBuild("c64", ["main.c"], "out.prg", _root);
        Assert.EndsWith("cl65.exe", command.FileName);
        Assert.Equal(["-t", "c64", "-O", "-o", "out.prg", "main.c"], command.Arguments);
        Assert.Equal(toolchain.Home, command.Environment!["CC65_HOME"]);
    }

    [Theory]
    [InlineData("c64", false, "c64")]
    [InlineData("c128", false, "c128")]
    [InlineData("apple2", false, "apple2")]
    [InlineData("apple2", true, "apple2enh")]
    public void Cc65TargetsFollowThePlatform(string platform, bool enhanced, string expected) =>
        Assert.Equal(expected, Cc65Toolchain.TargetFor(platform, enhanced));

    [Fact]
    public void Z88dkNeedsItsConfigAndBuildsCpmPrograms()
    {
        Assert.Null(Z88dkToolchain.Locate(_root, _ => null));
        Touch(".local-tools", "z88dk", "z88dk", "lib", "config", "cpm.cfg");
        Touch(".local-tools", "z88dk", "z88dk", "bin", "zcc.exe");
        var toolchain = Z88dkToolchain.Locate(_root, _ => null)!;
        var command = toolchain.CreateBuild("cpm", ["a.c"], "a.com", _root);
        Assert.Equal(["+cpm", "-O2", "-o", "a.com", "a.c"], command.Arguments);
        Assert.Contains("lib", command.Environment!["ZCCCFG"]);
        Assert.StartsWith(Path.Combine(toolchain.Home, "bin"), command.Environment["PATH"]);
    }

    [Fact]
    public void CpmBuildPlansDoNotRunInteractiveProgramsDuringBuild()
    {
        Touch(".local-tools", "z88dk", "z88dk", "lib", "config", "cpm.cfg");
        Touch(".local-tools", "z88dk", "z88dk", "bin", "zcc.exe");
        Touch("src", "main.c");
        var plan = SourceBuildPlan.Create("cpm-z80", "c128-cpm", "Switch", _root, _root, _ => null);
        Assert.True(plan.CanBuild);
        Assert.Equal("+cpm", Assert.Single(plan.Steps).Arguments[0]);
        Assert.Null(plan.RunnerPlatformId);

        Touch(".local-tools", "cpm128", "system.d71");
        var runPlan = SourceBuildPlan.Create("cpm-z80", "c128-cpm", "Switch", _root, _root, _ => null);
        Assert.Single(runPlan.Steps);
        Assert.Equal("c128", runPlan.RunnerPlatformId);
        Assert.EndsWith("switch.d81", runPlan.EmulatorPath);
    }

    [Theory]
    [InlineData("mac", "retro_game_mac.c", "retro_bitmap.h", "portable-puzzle")]
    [InlineData("dos-x86", "retro_game_dos.c", "retro_bitmap.h", "portable-puzzle")]
    [InlineData("amiga", "retro_game_amiga.c", "retro_bitmap.h", "portable-puzzle")]
    [InlineData("c64", "retro_game_cc65.c", "retro_text_cells.h", "portable-puzzle")]
    [InlineData("apple2", "retro_game_cc65.c", "retro_text_cells.h", "portable-puzzle")]
    [InlineData("cpm-z80", "retro_game_cpm.c", "retro_text_cells.h", "portable-puzzle")]
    [InlineData("mac", "retro_game_mac.c", "retro_bitmap.h", "harbor-management")]
    [InlineData("dos-x86", "retro_game_dos.c", "retro_bitmap.h", "harbor-management")]
    [InlineData("amiga", "retro_game_amiga.c", "retro_bitmap.h", "harbor-management")]
    [InlineData("c64", "retro_game_cc65.c", "retro_text_cells.h", "harbor-management")]
    [InlineData("apple2", "retro_game_cc65.c", "retro_text_cells.h", "harbor-management")]
    [InlineData("cpm-z80", "retro_game_cpm.c", "retro_text_cells.h", "harbor-management")]
    [InlineData("mac", "retro_game_mac.c", "retro_bitmap.h", "watershed-strategy")]
    [InlineData("dos-x86", "retro_game_dos.c", "retro_bitmap.h", "watershed-strategy")]
    [InlineData("amiga", "retro_game_amiga.c", "retro_bitmap.h", "watershed-strategy")]
    [InlineData("c64", "retro_game_cc65.c", "retro_text_cells.h", "watershed-strategy")]
    [InlineData("apple2", "retro_game_cc65.c", "retro_text_cells.h", "watershed-strategy")]
    [InlineData("cpm-z80", "retro_game_cpm.c", "retro_text_cells.h", "watershed-strategy")]
    [InlineData("mac", "retro_game_mac.c", "retro_bitmap.h", "touchline-football")]
    [InlineData("dos-x86", "retro_game_dos.c", "retro_bitmap.h", "touchline-football")]
    [InlineData("amiga", "retro_game_amiga.c", "retro_bitmap.h", "touchline-football")]
    [InlineData("c64", "retro_game_cc65.c", "retro_text_cells.h", "touchline-football")]
    [InlineData("apple2", "retro_game_cc65.c", "retro_text_cells.h", "touchline-football")]
    [InlineData("cpm-z80", "retro_game_cpm.c", "retro_text_cells.h", "touchline-football")]
    [InlineData("mac", "retro_game_mac.c", "retro_bitmap.h", "depot-shift")]
    [InlineData("dos-x86", "retro_game_dos.c", "retro_bitmap.h", "depot-shift")]
    [InlineData("amiga", "retro_game_amiga.c", "retro_bitmap.h", "depot-shift")]
    [InlineData("c64", "retro_game_cc65.c", "retro_text_cells.h", "depot-shift")]
    [InlineData("apple2", "retro_game_cc65.c", "retro_text_cells.h", "depot-shift")]
    [InlineData("cpm-z80", "retro_game_cpm.c", "retro_text_cells.h", "depot-shift")]
    public void PortableGameWizardGeneratesTheMatchingBackend(string platformId, string backend, string drawingHeader, string templateId)
    {
        var platform = DesignerPlatforms.For(platformId);
        var version = platform.Versions.First(v => v.Hardware.Any(h => h.CanBuildAndRun));
        var hardware = version.Hardware.First(h => h.CanBuildAndRun);
        var profile = platform.TargetProfiles.Single(p => p.Id == hardware.Id);
        Assert.Contains(platform.GetTemplates(version, hardware, RetroSoftwareType.Game), t => t.Id == templateId);

        var output = platform.CreateProject(templateId, "Switchboard", profile);
        // The DOS backend also brings the shared INT 33h mouse module (dos_mouse.h).
        Assert.Equal((templateId == "portable-puzzle" ? 5 : 7) + (platformId == "dos-x86" ? 1 : 0), output.SourceFiles.Count);
        if (templateId == "harbor-management")
        {
            var data = ClassicMacIde.Core.Data.DataSet.FromJson(output.SourceFiles["harbor.cmdata"]);
            Assert.Empty(data.Validate());
            Assert.Equal(4, data.FindTable("scenarios")!.Rows.Count);
            Assert.Equal(LicenseHeader.Apply("harbor_data.h", ClassicMacIde.Core.Data.DataTableExporters.ToC(data)), output.SourceFiles["harbor_data.h"]);
        }
        if (templateId == "watershed-strategy")
        {
            var map = ClassicMacIde.Core.Assets.HexMap.FromJson(output.SourceFiles["watershed.cmhex"]);
            Assert.Empty(map.Validate());
            Assert.Equal(2, map.Scenarios[0].Objectives.Count);
            Assert.Equal(LicenseHeader.Apply("watershed_map.h", ClassicMacIde.Core.Assets.HexMapExporters.ToC(map, "mac")), output.SourceFiles["watershed_map.h"]);
        }
        if (templateId == "touchline-football")
        {
            var data = ClassicMacIde.Core.Data.DataSet.FromJson(output.SourceFiles["touchline.cmdata"]);
            Assert.Empty(data.Validate());
            Assert.Equal(6, data.FindTable("roster")!.Rows.Count);
            Assert.Equal(LicenseHeader.Apply("touchline_data.h", ClassicMacIde.Core.Data.DataTableExporters.ToC(data)), output.SourceFiles["touchline_data.h"]);
        }
        if (templateId == "depot-shift")
        {
            var data = ClassicMacIde.Core.Data.DataSet.FromJson(output.SourceFiles["depot.cmdata"]);
            Assert.Equal(LicenseHeader.Apply("depot_data.h", ClassicMacIde.Core.Data.DepotLevelPack.Export(data)), output.SourceFiles["depot_data.h"]);
        }
        Assert.Contains(backend, output.SourceFiles.Keys);
        Assert.Contains(drawingHeader, output.SourceFiles.Keys);

        var source = Path.Combine(_root, platform.SourceFolderName);
        Directory.CreateDirectory(source);
        foreach (var (name, contents) in output.SourceFiles)
        {
            File.WriteAllText(Path.Combine(source, name), contents);
        }

        platform.WriteGeneratedSources(output.Project, _root);
        Assert.Equal(output.SourceFiles["main.c"], File.ReadAllText(Path.Combine(source, "main.c")));
        if (platformId == "mac")
        {
            var build = File.ReadAllText(Path.Combine(source, "CMakeLists.txt"));
            Assert.Contains("add_application(DesignerForm main.c retro_game_mac.c)", build);
        }
    }

    [Fact]
    public void DepotLevelPackDistinguishesSolutionsDeadlocksAndSearchLimits()
    {
        var platform = DesignerPlatforms.For("cpm-z80");
        var output = platform.CreateProject("depot-shift", "Depot", platform.TargetProfiles[0]);
        var data = ClassicMacIde.Core.Data.DataSet.FromJson(output.SourceFiles["depot.cmdata"]);

        // Every level of the pack is solvable within the editor's search limit.
        Assert.Equal(new int?[] { 9, 35, 18, 30, 29, 38, 42, 40, 44, 68, 64, 58 },
            ClassicMacIde.Core.Data.DepotLevelPack.Check(data).Select(level => level.ShortestMoves));
        Assert.True(ClassicMacIde.Core.Data.DepotLevelPack.Check(data, stateLimit: 1).First().LimitReached);

        var levels = data.FindTable("levels")!;
        levels.Rows.Clear();
        levels.Rows.Add(["Corner", "#########", "#$@ .   #", "#       #",
            "#       #", "#       #", "#       #", "#########"]);
        var deadlock = Assert.Single(ClassicMacIde.Core.Data.DepotLevelPack.Check(data));
        Assert.Null(deadlock.ShortestMoves);
        Assert.False(deadlock.LimitReached);

        levels.Rows[0][1] = "#";
        Assert.Throws<InvalidDataException>(() => ClassicMacIde.Core.Data.DepotLevelPack.Export(data));
    }

    [Fact]
    public void AppleCommanderPutsTheProgramOnTheDiskAsAnAppleSingleFile()
    {
        Touch(".local-tools", "applecommander", "ac.exe");
        var tool = AppleCommanderTool.Locate(_root, _ => null)!;
        var steps = tool.CreateDiskSteps("d.po", "hello.apple", "HELLO", _root);
        var step = Assert.Single(steps);
        Assert.Equal(["-as", "d.po", "HELLO"], step.Arguments);
        Assert.Equal("hello.apple", step.StdinFile);
    }

    [Fact]
    public void AmigaBuildRunsInsideWsl()
    {
        var command = new AmigaGccToolchain("~/amiga/opt").CreateBuild(["main.c"], "d:/p/out", "d:/p");
        Assert.Equal("wsl.exe", command.FileName);
        Assert.Contains("m68k-amigaos-gcc", command.Arguments[^1]);
    }

    [Fact]
    public void AmigaLvglBuildUsesTheRuntimeBuildScript()
    {
        var command = new AmigaGccToolchain("~/amiga/opt").CreateLvglBuild("d:/r/platforms/amiga/runtime", "d:/p", "d:/p/build/out", "68020");
        Assert.Equal("wsl.exe", command.FileName);
        var script = command.Arguments[^1];
        Assert.Contains("runtime/build.sh", script);
        Assert.Contains("CPU=68020", script);
        Assert.Contains("d:/p/build/out", script);
    }

    [Fact]
    public void AmigaProjectsThatIncludeLvglAreDetected()
    {
        var folder = Path.Combine(Path.GetTempPath(), "lv-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var plain = Path.Combine(folder, "plain.c");
            var form = Path.Combine(folder, "form.c");
            File.WriteAllText(plain, "int main(void){return 0;}\n");
            File.WriteAllText(form, "#include \"lvgl.h\"\nvoid form_create(lv_obj_t *s){}\n");
            Assert.False(AmigaGccToolchain.UsesLvgl([plain]));
            Assert.True(AmigaGccToolchain.UsesLvgl([plain, form]));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void ViceAndAppleWinRunnersAreRegisteredAndLaunchTheProgram()
    {
        Assert.Contains(EmulatorRunners.All, runner => runner is ViceRunner { PlatformId: "c64" });
        Assert.Contains(EmulatorRunners.All, runner => runner is ViceRunner { PlatformId: "c128" });
        Assert.Contains(EmulatorRunners.All, runner => runner is AppleWinRunner);
        var launch = new AppleWinRunner().CreateLaunch("AppleWin.exe", new EmulatorRunRequest(_root, "d.po", TargetProfileCatalog.All[0]));
        Assert.Equal(["-model", "apple2ee", "-d1", "d.po", "-no-printscreen-dlg"], launch.Arguments);
        Touch(".local-tools", "vice", "SDL2VICE-x", "x64sc.exe");
        Assert.NotNull(new ViceRunner("c64").Locate(_root, _ => null));
        Assert.Null(new ViceRunner("c128").Locate(_root, _ => null));
    }
}

public sealed class WinUaeConfigTests
{
    [Fact]
    public void A1200ConfigUsesAgaKickstart31AndMountsTheProject()
    {
        var config = ClassicMacIde.Core.Platforms.Emulators.WinUaeRunner.CreateConfig("amiga-1200", @"C:\Amiga", @"D:\p\build");
        Assert.Contains("chipset=aga", config);
        Assert.Contains(@"C:\Amiga\Shared\rom\amiga-os-310-a1200.rom", config);
        Assert.Contains(@"filesystem2=rw,DH1:Project:D:\p\build,0", config);
        Assert.Contains("cpu_24bit_addressing=false", config);
    }

    [Fact]
    public void A500ConfigUsesOcsKickstart13AndTheGeneratedBootFloppy()
    {
        var config = ClassicMacIde.Core.Platforms.Emulators.WinUaeRunner.CreateConfig("amiga-500", @"C:\Amiga", @"D:\p\build", @"D:\p\build\boot.adf");
        Assert.Contains("chipset=ocs", config);
        Assert.Contains("amiga-os-130.rom", config);
        Assert.Contains(@"floppy0=D:\p\build\boot.adf", config);
        Assert.DoesNotContain("workbench", config, StringComparison.OrdinalIgnoreCase);
    }
}

public sealed class SourcePlatformTests : IDisposable
{
    private readonly string _project = Path.Combine(Path.GetTempPath(), "sp-" + Guid.NewGuid().ToString("N"));

    public SourcePlatformTests() => Directory.CreateDirectory(Path.Combine(_project, "src"));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_project, recursive: true);
        }
        catch (IOException)
        {
            // WSL keeps the working folder open for a moment after the compiler exits.
        }
    }

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "platforms")) &&
                File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Repository root not found.");
    }

    [Theory]
    [InlineData("c64", "c64-pal", "text-screen")]
    [InlineData("c64", "c64-pal", "sprite-game")]
    [InlineData("apple2", "apple-iie", "text-app")]
    [InlineData("apple2", "apple-iie", "hires-game")]
    [InlineData("c64", "c64-pal", "portable-puzzle")]
    [InlineData("apple2", "apple-iie", "portable-puzzle")]
    [InlineData("cpm-z80", "c128-cpm", "hello")]
    [InlineData("cpm-z80", "c128-cpm", "portable-puzzle")]
    [InlineData("amiga", "amiga-1200", "hello-window")]
    [InlineData("amiga", "amiga-500", "game-loop")]
    [InlineData("c64", "c64-pal", "spreadsheet")]
    [InlineData("c64", "c128-native-80", "spreadsheet")]
    [InlineData("c64", "c128-native-40", "spreadsheet")]
    [InlineData("apple2", "apple-iie", "spreadsheet")]
    [InlineData("cpm-z80", "c128-cpm", "spreadsheet")]
    [InlineData("amiga", "amiga-1200", "spreadsheet")]
    [InlineData("amiga", "amiga-500", "spreadsheet")]
    [InlineData("amiga", "amiga-1200", "hcm+gfx")]
    [InlineData("amiga", "amiga-500-workbench", "word-processor")]
    [InlineData("amiga", "amiga-500-workbench", "spreadsheet")]
    [InlineData("amiga", "amiga-500-workbench", "depot-shift+gfx")]
    [InlineData("amiga", "amiga-500-workbench", "hcm+gfx")]
    [InlineData("amiga", "amiga-500-workbench", "mars-conquest+gfx")]
    [InlineData("amiga", "amiga-1200-workbench", "word-processor")]
    [InlineData("amiga", "amiga-1200-workbench", "spreadsheet")]
    [InlineData("amiga", "amiga-1200-workbench", "depot-shift+gfx")]
    [InlineData("amiga", "amiga-1200-workbench", "hcm+gfx")]
    [InlineData("amiga", "amiga-1200-workbench", "mars-conquest+gfx")]
    [InlineData("c64", "c64-pal", "hcm+gfx")]
    [InlineData("c64", "c128-native-80", "hcm")]
    [InlineData("apple2", "apple-iie", "hcm")]
    [InlineData("c64", "c128-native-40", "hcm")]
    [InlineData("cpm-z80", "c128-cpm", "hcm")]
    public void TemplatesCreateProjectsThatBuildWithTheInstalledToolchain(string platformId, string profileId, string templateId)
    {
        var platform = DesignerPlatforms.For(platformId);
        var profile = platform.TargetProfiles.Single(p => p.Id == profileId);
        var output = platform.CreateProject(templateId, "Demo", profile);
        Assert.Equal(platformId, output.Project.PlatformId);
        foreach (var source in output.SourceFiles)
        {
            File.WriteAllText(Path.Combine(_project, "src", source.Key), source.Value);
        }

        var plan = SourceBuildPlan.Create(platformId, profileId, "Demo", _project, RepositoryRoot());
        if (!plan.CanBuild)
        {
            return; // toolchain not installed on this machine: the plan reports what is missing
        }

        Directory.CreateDirectory(Path.Combine(_project, "build"));
        foreach (var copy in plan.Copies)
        {
            File.Copy(copy.Source, copy.Destination, overwrite: true);
        }

        foreach (var file in plan.Files)
        {
            File.WriteAllText(file.Path, file.Content);
        }

        foreach (var step in plan.Steps)
        {
            var info = new System.Diagnostics.ProcessStartInfo(step.FileName)
            {
                WorkingDirectory = step.WorkingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = step.StdinFile is not null,
            };
            foreach (var argument in step.Arguments)
            {
                info.ArgumentList.Add(argument);
            }

            foreach (var (key, value) in step.Environment ?? new Dictionary<string, string>())
            {
                info.Environment[key] = value;
            }

            using var process = System.Diagnostics.Process.Start(info)!;
            if (step.StdinFile is not null)
            {
                using var input = File.OpenRead(step.StdinFile);
                input.CopyTo(process.StandardInput.BaseStream);
                process.StandardInput.Close();
            }

            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            Assert.True(process.WaitForExit(60_000), step.FileName);
            Assert.True(process.ExitCode == 0, $"{step.FileName}: {stdout.Result}{stderr.Result}");
        }

        Assert.True(File.Exists(plan.ProgramPath), plan.ProgramPath);
    }

    [Fact]
    public void PlansReportMissingToolsAndSources()
    {
        var empty = Path.Combine(Path.GetTempPath(), "none-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(empty);
        try
        {
            var plan = SourceBuildPlan.Create("c64", "c64-pal", "Demo", _project, empty, _ => null);
            Assert.False(plan.CanBuild);
            Assert.Contains(plan.Missing, item => item.Contains("cc65"));
            Assert.Contains(plan.Missing, item => item.Contains("C source"));
        }
        finally
        {
            Directory.Delete(empty, true);
        }
    }

    [Fact]
    public void SourceProfilesAreInTheTargetCatalog()
    {
        foreach (var id in new[] { "c64-pal", "apple-iie", "amiga-500", "amiga-1200", "c128-cpm" })
        {
            Assert.NotNull(TargetProfileCatalog.Find(id));
        }
    }
}

