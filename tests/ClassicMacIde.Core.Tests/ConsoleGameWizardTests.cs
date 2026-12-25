using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Tests;

/// <summary>
/// The New Project wizard offers every game a console carries. The platforms whose own template list holds only the
/// text program (NES, Master System, Game Gear, Lynx) once offered no Game type at all; building each game is covered
/// by the platform tests.
/// </summary>
public sealed class ConsoleGameWizardTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("cms-console-");

    public void Dispose() => _root.Delete(recursive: true);

    private static IReadOnlyList<string> Games(string platform) => platform switch
    {
        Nes.Id => Nes.Games,
        Lynx.Id => Lynx.Games,
        MegaDrive.Id => MegaDrive.Games,
        _ => Sega.Games(platform),
    };

    public static TheoryData<string, string> Consoles => new()
    {
        { Nes.Id, Nes.Ntsc }, { Nes.Id, Nes.Pal },
        { Sega.SmsId, Sega.SmsNtsc }, { Sega.SmsId, Sega.SmsPal },
        { Sega.GameGearId, Sega.GameGearProfile },
        { Lynx.Id, Lynx.Console },
        { MegaDrive.Id, MegaDrive.Ntsc }, { MegaDrive.Id, MegaDrive.Pal },
    };

    [Theory]
    [MemberData(nameof(Consoles))]
    public void TheWizardOffersEveryGameTheConsoleCarriesAndCreatesIt(string platform, string hardware)
    {
        var wizard = new NewProjectWizardModel(RetroPlatformCatalog.CreateDefault());
        wizard.SelectPlatform(platform);
        if (wizard.Hardware?.Id != hardware)
        {
            wizard.SelectHardware(hardware);
        }

        Assert.Contains(RetroSoftwareType.Game, wizard.SoftwareTypeOptions);
        wizard.SelectSoftwareType(RetroSoftwareType.Game);
        var offered = wizard.TemplateOptions.Select(template => template.Id)
            .Where(id => id != MegaDriveSgdk.TemplateId).Order().ToArray();
        Assert.Equal(Games(platform).Select(game => game + "+gfx").Order(), offered);

        var designer = DesignerPlatforms.For(platform);
        foreach (var template in offered)
        {
            var directory = Path.Combine(_root.FullName, template.Replace('+', '-'));
            GameWorkspace.CreateProject(designer, template, TargetProfileCatalog.Find(hardware)!, Path.Combine(directory, "Hello.cmideproj"));
            var source = GameWorkspace.ResolveSourceFolder(directory, "src");
            Assert.True(File.Exists(Path.Combine(directory, source, "main.c")) ||
                Directory.EnumerateFiles(Path.Combine(directory, source), "*_main.c").Any(), template);
        }
    }
}
