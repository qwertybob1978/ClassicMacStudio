using System.Diagnostics;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests;

/// <summary>The Atari Lynx platform: templates, build plan, cartridge files, palette, editors and runner.</summary>
public sealed class LynxPlatformTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("cms-lynx-");

    public void Dispose() => _root.Delete(recursive: true);

    public static TheoryData<string> Games
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (var game in Lynx.Games) data.Add(game);
            return data;
        }
    }

    private static MacTargetProfile Profile(string id) => TargetProfileCatalog.Find(id)!;

    private string CreateProject(string template)
    {
        var directory = Path.Combine(_root.FullName, template.Replace('+', '-'));
        GameWorkspace.CreateProject(DesignerPlatforms.For(Lynx.Id), template, Profile(Lynx.Console), Path.Combine(directory, "Hello.cmideproj"));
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

    [Fact]
    public void TheWizardOffersTheTextProgramAndOnlyTheGamesTheConsoleCarries()
    {
        var catalog = RetroPlatformCatalog.CreateDefault();
        var wizard = new NewProjectWizardModel(catalog);
        wizard.SelectPlatform(Lynx.Id);
        wizard.SelectHardware(Lynx.Console);

        Assert.NotEmpty(catalog.Get(Lynx.Id).GetSoftwareTypes(wizard.Hardware!));
        Assert.True(Lynx.Offers(Lynx.TextTemplateId));
        Assert.False(Lynx.Offers("spreadsheet"));
        Assert.False(Lynx.Offers(PortableGameTemplate.HarborId + "+gfx"));
    }

    [Theory]
    [MemberData(nameof(Games))]
    public void AGameProjectHasAnEditablePaletteTheBuildHeaderIsMadeFrom(string game)
    {
        var directory = CreateProject(game + "+gfx");
        var source = GameWorkspace.ResolveSourceFolder(directory, "src");

        Assert.True(File.Exists(Path.Combine(directory, source, "retro_gfx_lynx.c")));
        Assert.True(File.Exists(Path.Combine(directory, source, "lynx_view.h")));
        var palette = GameWorkspace.FindData(directory, source, LynxArt.PaletteFile);
        Assert.NotNull(palette);
        var editors = ClassicGameAssets.CompiledEditors(directory, source);
        Assert.NotNull(editors);
        Assert.Contains(EditorIds.Palette, editors);

        var document = PaletteDocument.FromJson(File.ReadAllText(palette));
        File.WriteAllText(palette, new PaletteDocument(document.PlatformId, document.ModeId,
            [new ClassicMacRgbColor(255, 0, 0), .. document.Colors.Skip(1)]).ToJson());
        ClassicGameAssets.Refresh(directory, source, Lynx.Id);
        // Black became red: green 0, then blue and red in one byte.
        var header = File.ReadAllText(Path.Combine(directory, source, LynxArt.HeaderFile));
        Assert.Contains("lynx_game_bluered[16] = {0x0F,", header, StringComparison.Ordinal);
    }

    [Fact]
    public void TheBuildPlanReportsAMissingCompiler()
    {
        var directory = CreateProject(Lynx.TextTemplateId);

        var plan = SourceBuildPlan.Create(Lynx.Id, Lynx.Console, "Hello", directory, directory, _ => null);

        Assert.False(plan.CanBuild);
        Assert.Contains(plan.Missing, item => item.StartsWith("cc65", StringComparison.Ordinal));
        Assert.EndsWith(".lnx", plan.ProgramPath);
    }

    [Fact]
    public void TheCartridgeRomHasNoHeaderAndIsPaddedToTheBoard()
    {
        var image = new byte[LynxCartridge.HeaderSize + 100];
        "LYNX"u8.CopyTo(image);
        image[5] = 4; // 1024-byte blocks
        image[LynxCartridge.HeaderSize] = 0xA5;

        var rom = LynxCartridge.Rom(image);

        Assert.Equal(256 * 1024, rom.Length);
        Assert.Equal((0xA5, 0xFF), (rom[0], rom[^1]));
        var file = Path.Combine(_root.FullName, "game.lnx");
        File.WriteAllBytes(file, image);
        var written = LynxCartridge.WriteRom(file, Path.Combine(_root.FullName, "eprom"));
        Assert.EndsWith("game.lyx", written);
        Assert.Equal(rom.Length, new FileInfo(written).Length);
        Assert.Throws<InvalidDataException>(() => LynxCartridge.Rom(new byte[200]));
        Assert.Throws<InvalidDataException>(() => LynxCartridge.Rom(image[..20]));
    }

    [Fact]
    public void TheEditorExportIsLiteralSuzyDataWithThePensOfTheGames()
    {
        var sprite = new IndexedBitmap(8, 2, 16);
        sprite.Set(0, 0, 1);
        sprite.Set(1, 0, 4); // purple shares pink's pen
        sprite.Set(7, 1, 15);

        var data = LynxSpriteExporters.Data(sprite);

        Assert.Equal([6, 0x1A, 0, 0, 0, 0, 6, 0, 0, 0, 0x0F, 0, 0], data);
        Assert.Contains("X_BYTES 13", LynxSpriteExporters.SpritesC("x", [sprite]), StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => LynxSpriteExporters.Data(new IndexedBitmap(7, 1, 16)));
        Assert.Throws<ArgumentException>(() => LynxSpriteExporters.SpritesC("x", [sprite, new IndexedBitmap(16, 16, 16)]));
    }

    [Fact]
    public void RetroArchRunsTheCartridgeWithTheHandyCoreAndHasAnIdeSetting()
    {
        var runner = Assert.IsType<RetroArchRunner>(EmulatorRunners.For(Profile(Lynx.Console)));
        var program = Path.Combine(_root.FullName, "retroarch.exe");
        File.WriteAllText(program, "");
        Assert.Null(runner.Locate(_root.FullName, name => name == "RETROARCH" ? program : null)); // no core yet
        Directory.CreateDirectory(Path.Combine(_root.FullName, "cores"));
        File.WriteAllText(RetroArchRunner.CorePath(program), "");
        Assert.Equal(program, runner.Locate(_root.FullName, name => name == "RETROARCH" ? program : null));

        var launch = runner.CreateLaunch(program, new EmulatorRunRequest("p", "a.lnx", Profile(Lynx.Console)));

        Assert.Equal(["-L", RetroArchRunner.CorePath(program), "a.lnx"], launch.Arguments);
        Assert.Equal("Atari Lynx", ToolDirectoryCatalog.Find("retroarch")!.Group);
    }

    [Fact]
    public void GameProjectsShowTheSpriteTileAndPaletteEditorsAndSound()
    {
        var layout = EditorLayouts.Defaults(Lynx.Id, ProjectKind.Game, GameProfile.Platform, Lynx.Console);

        Assert.True(layout.Sprites && layout.Tiles && layout.Tests);
        Assert.False(layout.Designer || layout.Flow);
        Assert.Equal(PaletteKind.CustomClut, PaletteCapabilities.For(Lynx.Id).Kind);
        Assert.True(Core.Sound.SoundEditorAvailability.IsVisible(Lynx.Id));
        Assert.Equal("mikey", Assert.Single(Core.Sound.SoundChips.For(Lynx.Id)).Id);
    }

    /// <summary>Builds with the installed cc65 and checks the cartridge image; skips when it is not installed.</summary>
    [Theory]
    [MemberData(nameof(Games))]
    public void EveryGameBuildsWithTheRealToolchain(string game) => Build(game + "+gfx");

    [Fact]
    public void TheTextProgramBuildsWithTheRealToolchain() => Build(Lynx.TextTemplateId);

    private void Build(string template)
    {
        Func<string, string?> environment = name => Environment.GetEnvironmentVariable(name);
        var directory = CreateProject(template);
        var source = GameWorkspace.ResolveSourceFolder(directory, "src");
        var plan = SourceBuildPlan.Create(Lynx.Id, Lynx.Console, "Hello", directory, RepositoryRoot(), environment);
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

        var image = File.ReadAllBytes(plan.ProgramPath);
        Assert.Equal(1024, LynxCartridge.BlockSize(image));
        Assert.True(File.Exists(Path.Combine(directory, "build", "eprom", "hello.lyx")));
    }
}
