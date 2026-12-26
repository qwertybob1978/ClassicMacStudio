using System.Text;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests;

public sealed class AmigaPanelsTests
{
    private static string Repository()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx"))) directory = directory.Parent;
        return directory!.FullName;
    }

    [Theory]
    [InlineData(AmigaPanelsPlatform.A500ProfileId)]
    [InlineData(AmigaPanelsPlatform.A1200ProfileId)]
    public void WinUaeBootsTheFloppyOfTheBuild(string profileId)
    {
        var profile = AmigaPanelsPlatform.Profiles.Single(item => item.Id == profileId);
        var runner = Assert.IsType<WinUaeRunner>(EmulatorRunners.For(profile));
        var folder = Directory.CreateTempSubdirectory("cms-panels-").FullName;
        try
        {
            var floppy = Path.Combine(folder, "build", "panels.adf");
            runner.CreateLaunch("winuae.exe", new EmulatorRunRequest(folder, floppy, profile));
            var config = File.ReadAllText(Path.Combine(folder, "build", "winuae-run.uae"));
            Assert.Contains($"floppy0={floppy}", config);
            Assert.DoesNotContain("filesystem2=", config);
            var machine = Platforms.Source.AmigaGraphics.MachineForProfile(profileId);
            Assert.Contains(machine.KickstartFile, config);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void AProjectHoldsItsSettingsAndTheFloppyCarriesThem()
    {
        var platform = Assert.IsType<AmigaPanelsPlatform>(DesignerPlatforms.For(AmigaPanelsPlatform.PlatformId));
        var created = platform.CreateProject(AmigaPanelsPlatform.DesktopTemplateId, "Panels", AmigaPanelsPlatform.Profiles[0]);
        Assert.Equal(AmigaPanelsPlatform.DefaultSettings, created.SourceFiles[AmigaPanelsPlatform.SettingsFile]);

        var folder = Directory.CreateTempSubdirectory("cms-panels-").FullName;
        try
        {
            var settings = Path.Combine(folder, AmigaPanelsPlatform.SettingsFile);
            Directory.CreateDirectory(Path.GetDirectoryName(settings)!);
            File.WriteAllText(settings, "clock12=1\r\nvideo=lace\r\n");
            var disk = AmigaPanelsPlatform.CreateFloppy([1, 2, 3, 4], folder);
            Assert.Equal(901_120, disk.Length);
            var text = Encoding.Latin1.GetString(disk);
            Assert.Contains("clock12=1\nvideo=lace\n", text);
            Assert.Contains("SYS:Panels\n", text);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void TheCompilerBuildsAFloppyThatFits()
    {
        if (AmigaGccToolchain.Locate() is null) return;
        var keep = Environment.GetEnvironmentVariable("CMS_AMIGA_PANELS_OUT");       // to boot the result by hand
        var folder = keep ?? Directory.CreateTempSubdirectory("cms-panels-").FullName;
        try
        {
            var plan = SourceBuildPlan.Create(AmigaPanelsPlatform.PlatformId, AmigaPanelsPlatform.A500ProfileId, "Panels",
                folder, Repository());
            Assert.Empty(plan.Missing);
            Directory.CreateDirectory(Path.Combine(folder, "build"));
            foreach (var step in plan.Steps)
            {
                var start = new System.Diagnostics.ProcessStartInfo(step.FileName) { WorkingDirectory = step.WorkingDirectory, CreateNoWindow = true };
                foreach (var argument in step.Arguments) start.ArgumentList.Add(argument);
                using var process = System.Diagnostics.Process.Start(start)!;
                process.WaitForExit();
                Assert.Equal(0, process.ExitCode);
            }

            foreach (var action in plan.PostSteps ?? []) action();
            Assert.Equal(901_120, new FileInfo(plan.ProgramPath).Length);
        }
        finally
        {
            if (keep is null) Directory.Delete(folder, recursive: true);
        }
    }
}
