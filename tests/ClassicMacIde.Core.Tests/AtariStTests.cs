using System.Diagnostics;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests;

/// <summary>The Atari ST and STE platform: wizard, sources, build plan, runner, disk images and, when the MiNT GCC is installed, real builds.</summary>
public sealed class AtariStTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("cms-st-");

    public void Dispose() => _root.Delete(recursive: true);

    public static TheoryData<string> Profiles => new() { AtariSt.StColor, AtariSt.StMono, AtariSt.SteColor, AtariSt.SteMono };

    private static MacTargetProfile Profile(string id) => TargetProfileCatalog.Find(id)!;

    private static IReadOnlyList<RetroProjectTemplate> Templates(string profileId)
    {
        var platform = RetroPlatformCatalog.CreateDefault().Get(AtariSt.Id);
        var (version, hardware) = platform.Versions.SelectMany(version => version.Hardware.Select(hardware => (version, hardware)))
            .Single(item => item.hardware.Id == profileId);
        var designer = DesignerPlatforms.For(AtariSt.Id);
        return platform.GetSoftwareTypes(hardware)
            .SelectMany(type => ((SourceRetroPlatform)designer).GetTemplates(version, hardware, type)).ToArray();
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void ColourAndMonochromeProfilesOfferTheirTemplates(string profileId)
    {
        var ids = Templates(profileId).Select(template => template.Id).ToArray();

        Assert.Contains(AtariSt.HelloTemplateId, ids);
        Assert.Contains(AtariSt.GemTemplateId, ids);
        Assert.Contains("spreadsheet", ids);
        Assert.Contains("word-processor", ids);
        Assert.Contains("depot-shift", ids);
        Assert.Contains("mars-conquest+gfx", ids);
        Assert.Contains("depot-shift+gfx", ids);
        // Without dedicated 1-bit art a graphical game is not offered for the monochrome monitor.
        Assert.Equal(!AtariSt.IsMono(profileId), ids.Contains("thistle-meadows+gfx") || ids.Contains("lantern-garden+gfx") || ids.Contains("hcm+gfx"));
        // Lantern Reach and Thistle Raid play on the monochrome monitor only.
        Assert.Equal(AtariSt.IsMono(profileId), ids.Contains("lantern-reach+gfx") && ids.Contains("thistle-raid+gfx"));
        Assert.Equal(AtariSt.IsMono(profileId) ? 640 : 320, Profile(profileId).ScreenWidth);
    }

    [Theory]
    [InlineData(AtariSt.StMono)]
    [InlineData(AtariSt.SteMono)]
    public void MonochromeGamesShipNativeFullScreenArt(string profileId)
    {
        var project = GameWorkspace.CreateProject(DesignerPlatforms.For(AtariSt.Id), "depot-shift+gfx", Profile(profileId),
            Path.Combine(_root.FullName, "Depot.cmideproj"));
        var directory = Path.GetDirectoryName(project)!;

        Assert.True(File.Exists(Path.Combine(directory, "src", "mono_art.h")));
        Assert.True(File.Exists(Path.Combine(directory, "src", "retro_mono_canvas.h")));
        Assert.True(File.Exists(Path.Combine(directory, "assets", "sprites", "depot_mac.cmsprites")));
        Assert.Contains("RETRO_ST_MONO", File.ReadAllText(Path.Combine(directory, "src", "retro_gfx_atarist.c")));
    }

    [Theory]
    [InlineData("lantern-reach+gfx")]
    [InlineData("thistle-raid+gfx")]
    public void MonochromeFlightGamesDrawNativelyAt640x400(string template)
    {
        var project = GameWorkspace.CreateProject(DesignerPlatforms.For(AtariSt.Id), template, Profile(AtariSt.StMono),
            Path.Combine(_root.FullName, "Flight.cmideproj"));
        var src = Path.Combine(Path.GetDirectoryName(project)!, "src");

        var edition = File.ReadAllText(Path.Combine(src, "flight_edition.h"));
        Assert.Contains("#define FLIGHT_W 640", edition);
        Assert.Contains("#define FLIGHT_H 400", edition);
        Assert.Contains("#define FLIGHT_INVERT 1", edition);
        Assert.True(File.Exists(Path.Combine(src, "flight_mono.c")));
        Assert.Contains("MONO_NO_POINTER", File.ReadAllText(Path.Combine(src, "retro_gfx_atarist.c")));
    }

    [Fact]
    public void TheBuildPlanReportsAMissingCompilerAndNamesAProgramForTos()
    {
        var project = GameWorkspace.CreateProject(DesignerPlatforms.For(AtariSt.Id), AtariSt.HelloTemplateId, Profile(AtariSt.StColor),
            Path.Combine(_root.FullName, "Hello Retro World.cmideproj"));

        var plan = SourceBuildPlan.Create(AtariSt.Id, AtariSt.StColor, "Hello Retro World", Path.GetDirectoryName(project)!, _root.FullName, _ => null);

        Assert.False(plan.CanBuild);
        Assert.Contains(plan.Missing, item => item.Contains("m68k-atari-mintelf", StringComparison.Ordinal));
        Assert.Equal("helloret.prg", Path.GetFileName(plan.ProgramPath));
        Assert.Equal(AtariSt.Id, plan.RunnerPlatformId);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void HatariRunsTheProgramFromTheBuildFolderInAWindow(string profileId)
    {
        var runner = Assert.IsType<HatariRunner>(EmulatorRunners.For(Profile(profileId)));
        var program = Path.Combine(_root.FullName, "game.prg");
        File.WriteAllBytes(program, [0x60, 0x1A]);

        var launch = runner.CreateLaunch("hatari.exe", new EmulatorRunRequest(_root.FullName, program, Profile(profileId)), _ => null);

        Assert.Equal(AtariSt.IsSte(profileId) ? "ste" : "st", launch.Arguments[1]);
        Assert.Equal(AtariSt.IsMono(profileId) ? "mono" : "rgb", launch.Arguments[3]);
        Assert.Contains("--window", launch.Arguments);
        Assert.DoesNotContain("--fullscreen", launch.Arguments);
        Assert.DoesNotContain("--tos", launch.Arguments);
        Assert.Equal(["--harddrive", _root.FullName, "--auto", "C:\\GAME.PRG"], launch.Arguments.TakeLast(4));
    }

    [Fact]
    public void HatariOnlyGetsAbsolutePathsOfFilesThatExist()
    {
        var profile = Profile("atari-st-color");
        var runner = new HatariRunner();
        var build = _root.CreateSubdirectory("build");
        File.WriteAllBytes(Path.Combine(build.FullName, "game.prg"), [0x60, 0x1A]);

        // A program path relative to the project, not to the IDE's current directory.
        var launch = runner.CreateLaunch("hatari.exe",
            new EmulatorRunRequest(_root.FullName, Path.Combine("build", "game.prg"), profile), _ => null);

        var folder = launch.Arguments[launch.Arguments.ToList().IndexOf("--harddrive") + 1];
        Assert.True(Path.IsPathFullyQualified(folder));
        Assert.Equal(build.FullName, folder);
        Assert.True(Path.IsPathFullyQualified(launch.WorkingDirectory));
        Assert.Throws<FileNotFoundException>(() => runner.CreateLaunch("hatari.exe",
            new EmulatorRunRequest(_root.FullName, Path.Combine("build", "missing.prg"), profile), _ => null));
    }

    [Fact]
    public void TheDiskImageHoldsTheProgramInTheAutoFolderAndSurvivesMsaPacking()
    {
        var program = new byte[5000];
        new Random(1).NextBytes(program.AsSpan(0, 2000));
        program[2100] = 0xE5;

        var image = AtariStDisk.Create("GAME", program, autoStart: true);

        Assert.Equal(737_280, image.Length);
        Assert.NotEqual(0x1234, AtariStDisk.Checksum(image));
        Assert.Equal(512, image[11] | image[12] << 8);
        Assert.Equal(9, image[24]);
        Assert.Equal("AUTO       ", System.Text.Encoding.ASCII.GetString(image, 512 * 7, 11));
        Assert.Equal(0x10, image[512 * 7 + 11]);
        var folderData = 512 * 7 + 112 * 32;
        Assert.Equal("GAME    PRG", System.Text.Encoding.ASCII.GetString(image, folderData + 64, 11));
        Assert.Equal(image, AtariStDisk.FromMsa(AtariStDisk.ToMsa(image)));
        Assert.True(AtariStDisk.ToMsa(image).Length < image.Length / 10);
    }

    [Fact]
    public void ProjectDiskImagesAreStAndMsa()
    {
        var build = _root.CreateSubdirectory("build");
        _root.CreateSubdirectory("src");
        var program = Path.Combine(build.FullName, "game.prg");
        File.WriteAllBytes(program, [0x60, 0x1A, 1, 2, 3]);

        var st = ProjectDiskImage.Create(AtariSt.Id, program);
        var msa = ProjectDiskImage.Create(AtariSt.Id, program, ProjectDiskImage.AtariStMsa);

        Assert.Equal(".st", st.Medium.Extension);
        Assert.Equal("atarist.720", st.Medium.FluxFormat);
        Assert.Equal(st.Data, AtariStDisk.FromMsa(msa.Data));
        Assert.Equal([ProjectDiskImage.AtariSt, ProjectDiskImage.AtariStMsa], ProjectDiskImage.ChoicesForPlatform(AtariSt.Id));
    }

    [Fact]
    public void SoundAndEditorsAreAvailable()
    {
        Assert.Equal("ay8910", Assert.Single(Core.Sound.SoundChips.For(AtariSt.Id)).Id);
        var capable = EditorLayouts.Capabilities(AtariSt.Id);
        Assert.True(capable.Sprites && capable.Sound && capable.Level && capable.Rules && capable.Palette);
        Assert.True(capable.Designer);   // the LVGL form projects; games and C programs do not show it
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory!.FullName, "ClassicMacIde.slnx"))) directory = directory.Parent;
        return directory.FullName;
    }

    /// <summary>Builds every template of a profile with the installed MiNT GCC (ATARI_GCC_HOME); skips without it.</summary>
    [Theory]
    [MemberData(nameof(Profiles))]
    public void EveryTemplateBuildsWithTheRealToolchain(string profileId)
    {
        if (AtariStToolchain.Locate(_root.FullName) is null)
        {
            return; // the compiler is not installed on this machine
        }

        var failures = new List<string>();
        // CMS_ST_ONLY narrows the run: template ids, or "*+win" for every id with that ending.
        var only = Environment.GetEnvironmentVariable("CMS_ST_ONLY")?.Split(',');
        foreach (var template in Templates(profileId))
        {
            // Each LVGL project compiles the whole library; the examples differ only in the form and one C file, so
            // the first one stands for all of them.
            if (LvglExamples.Handles(template.Id) && template.Id != LvglExamples.Ids[0]) continue;
            if (only is not null && !only.Any(o => o.StartsWith('*') ? template.Id.EndsWith(o[1..], StringComparison.Ordinal) : o == template.Id)) continue;
            // BASIC projects are translated first; TargetBuildTests builds them.
            if (Core.Basic.BasicTemplates.Handles(template.Id) && template.Id != Core.Basic.BasicTemplates.CConsoleId) continue;
            var folder = _root.CreateSubdirectory(profileId + "-" + template.Id.Replace('+', '-'));
            try
            {
                var file = GameWorkspace.CreateProject(DesignerPlatforms.For(AtariSt.Id), template.Id, Profile(profileId),
                    Path.Combine(folder.FullName, "Game.cmideproj"));
                var directory = Path.GetDirectoryName(file)!;
                // The checkout, not the temporary folder: the LVGL templates compile the LVGL sources from it.
                var plan = SourceBuildPlan.Create(AtariSt.Id, profileId, "Game", directory, RepositoryRoot());
                Assert.True(plan.CanBuild, string.Join("; ", plan.Missing));
                Directory.CreateDirectory(Path.Combine(directory, "build"));
                foreach (var response in plan.Files) File.WriteAllText(response.Path, response.Content);
                foreach (var step in plan.Steps)
                {
                    var start = new ProcessStartInfo(step.FileName)
                    {
                        WorkingDirectory = step.WorkingDirectory,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true,
                    };
                    foreach (var argument in step.Arguments) start.ArgumentList.Add(argument);
                    using var process = Process.Start(start)!;
                    var errors = process.StandardError.ReadToEndAsync();
                    var output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit();
                    if (process.ExitCode != 0)
                    {
                        failures.Add($"{template.Id}: {output}{errors.Result}");
                    }
                }

                if (File.Exists(plan.ProgramPath) && File.ReadAllBytes(plan.ProgramPath)[..2] is not [0x60, 0x1A])
                {
                    failures.Add($"{template.Id}: not a TOS program");
                }
            }
            catch (Exception error) when (error is ArgumentException or InvalidDataException or InvalidOperationException)
            {
                failures.Add($"{template.Id}: {error}");
            }
        }

        Assert.True(failures.Count == 0, string.Join("\n\n", failures.Select(f => f.Length > 1500 ? f[..1500] : f)));
    }
}
