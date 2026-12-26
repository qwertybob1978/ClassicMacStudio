using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Dos;
using ClassicMacIde.Core.Platforms.Toolchains;
using Xunit;

namespace ClassicMacIde.Core.Tests;

/// <summary>The MS-DOS desktop platform (FreeRTOS multitasking).</summary>
public sealed class DosDesktopTests
{
    [Fact]
    public void TheDesktopIsAPlatformWithItsOwnProfilesAndTemplates()
    {
        var platform = DesignerPlatforms.For(DosDesktopRetroPlatform.PlatformId);
        var version = Assert.Single(platform.Versions);

        Assert.Equal(platform.TargetProfiles.Select(profile => profile.Id), version.Hardware.Select(hardware => hardware.Id));
        Assert.All(version.Hardware, hardware => Assert.Equal(
            [DosDesktopRetroPlatform.DesktopTemplateId, DosDesktopRetroPlatform.SuiteTemplateId, DosDesktopRetroPlatform.LvglTemplateId,
                DosDesktopRetroPlatform.GamesTemplateId, DosDesktopRetroPlatform.MusicTemplateId],
            platform.GetTemplates(version, hardware, RetroSoftwareType.Desktop).Select(template => template.Id)));
    }

    [Fact]
    public void ASuiteProjectListsItsProgramsAndHoldsEachGameInItsOwnFolder()
    {
        var keep = Environment.GetEnvironmentVariable("CMS_DESKTOP_OUT");       // to build the result by hand
        var directory = keep ?? Directory.CreateTempSubdirectory("cms-desktop-test-").FullName;
        try
        {
            var platform = DesignerPlatforms.For(DosDesktopRetroPlatform.PlatformId);
            var project = GameWorkspace.CreateProject(platform, DosDesktopRetroPlatform.SuiteTemplateId,
                platform.TargetProfiles[0], Path.Combine(directory, "Desk.cmideproj"));
            var source = Path.Combine(directory, "src");
            var programs = File.ReadAllLines(Path.Combine(source, DosDesktopRetroPlatform.AppsFile))
                .Where(line => !line.StartsWith('#') && line.Length > 0).Select(line => line.Split('|')).ToList();

            Assert.True(File.Exists(project));
            Assert.Contains(programs, fields => fields[0] == "taskman" && fields[2] == "builtin");
            foreach (var fields in programs.Where(fields => fields[2] != "builtin"))
            {
                var first = fields[2] == "grid" ? "sheet.c" : "main.c";
                Assert.True(File.Exists(Path.Combine(source, fields[3], first)), fields[0]);
            }

            Assert.True(File.Exists(Path.Combine(source, "apps", "depot", "depot_data.h")));
            Assert.Equal(["words"], programs.Where(fields => fields[2] == "desk").Select(fields => fields[0]));
            Assert.Equal(["sheet"], programs.Where(fields => fields[2] == "grid").Select(fields => fields[0]));
            Assert.True(File.Exists(Path.Combine(source, "apps", "words", "wp_core.c")));
            Assert.True(File.Exists(Path.Combine(source, "apps", "sheet", "sheet.h")));
            Assert.Equal(ProjectKind.Application, EditorLayouts.KindOf(directory, "src", DosDesktopRetroPlatform.PlatformId));
        }
        finally
        {
            if (keep is null) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void AGamesProjectHoldsEachGraphicalGameInItsOwnFolder()
    {
        var keep = Environment.GetEnvironmentVariable("CMS_DESKTOP_GAMES_OUT");       // to build the result by hand
        var directory = keep ?? Directory.CreateTempSubdirectory("cms-desktop-games-").FullName;
        try
        {
            var platform = DesignerPlatforms.For(DosDesktopRetroPlatform.PlatformId);
            GameWorkspace.CreateProject(platform, DosDesktopRetroPlatform.GamesTemplateId, platform.TargetProfiles[0],
                Path.Combine(directory, "Games.cmideproj"));
            var source = Path.Combine(directory, "src");
            var games = File.ReadAllLines(Path.Combine(source, DosDesktopRetroPlatform.AppsFile))
                .Select(line => line.TrimStart('#').Split('|')).Where(fields => fields.Length > 3 && fields[2] == "gfx").ToList();

            Assert.Equal(24, games.Count);
            Assert.All(games, fields =>
            {
                Assert.True(fields[0].Length <= 11, fields[0]);
                Assert.True(File.Exists(Path.Combine(source, fields[3], "main.c")), fields[0]);
                Assert.True(File.Exists(Path.Combine(source, fields[3], "retro_gfx_dos.c")), fields[0]);
            });
        }
        finally
        {
            if (keep is null) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void AnLvglProjectHoldsTheFiveExamplesAsFormPrograms()
    {
        var keep = Environment.GetEnvironmentVariable("CMS_DESKTOP_LVGL_OUT");       // to build the result by hand
        var directory = keep ?? Directory.CreateTempSubdirectory("cms-desktop-lvgl-").FullName;
        try
        {
            var platform = DesignerPlatforms.For(DosDesktopRetroPlatform.PlatformId);
            GameWorkspace.CreateProject(platform, DosDesktopRetroPlatform.LvglTemplateId, platform.TargetProfiles[0],
                Path.Combine(directory, "Forms.cmideproj"));
            var source = Path.Combine(directory, "src");
            var forms = File.ReadAllLines(Path.Combine(source, DosDesktopRetroPlatform.AppsFile))
                .Select(line => line.Split('|')).Where(fields => fields.Length > 3 && fields[2] == "lvgl").ToList();

            Assert.Equal(Platforms.Source.LvglExamples.Ids.Count, forms.Count);
            Assert.All(forms, fields =>
            {
                Assert.True(fields[0].Length <= 11, fields[0]);
                Assert.True(File.Exists(Path.Combine(source, fields[3], "gui_task.c")), fields[0]);
                Assert.Contains("form_ready", File.ReadAllText(Path.Combine(source, fields[3], "user_events.c")));
            });
        }
        finally
        {
            if (keep is null) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ADesktopBuildRunsTheDesktopScriptForTheProfilesDisplay()
    {
        var root = Directory.CreateTempSubdirectory("cms-desktop-plan-").FullName;
        try
        {
            var plan = SourceBuildPlan.Create(DosDesktopRetroPlatform.PlatformId, DosDesktopRetroPlatform.CgaProfileId, "Desk",
                Path.Combine(root, "project"), root, _ => null);

            Assert.EndsWith("DWM.EXE", plan.ProgramPath);
            Assert.Equal("dos-x86", plan.RunnerPlatformId);
            Assert.False(plan.CanBuild);        // an empty folder has no runtime
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void TheProtectedModeProfileRunsOnA386WithItsExtender()
    {
        var profile = DosDesktopRetroPlatform.Profiles.Single(p => p.Id == DosDesktopRetroPlatform.ProtectedProfileId);
        var config = Platforms.Emulators.DosboxXRunner.CreateConfig(profile, "DWM.EXE");
        Assert.True(new Platforms.Emulators.DosboxXRunner().Supports(profile));
        Assert.Contains("machine = svga_s3", config);
        Assert.Contains("cputype = 386", config);
        Assert.Contains("xms = true", config);

        var output = Directory.CreateTempSubdirectory("cms-desktop-disk-").FullName;
        try
        {
            var program = Path.Combine(output, "DWM.EXE");
            File.WriteAllBytes(program, [1, 2, 3]);
            File.WriteAllBytes(Path.Combine(output, "DOS32A.EXE"), [4, 5]);
            var image = Platforms.Toolchains.ProjectDiskImage.Create(DosDesktopRetroPlatform.PlatformId, program).Data;
            var names = System.Text.Encoding.ASCII.GetString(image, 19 * 512, 14 * 512);
            Assert.Contains("DWM     EXE", names);
            Assert.Contains("DOS32A  EXE", names);
        }
        finally
        {
            Directory.Delete(output, recursive: true);
        }
    }
}
