using System.Diagnostics;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests;

/// <summary>The Nintendo NES platform: templates, build plan, cartridge and EPROM files, art limits, editors and runner.</summary>
public sealed class NesPlatformTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("cms-nes-");

    public void Dispose() => _root.Delete(recursive: true);

    public static TheoryData<string> Games
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (var game in Nes.Games) data.Add(game);
            return data;
        }
    }

    private static MacTargetProfile Profile(string id) => TargetProfileCatalog.Find(id)!;

    private string CreateProject(string template, string profileId = Nes.Ntsc)
    {
        var directory = Path.Combine(_root.FullName, template.Replace('+', '-') + "-" + profileId);
        GameWorkspace.CreateProject(DesignerPlatforms.For(Nes.Id), template, Profile(profileId), Path.Combine(directory, "Hello.cmideproj"));
        return directory;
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

    [Theory]
    [InlineData(Nes.Ntsc)]
    [InlineData(Nes.Pal)]
    public void TheWizardOffersTheTextProgramAndOnlyTheControllerGames(string profileId)
    {
        var catalog = RetroPlatformCatalog.CreateDefault();
        var wizard = new NewProjectWizardModel(catalog);
        wizard.SelectPlatform(Nes.Id);
        wizard.SelectHardware(profileId);

        Assert.NotEmpty(catalog.Get(Nes.Id).GetSoftwareTypes(wizard.Hardware!));
        Assert.True(Nes.Offers(Nes.TextTemplateId));
        Assert.False(Nes.Offers("spreadsheet"));
        Assert.False(Nes.Offers(PortableGameTemplate.HarborId + "+gfx"));
    }

    [Theory]
    [MemberData(nameof(Games))]
    public void AGameProjectHasEditablePalettesAndTheEditorsItIsBuiltFrom(string game)
    {
        var directory = CreateProject(game + "+gfx");
        var source = GameWorkspace.ResolveSourceFolder(directory, "src");

        Assert.True(File.Exists(Path.Combine(directory, source, "retro_gfx_nes.c")));
        Assert.NotNull(GameWorkspace.FindData(directory, source, NesArt.PaletteFile));
        var editors = ClassicGameAssets.CompiledEditors(directory, source);
        Assert.NotNull(editors);
        Assert.Contains(EditorIds.Data, editors);
        // The art reduced at creation stays within the palettes, so saving does not fail.
        ClassicGameAssets.Refresh(directory, source, Nes.Id);
    }

    [Fact]
    public void TheBuildPlanReportsAMissingCompiler()
    {
        var directory = CreateProject(Nes.TextTemplateId);

        var plan = SourceBuildPlan.Create(Nes.Id, Nes.Ntsc, "Hello", directory, directory, _ => null);

        Assert.False(plan.CanBuild);
        Assert.Contains(plan.Missing, item => item.StartsWith("cc65", StringComparison.Ordinal));
        Assert.EndsWith(".nes", plan.ProgramPath);
    }

    /// <summary>A NES 2.0 header for the board the start-up code declares.</summary>
    private static byte[] Image(int prgBanks = 2, int mapper = 1)
    {
        var image = new byte[16 + prgBanks * 16384];
        "NES\u001a"u8.CopyTo(image);
        image[4] = (byte)prgBanks;
        image[6] = (byte)(mapper << 4);
        image[7] = 0x08;
        image[10] = 7;
        image[11] = 7;
        image[16] = 0xA5;
        return image;
    }

    [Fact]
    public void TheEpromExportStripsTheHeaderAndSaysWhatIsNotTried()
    {
        var file = Path.Combine(_root.FullName, "game.nes");
        File.WriteAllBytes(file, Image());
        var output = Path.Combine(_root.FullName, "eprom");

        NesCartridge.WriteEprom(file, output);

        var prg = File.ReadAllBytes(Path.Combine(output, NesCartridge.PrgFile));
        Assert.Equal(32768, prg.Length);
        Assert.Equal(0xA5, prg[0]);
        var manifest = File.ReadAllText(Path.Combine(output, NesCartridge.ManifestFile));
        Assert.Contains("Not tried on physical hardware", manifest, StringComparison.Ordinal);
        Assert.Contains("0x00A5", manifest, StringComparison.Ordinal);
        var header = NesCartridge.Read(File.ReadAllBytes(file));
        Assert.Equal((1, 8192, 8192), (header.Mapper, header.PrgRamBytes, header.ChrRamBytes));
    }

    [Fact]
    public void TheEpromExportRefusesAnotherBoardOrATruncatedImage()
    {
        var file = Path.Combine(_root.FullName, "other.nes");
        File.WriteAllBytes(file, Image(mapper: 4));

        Assert.Throws<InvalidDataException>(() => NesCartridge.WriteEprom(file, _root.FullName));
        Assert.Throws<InvalidDataException>(() => NesCartridge.Read(Image()[..100]));
        Assert.Throws<InvalidDataException>(() => NesCartridge.Read(new byte[16]));
    }

    [Fact]
    public void ATileTakesItsColoursFromOnePalette()
    {
        var data = NesArt.DefaultData("cellar-chase");
        var (_, palettes) = NesArt.Parse(data);
        var tile = new IndexedBitmap(8, 8, 17);
        for (var i = 0; i < 3; i++) tile.Set(i, 0, (byte)palettes[0][i]);
        Assert.Empty(NesArt.Problems(data, "tile", tile));

        tile.Set(3, 0, 4); // purple is in no palette of this game
        Assert.NotEmpty(NesArt.Problems(data, "tile", tile));
        NesArt.Reduce(data, tile);
        Assert.Empty(NesArt.Problems(data, "tile", tile));
        Assert.Contains("nes_game_palette", NesArt.Header(data), StringComparison.Ordinal);

        data.FindTable("palettes")!.Rows.RemoveAt(0);
        Assert.Throws<InvalidDataException>(() => NesArt.Parse(data));
    }

    [Fact]
    public void TheEditorExportIsTwoBitPlanesOfThreeColours()
    {
        var tile = new IndexedBitmap(8, 8, 16);
        tile.Set(0, 0, 2);
        tile.Set(1, 0, 7);
        tile.Set(2, 0, 9);

        var (pattern, colours) = NesSpriteExporters.Tile(tile);

        Assert.Equal(16, pattern.Length);
        Assert.Equal(0xA0, pattern[0]); // values 1 and 3 have the low plane
        Assert.Equal(0x60, pattern[8]); // values 2 and 3 have the high plane
        Assert.Equal([2, 7, 9], colours);
        tile.Set(3, 0, 11);
        Assert.Throws<ArgumentException>(() => NesSpriteExporters.Tile(tile));
        Assert.Contains("x_chr", NesSpriteExporters.TilesC("x", [new IndexedBitmap(16, 16, 16)]), StringComparison.Ordinal);
    }

    [Fact]
    public void MesenRunsTheCartridgeAndHasAnIdeSetting()
    {
        var runner = Assert.IsType<MesenRunner>(EmulatorRunners.For(Profile(Nes.Ntsc)));

        var launch = runner.CreateLaunch("Mesen.exe", new EmulatorRunRequest("p", "a.nes", Profile(Nes.Ntsc)));

        Assert.Equal(["a.nes"], launch.Arguments);
        Assert.Equal("Nintendo NES, Sega", ToolDirectoryCatalog.Find("mesen")!.Group);
    }

    [Fact]
    public void GameProjectsShowTheSpriteAndTileEditorsAndSound()
    {
        var layout = EditorLayouts.Defaults(Nes.Id, ProjectKind.Game, GameProfile.Platform, Nes.Ntsc);

        Assert.True(layout.Sprites && layout.Tiles && layout.Tests);
        Assert.False(layout.Designer || layout.Flow);
        Assert.Equal(PaletteKind.Fixed, PaletteCapabilities.For(Nes.Id).Kind);
        Assert.True(Core.Sound.SoundEditorAvailability.IsVisible(Nes.Id));
        Assert.Equal("nesapu", Assert.Single(Core.Sound.SoundChips.For(Nes.Id)).Id);
    }

    /// <summary>Builds with the installed cc65 and checks the cartridge image; skips when it is not installed.</summary>
    [Theory]
    [MemberData(nameof(Games))]
    public void EveryGameBuildsWithTheRealToolchain(string game) => Build(game + "+gfx", Nes.Ntsc);

    [Theory]
    [InlineData(Nes.Ntsc)]
    [InlineData(Nes.Pal)]
    public void TheTextProgramBuildsWithTheRealToolchain(string profileId) => Build(Nes.TextTemplateId, profileId);

    private void Build(string template, string profileId)
    {
        Func<string, string?> environment = name => Environment.GetEnvironmentVariable(name);
        var directory = CreateProject(template, profileId);
        var source = GameWorkspace.ResolveSourceFolder(directory, "src");
        var plan = SourceBuildPlan.Create(Nes.Id, profileId, "Hello", directory, RepositoryRoot(), environment);
        if (!plan.CanBuild)
        {
            return; // cc65 is not installed on this machine
        }

        Assert.NotEmpty(source);
        Directory.CreateDirectory(Path.Combine(directory, "build"));
        foreach (var file in plan.Files)
        {
            File.WriteAllText(file.Path, file.Content);
        }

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
            foreach (var (key, value) in step.Environment!) start.Environment[key] = value;
            using var process = Process.Start(start)!;
            var errors = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEndAsync();
            Assert.True(process.WaitForExit(TimeSpan.FromMinutes(3)), "The compiler did not finish.");
            Assert.True(process.ExitCode == 0, output.Result + errors.Result);
        }

        foreach (var action in plan.PostSteps ?? [])
        {
            action();
        }

        var cartridge = NesCartridge.Read(File.ReadAllBytes(plan.ProgramPath));
        Assert.Equal((1, 32768, 0), (cartridge.Mapper, cartridge.Prg.Length, cartridge.Chr.Length));
        Assert.Equal(profileId == Nes.Pal, cartridge.Pal);
    }
}
