using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Tests;

/// <summary>The Exidy Sorcerer: the character set editor, the games' files, the quickload file and the MAME launch.</summary>
public sealed class SorcererTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("cms-sorcerer-");

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public void TheCharacterSetEditorIsShownForGamesAndForTheStarterProgram()
    {
        Assert.Contains(EditorIds.Charset, EditorLayouts.Capabilities("sorcerer").Ids);
        Assert.DoesNotContain(EditorIds.Sprites, EditorLayouts.Capabilities("sorcerer").Ids);
        Assert.DoesNotContain(EditorIds.Sound, EditorLayouts.Capabilities("sorcerer").Ids);
        Assert.Contains(EditorIds.Charset, EditorLayouts.Defaults("sorcerer", ProjectKind.Game, GameProfile.Puzzle).Ids);
        Assert.Contains(EditorIds.Charset, EditorLayouts.Defaults("sorcerer", ProjectKind.SourceApplication, null).Ids);
        Assert.DoesNotContain(EditorIds.Charset, EditorLayouts.Capabilities("cpc").Ids);
    }

    [Fact]
    public void TheCharacterSetCoversTheProgrammableCodes()
    {
        var document = CharsetDocument.ForPlatform("sorcerer");
        Assert.Equal((192, 64), (document.First, document.Count));
        Assert.Empty(document.Validate());
    }

    [Theory]
    [InlineData("text-screen")]
    [InlineData("depot-shift")]
    public void EditingTheCharacterSetChangesTheHeaderTheBuildCompiles(string template)
    {
        var platform = DesignerPlatforms.For("sorcerer");
        var path = Path.Combine(_root.FullName, template, "Probe.cmideproj");
        GameWorkspace.CreateProject(platform, template, TargetProfileCatalog.Find("sorcerer-48k")!, path);
        var directory = Path.GetDirectoryName(path)!;
        var charset = GameWorkspace.FindData(directory, "src", "sorcerer_glyphs.cmchars");
        Assert.NotNull(charset);
        var document = CharsetDocument.Load(charset);
        document.Name = "tiles"; // the editor's "Sample set" names its set so
        document.SetGlyph(6, [0xA5, 0xA5, 0xA5, 0xA5, 0xA5, 0xA5, 0xA5, 0xA5]);
        document.Save(charset);

        var written = platform.WriteGeneratedSources(ClassicMacProjectSerializer.Load(path, platform.CreateWidgetRegistry()), directory);

        Assert.Contains("sorcerer_glyphs.h", written);
        var header = File.ReadAllText(Path.Combine(directory, "src", "sorcerer_glyphs.h"));
        Assert.Contains("0xA5", header, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("sorc_glyphs", header, StringComparison.Ordinal);
    }

    [Fact]
    public void TheQuickloadFileCarriesTheLoadAndStartAddresses()
    {
        var file = RetroMachines.SorcererQuickload("demo", [1, 2, 3]);
        var name = Array.IndexOf(file, (byte)0x1A);
        Assert.Equal(7 + 4, name);
        // start to run, first address, last address (inclusive), then the program
        Assert.Equal(new byte[] { 0x00, 0x01, 0x00, 0x01, 0x02, 0x01, 1, 2, 3 }, file[(name + 1)..]);
    }

    [Fact]
    public void TheSizeCheckUsesTheMemoryOfTheProfile()
    {
        var map = Path.Combine(_root.FullName, "a.map");
        File.WriteAllText(map, "__BSS_END_tail = $9000 ; const, public\n");
        RetroMachines.CheckSorcererSize(map, "sorcerer-48k");
        Assert.Throws<InvalidDataException>(() => RetroMachines.CheckSorcererSize(map, "sorcerer-32k"));
    }

    [Fact]
    public void TheEmulatorIsMameInItsOwnFolderWithTheQuickloadFile()
    {
        var profile = TargetProfileCatalog.Find("sorcerer-32k")!;
        var executable = Path.Combine(_root.FullName, "mame.exe");
        var launch = EmulatorRunners.For(profile).CreateLaunch(executable, new EmulatorRunRequest("p", "demo-quick.bin", profile));
        Assert.Equal(_root.FullName, launch.WorkingDirectory);
        Assert.Equal(["sorcerer", "-ramsize", "32K", "-window", "-nomaximize", "-resolution", "640x480", "-skip_gameinfo", "-quik", "demo-quick.bin"], launch.Arguments);
    }

    [Fact]
    public void GamesUseTheSorcererBackendAndNoGraphicsOrSoundEdition()
    {
        var platform = DesignerPlatforms.For("sorcerer");
        var profile = TargetProfileCatalog.Find("sorcerer-48k")!;
        var files = platform.CreateProject("depot-shift", "Probe", profile).SourceFiles;
        Assert.Contains("retro_game_sorcerer.c", files.Keys);
        Assert.Contains("sorcerer_glyphs.cmchars", files.Keys);
        Assert.DoesNotContain("retro_text_cells.h", files.Keys);
        var version = RetroPlatformCatalog.CreateDefault().Get("sorcerer").Versions[0];
        var games = platform.GetTemplates(version, version.Hardware[0], RetroSoftwareType.Game);
        Assert.DoesNotContain(games, template => template.Id.EndsWith("+gfx", StringComparison.Ordinal));
    }
}
