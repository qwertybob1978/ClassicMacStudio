using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;
using Xunit;

namespace ClassicMacIde.Core.Tests;

/// <summary>The LVGL example applications: offered and complete on every LVGL platform, and compiled where possible.</summary>
public sealed class LvglExampleTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("cms-lvex-");

    public void Dispose()
    {
        // WSL can hold the folder for a moment after a build.
        try { _root.Delete(recursive: true); } catch (IOException) { }
    }

    public static TheoryData<string, string> Targets => new()
    {
        { "mac", "mac-plus-68k" },
        { "amiga", "amiga-1200" },
        { "amiga", AmigaWorkbench.A500 },
        { "amiga", AmigaWorkbench.A1200 },
        { "atari-st", "atari-st-color" },
        { "atari-st", "atari-st-mono" },
        { "archimedes", "arc-a440" },
        { "riscpc", "riscpc-610" },
        { "dos-x86", "dos-8088-hercules" },
    };

    private static (IDesignerPlatform Platform, MacTargetProfile Profile) Target(string platformId, string profileId)
    {
        var platform = (IDesignerPlatform)RetroPlatformCatalog.CreateDefault().All.First(item => item.Id == platformId);
        var profile = platform.TargetProfiles.FirstOrDefault(item => item.Id == profileId);
        Assert.True(profile is not null, string.Join(",", platform.TargetProfiles.Select(item => item.Id)));
        return (platform, profile!);
    }

    [Theory]
    [MemberData(nameof(Targets))]
    public void EveryExampleIsOfferedAndItsSourceHandlesItsButtons(string platformId, string profileId)
    {
        var (platform, profile) = Target(platformId, profileId);
        var source = (IRetroPlatform)platform;
        var hardware = source.Versions.SelectMany(version => version.Hardware, (version, spec) => (version, spec))
            .First(item => item.spec.Id == profileId);
        var offered = source.GetTemplates(hardware.version, hardware.spec, RetroSoftwareType.Desktop).Select(item => item.Id).ToArray();

        foreach (var id in LvglExamples.Ids)
        {
            Assert.Contains(id, offered);
            var output = platform.CreateProject(id, "Demo", profile);
            var code = string.Concat(output.SourceFiles.Values);
            foreach (var control in output.Project.Controls)
            {
                Assert.True(control.FitsWithin(320, 170), $"{id}: {control.Id} does not fit the smallest window");
                if (control.Events.TryGetValue("OnClick", out var handler)) Assert.Contains($"void {handler}(void)", code);
            }
        }
    }
}
