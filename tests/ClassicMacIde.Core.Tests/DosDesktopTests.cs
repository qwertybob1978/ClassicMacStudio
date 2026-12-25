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
            [DosDesktopRetroPlatform.DesktopTemplateId, DosDesktopRetroPlatform.SuiteTemplateId],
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
                Assert.True(File.Exists(Path.Combine(source, fields[3], "main.c")), fields[0]);
            }

            Assert.True(File.Exists(Path.Combine(source, "apps", "depot", "depot_data.h")));
            Assert.Equal(["words", "sheet"], programs.Where(fields => fields[2] == "desk").Select(fields => fields[0]));
            Assert.True(File.Exists(Path.Combine(source, "apps", "words", "wp_core.c")));
            Assert.True(File.Exists(Path.Combine(source, "apps", "sheet", "desk.h")));
            Assert.Equal(ProjectKind.Application, EditorLayouts.KindOf(directory, "src", DosDesktopRetroPlatform.PlatformId));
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
}
