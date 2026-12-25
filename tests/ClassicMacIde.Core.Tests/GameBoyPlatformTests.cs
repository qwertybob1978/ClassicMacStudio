using System.Diagnostics;
using System.Text.Json;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests;

/// <summary>The Game Boy platform: templates, art limits, build plan, cartridge export, emulator launch and editors.</summary>
public sealed class GameBoyPlatformTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("cms-gb-");

    public void Dispose() => _root.Delete(recursive: true);

    private static readonly string[] Games =
        ["depot-shift+gfx", "cellar-chase+gfx", "ember-ledges+gfx", "flip-fields+gfx", "twentyone-table+gfx", "lucky-reels+gfx"];

    public static TheoryData<string, string> Builds
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var profile in new[] { "gb", "gbc" })
            foreach (var template in Games.Prepend("text-screen"))
                data.Add(profile, template);
            return data;
        }
    }

    private static MacTargetProfile Profile(string id) => TargetProfileCatalog.Find(id)!;

    private string CreateProject(string profileId, string template) =>
        GameWorkspace.CreateProject(DesignerPlatforms.For("gameboy"), template, Profile(profileId), Path.Combine(_root.FullName, "My Game.cmideproj"));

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
    public void TheWizardOffersOnlyTheGameBoyGamesAndATextProgram()
    {
        var platform = DesignerPlatforms.For("gameboy");
        var version = platform.Versions[0];
        var hardware = version.Hardware[0];

        Assert.Equal(Games.Order(), platform.GetTemplates(version, hardware, RetroSoftwareType.Game).Select(t => t.Id).Order());
        Assert.Equal(["text-screen"], platform.GetTemplates(version, hardware, RetroSoftwareType.Desktop).Select(t => t.Id));
        Assert.Equal("gameboy", Profile("gb").PlatformId);
        Assert.Equal(["gb", "gbc"], version.Hardware.Select(item => item.Id));
        Assert.Equal(DisplayColorMode.Color, Profile("gbc").ColorMode);
    }

    [Fact]
    public void AGameProjectKeepsItsContentInAssetsAndGeneratesTheHeaders()
    {
        CreateProject("gb", "depot-shift+gfx");

        foreach (var asset in new[] { "assets/sprites/depot.cmsprites", "assets/data/depot.cmdata", "assets/sound/depot.cmsound" })
            Assert.True(File.Exists(Path.Combine(_root.FullName, asset)), asset);
        foreach (var header in new[] { "gb_art.h", "gb_art.c", "depot_data.h", "game_sound.h", "main.c", "retro_gb.c" })
            Assert.True(File.Exists(Path.Combine(_root.FullName, "src", header)), header);
        Assert.Contains("#pragma bank 255", File.ReadAllText(Path.Combine(_root.FullName, "src", "gb_art.c")));
    }

    [Fact]
    public void AnEditedSpriteRewritesTheArtOnTheNextSave()
    {
        var project = CreateProject("gb", "depot-shift+gfx");
        var path = Path.Combine(_root.FullName, "assets", "sprites", "depot.cmsprites");
        var set = SpriteDataset.FromJson(File.ReadAllText(path));
        var art = Path.Combine(_root.FullName, "src", "gb_art.c");
        var before = File.ReadAllText(art);
        set.Sprites[0].Frames[0].Set(0, 0, 3);
        File.WriteAllText(path, set.ToJson());

        var written = DesignerPlatforms.For("gameboy").WriteGeneratedSources(ClassicMacProjectSerializer.Load(project, DesignerPlatforms.For("gameboy").CreateWidgetRegistry()), _root.FullName);

        Assert.Contains("gb_art.c", written);
        Assert.NotEqual(before, File.ReadAllText(art));
    }

    [Theory]
    [InlineData("depot-shift+gfx", "sprites,data,sound")]
    [InlineData("cellar-chase+gfx", "sprites,level,sound")]
    [InlineData("flip-fields+gfx", "sprites,rules,sound")]
    [InlineData("lucky-reels+gfx", "sprites,data,sound")]
    public void AGameShowsTheEditorsWhoseDocumentsItCompiles(string template, string editors)
    {
        CreateProject("gb", template);

        var profile = GameProfile.Detect(_root.FullName, "src")!;
        var layout = EditorLayouts.Defaults("gameboy", ProjectKind.Game, profile, "gb");

        Assert.Equal(editors.Split(',').Order(), layout.Ids.Select(id => id.ToLowerInvariant()).Order());
        Assert.False(layout.Designer || layout.Palette || layout.Tests);
    }

    [Fact]
    public void TilesAreTwoBitPlanesWithTheLeftmostPixelInBitSeven()
    {
        var pixels = new int[64];
        pixels[0] = 1;
        pixels[7] = 2;
        pixels[8] = 3;

        var data = GameBoyArtExporter.Encode(pixels);

        Assert.Equal([0x80, 0x01, 0x80, 0x80], data[..4]);
    }

    [Fact]
    public void TheArtExporterEnforcesTheHardwareLimits()
    {
        var set = new SpriteDataset();
        for (var i = 0; i < 6; i++) set.Palette.Add(new ClassicMacRgbColor((byte)(i * 40), (byte)(i * 40), (byte)(i * 40)));
        var sprite = new DatasetSprite("floor", 8, 8, "indexed", 6);
        var frame = new IndexedBitmap(8, 8, 6);
        for (var i = 0; i < 5; i++) frame.Set(i, 0, (byte)i);
        sprite.Frames.Add(frame);
        set.Sprites.Add(sprite);

        var error = Assert.Throws<InvalidDataException>(() => GameBoyArtExporter.Convert(set));

        Assert.Contains("floor", error.Message);
        var wrong = new SpriteDataset();
        var odd = new DatasetSprite("odd", 12, 8, "indexed", 4);
        odd.Frames.Add(new IndexedBitmap(12, 8, 4));
        wrong.Sprites.Add(odd);
        Assert.Throws<InvalidDataException>(() => GameBoyArtExporter.Convert(wrong));
    }

    private static byte[] Rom(int length, byte type)
    {
        var rom = new byte[length];
        "TEST"u8.CopyTo(rom.AsSpan(0x134));
        rom[0x147] = type;
        rom[0x148] = (byte)(int)Math.Log2(length / 0x8000);
        byte header = 0;
        for (var i = 0x134; i <= 0x14C; i++) header = (byte)(header - rom[i] - 1);
        rom[0x14D] = header;
        return rom;
    }

    [Theory]
    [InlineData(32768, 0x00, "rom-only-32k", "27C256", 32768)]
    [InlineData(65536, 0x1B, "mbc5-ram-battery", "27C010", 131072)]
    [InlineData(262144, 0x19, "mbc5-ram-battery", "27C020", 262144)]
    public void TheCartridgeExportPadsOneImagePerChipAndDescribesIt(int length, int type, string board, string chip, int size)
    {
        var path = Path.Combine(_root.FullName, "game.gb");
        File.WriteAllBytes(path, Rom(length, (byte)type));

        var files = GameBoyCartridge.ExportEprom(path, Path.Combine(_root.FullName, "eprom"));

        var image = File.ReadAllBytes(files[0]);
        Assert.Equal(size, image.Length);
        Assert.All(image.Skip(length), value => Assert.Equal(0xFF, value));
        using var manifest = JsonDocument.Parse(File.ReadAllText(files[1]));
        Assert.Equal(board, manifest.RootElement.GetProperty("boardProfile").GetString());
        Assert.Equal(chip, manifest.RootElement.GetProperty("chips")[0].GetProperty("device").GetString());
        Assert.Contains(chip, File.ReadAllText(files[2]));
    }

    [Fact]
    public void ADamagedOrUnknownCartridgeIsNotExported()
    {
        var path = Path.Combine(_root.FullName, "game.gb");
        var rom = Rom(32768, 0);
        rom[0x14D] ^= 1;
        File.WriteAllBytes(path, rom);

        Assert.Throws<InvalidDataException>(() => GameBoyCartridge.ExportEprom(path, _root.FullName));
        Assert.Throws<InvalidDataException>(() => GameBoyCartridge.BoardFor(GameBoyCartridge.ReadHeader(Rom(32768, 3)), 32768));
    }

    [Fact]
    public void TheBuildPlanReportsAMissingCompilerAndClearsTheForeignIncludePath()
    {
        CreateProject("gb", "depot-shift+gfx");
        var plan = SourceBuildPlan.Create("gameboy", "gb", "My Game", _root.FullName, _root.FullName, _ => null);

        Assert.False(plan.CanBuild);
        Assert.Contains(plan.Missing, item => item.StartsWith("GBDK", StringComparison.Ordinal));
        Assert.EndsWith("mygame.gb", plan.ProgramPath);

        var command = new GbdkToolchain("lcc.exe").CreateBuild(["main.c"], "a.gb", ".", "MYGAME", color: false, banked: true, game: true);
        Assert.Equal("", command.Environment!["INCLUDE"]);
        Assert.Contains("-autobank", command.Arguments);
        Assert.Contains("-Wl-yt0x1B", command.Arguments);
        Assert.Equal("MYGAME", GameBoy.CartridgeTitle("My Game"));
    }

    [Fact]
    public void SameBoyRunsTheRomAsTheModelOfTheProfile()
    {
        var runner = Assert.IsType<SameBoyRunner>(EmulatorRunners.For(Profile("gb")));

        var launch = runner.CreateLaunch("sameboy.exe", new EmulatorRunRequest("p", "a.gb", Profile("gb")));

        Assert.Equal(["--model", "dmg", "a.gb"], launch.Arguments);
        Assert.Equal("sameboy.exe", runner.Locate("x", name => name == "SAMEBOY" ? typeof(GameBoy).Assembly.Location : null) is null ? "" : "sameboy.exe");
        Assert.All(["gbdk", "sameboy"], id => Assert.Equal("Game Boy", ToolDirectoryCatalog.Find(id)!.Group));
    }

    /// <summary>Builds every template with the installed GBDK and checks the cartridge header; skips what is not installed.</summary>
    [Theory]
    [MemberData(nameof(Builds))]
    public void EveryTemplateBuildsWithTheRealToolchain(string profileId, string template)
    {
        CreateProject(profileId, template);
        Func<string, string?> environment = name => Environment.GetEnvironmentVariable(name);
        var plan = SourceBuildPlan.Create("gameboy", profileId, "My Game", _root.FullName, RepositoryRoot(), environment);
        if (!plan.CanBuild)
        {
            return; // GBDK is not installed on this machine
        }

        Directory.CreateDirectory(Path.Combine(_root.FullName, "build"));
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
            Assert.True(process.WaitForExit(180_000), "lcc did not finish");
            Assert.True(process.ExitCode == 0, output.Result + errors.Result);
        }

        foreach (var action in plan.PostSteps ?? [])
        {
            action();
        }

        var rom = File.ReadAllBytes(plan.ProgramPath);
        var header = GameBoyCartridge.ReadHeader(rom);
        Assert.True(header.HeaderChecksumValid && header.GlobalChecksumValid);
        Assert.Equal("MYGAME", header.Title);
        Assert.Equal(profileId == "gbc", header.ColorOnly);
        Assert.Equal(template == "text-screen" ? 0x00 : 0x1B, header.CartridgeType);
        Assert.Equal(template == "text-screen" ? 0 : 8 * 1024, header.RamBytes);
        Assert.Equal(header.RomBytes, rom.Length);
        Assert.True(Directory.EnumerateFiles(Path.Combine(_root.FullName, "build", "eprom"), "*.bin").Any());
    }
}
