using System.Diagnostics;
using System.Text;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests;

public sealed class MegaDrivePlatformTests
{
    private static IDesignerPlatform Platform => DesignerPlatforms.For(MegaDrive.Id);

    private static MacTargetProfile Profile(string id) => Platform.TargetProfiles.Single(profile => profile.Id == id);

    public static TheoryData<string> Games()
    {
        var data = new TheoryData<string> { MegaDrive.TextTemplateId, MegaDriveSgdk.TemplateId };
        foreach (var game in MegaDrive.Games) data.Add(game + "+gfx");
        return data;
    }

    private static string CreateProject(MegaDriveTempDirectory temp, string templateId, string profileId)
    {
        GameWorkspace.CreateProject(Platform, templateId, Profile(profileId), Path.Combine(temp.Path, "Demo.cmideproj"));
        return temp.Path;
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx")))
        {
            directory = directory.Parent;
        }

        return directory!.FullName;
    }

    [Fact]
    public void ProfilesAndRunner()
    {
        Assert.Equal([MegaDrive.Ntsc, MegaDrive.Pal], Platform.TargetProfiles.Select(profile => profile.Id));
        Assert.IsType<BlastEmRunner>(EmulatorRunners.For(Profile(MegaDrive.Pal)));
        var launch = new BlastEmRunner().CreateLaunch("blastem.exe",
            new EmulatorRunRequest(".", "game.bin", Profile(MegaDrive.Pal)));
        Assert.Equal(["game.bin", "640", "480", "-r", "E"], launch.Arguments);
    }

    [Fact]
    public void SgdkProgramAssetsBecomeResourcesAndHeader()
    {
        using var temp = new MegaDriveTempDirectory();
        var directory = CreateProject(temp, MegaDriveSgdk.TemplateId, MegaDrive.Ntsc);

        var png = File.ReadAllBytes(Path.Combine(directory, "res", "hero.png"));
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], png[..4]);
        Assert.Equal((32, 16), ((int)png[19], (int)png[23])); // two 16 x 16 frames side by side
        Assert.Contains("SPRITE hero", File.ReadAllText(Path.Combine(directory, "res", "resources.res")));
        Assert.Contains("tune_song", File.ReadAllText(Path.Combine(directory, "src", "tune.h")));
    }

    [Fact]
    public void RomHeaderAndChecksum()
    {
        var image = new byte[0x204];
        Encoding.ASCII.GetBytes("SEGA").CopyTo(image, 0x100);
        image[0x200] = 0x12;
        image[0x201] = 0x34;
        image[0x203] = 0x01;

        var rom = MegaDriveRom.Finish(image, "My Game!", pal: true);

        Assert.Equal(128 * 1024, rom.Length);
        Assert.Equal("MY GAME ", Encoding.ASCII.GetString(rom, 0x150, 8));
        Assert.Equal(0x1235, (rom[0x18E] << 8) | rom[0x18F]);
        Assert.Equal(0x01FFFF, (rom[0x1A5] << 16) | (rom[0x1A6] << 8) | rom[0x1A7]);
        Assert.Equal((byte)'E', rom[0x1F0]);
        Assert.Throws<InvalidDataException>(() => MegaDriveRom.Finish(new byte[0x200], "x", false));
    }

    [Fact]
    public void PaletteHeaderUsesColourRamOrder()
    {
        var data = MegaDrivePalette.DefaultData();
        Assert.Contains("0x000, 0xEEE, 0x22C", MegaDrivePalette.Header(data));
        data.FindTable("colours")!.Rows[1][1] = "8";
        Assert.Throws<InvalidDataException>(() => MegaDrivePalette.Header(data));
    }

    /// <summary>Every template makes a project and, where SGDK is installed, builds into a cartridge image.</summary>
    [Theory]
    [MemberData(nameof(Games))]
    public void TemplateBuilds(string templateId)
    {
        using var temp = new MegaDriveTempDirectory();
        var directory = CreateProject(temp, templateId, MegaDrive.Ntsc);
        var source = Path.Combine(directory, GameWorkspace.ResolveSourceFolder(directory, "src"));
        // Only the SGDK program uses SGDK's library; everything else keeps the own runtime and builds without Java.
        var sgdk = templateId == MegaDriveSgdk.TemplateId;
        Assert.Equal(sgdk, MegaDriveSgdk.IsProject(directory, "src"));
        Assert.Equal(!sgdk, File.Exists(Path.Combine(source, MegaDrive.Backend)));

        var plan = SourceBuildPlan.Create(MegaDrive.Id, MegaDrive.Ntsc, "Demo", directory, RepositoryRoot(), Environment.GetEnvironmentVariable);
        if (!plan.CanBuild) return; // SGDK is not installed here
        Assert.Equal(sgdk, plan.Steps.Any(step => step.Arguments.Any(argument => argument.EndsWith("libmd.a", StringComparison.Ordinal))));
        if (!sgdk) Assert.DoesNotContain(plan.Steps, step => step.FileName.EndsWith("java.exe", StringComparison.OrdinalIgnoreCase));
        Build(plan, directory);
        Assert.Equal("SEGA MEGA DRIVE ", Encoding.ASCII.GetString(File.ReadAllBytes(plan.ProgramPath), 0x100, 16));
    }

    private static void Build(SourceBuildPlan plan, string directory)
    {
        Directory.CreateDirectory(Path.Combine(directory, "build"));
        foreach (var file in plan.Files) File.WriteAllText(file.Path, file.Content);
        foreach (var step in plan.Steps)
        {
            var start = new ProcessStartInfo(step.FileName)
            {
                WorkingDirectory = step.WorkingDirectory,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                CreateNoWindow = true,
            };
            foreach (var argument in step.Arguments) start.ArgumentList.Add(argument);
            foreach (var (name, value) in step.Environment ?? new Dictionary<string, string>()) start.Environment[name] = value;
            using var process = Process.Start(start)!;
            var errors = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEndAsync();
            Assert.True(process.WaitForExit(TimeSpan.FromMinutes(3)), "The compiler did not finish.");
            Assert.True(process.ExitCode == 0, output.Result + errors.Result);
        }

        foreach (var action in plan.PostSteps ?? []) action();
    }
}

sealed class MegaDriveTempDirectory : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("cms-md").FullName;

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
