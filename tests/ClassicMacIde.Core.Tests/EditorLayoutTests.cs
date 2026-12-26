using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Sound;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class EditorLayoutTests
{
    private static readonly string[] Platforms = ["mac", "dos-x86", "amiga", "c64", "c64u", "apple2", "cpm-z80", "msx"];

    [Theory]
    [InlineData("c64", "c64-pal", true, true)]
    [InlineData("c64", "c128-native-40", true, true)]
    [InlineData("c64", "c128-native-80", false, true)]
    [InlineData("amiga", null, false, false)]
    public void SplitScreenAndManualEditorsFollowTheMachine(string platformId, string? hardwareId, bool split, bool manual)
    {
        var capable = EditorLayouts.Capabilities(platformId, hardwareId);
        Assert.Equal(split, capable.Has(EditorIds.Split));
        Assert.Equal(manual, capable.Has(EditorIds.Manual));
        foreach (var kind in Enum.GetValues<ProjectKind>())
        {
            var defaults = EditorLayouts.Defaults(platformId, kind, null, hardwareId);
            Assert.False(defaults.Has(EditorIds.Split));
            Assert.False(defaults.Has(EditorIds.Manual));
        }
    }

    [Fact]
    public void AProjectWithASplitScreenOrAManualShowsItsEditor()
    {
        var directory = Directory.CreateTempSubdirectory("cms-split-layout-");
        try
        {
            Assert.Empty(EditorLayouts.ProjectEditors(directory.FullName));
            var split = Directory.CreateDirectory(Path.Combine(directory.FullName, "assets", "split"));
            File.WriteAllText(Path.Combine(split.FullName, "screen.cmsplit"), "{}");
            var editors = EditorLayouts.ProjectEditors(directory.FullName);
            Assert.Equal([EditorIds.Split], editors);
            var layout = EditorLayouts.Resolve("c64", ProjectKind.Application, null, EditorPrefs.Empty, "c64-pal", editors);
            Assert.True(layout.Split);
            Assert.False(layout.Manual);

            var manual = Directory.CreateDirectory(Path.Combine(directory.FullName, "assets", "manual"));
            File.WriteAllText(Path.Combine(manual.FullName, "manual.cmmanual"), "Page");
            editors = EditorLayouts.ProjectEditors(directory.FullName);
            Assert.True(EditorLayouts.Resolve("c64", ProjectKind.Game, null, EditorPrefs.Empty, "c128-native-dual-d", editors).Manual);
            Assert.False(EditorLayouts.Resolve("amiga", ProjectKind.Application, null, EditorPrefs.Empty, null, editors).Split);
            var hidden = EditorLayouts.Resolve("c64", ProjectKind.Application, null, new EditorPrefs([], [EditorIds.Split]), "c64-pal", editors);
            Assert.False(hidden.Split);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Theory]
    [InlineData("mac", "ss_mac.c")]
    [InlineData("dos-x86", "wp_dos_text.c")]
    [InlineData("amiga", "ss_config.h")]
    [InlineData("c64", "main.c")]
    [InlineData("zx-spectrum", "main.bas")]
    [InlineData("dos-x86", "main.bas")]
    public void SourceApplicationsUseTheCodeEditor(string platformId, string entryFile)
    {
        var directory = Directory.CreateTempSubdirectory("cms-source-layout-");
        try
        {
            var source = Directory.CreateDirectory(Path.Combine(directory.FullName, "src"));
            File.WriteAllText(Path.Combine(source.FullName, entryFile), "");
            var kind = EditorLayouts.KindOf(directory.FullName, "src", platformId);
            Assert.Equal(ProjectKind.SourceApplication, kind);
            var prefs = new EditorPrefs([EditorIds.Designer, EditorIds.Flow], []);
            var layout = EditorLayouts.Resolve(platformId, kind, null, prefs);
            Assert.False(layout.Designer);
            Assert.False(layout.Flow);
            Assert.Equal([DockIds.Code], DockLayouts.DefaultPlan(kind, layout).VisibleEditors);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("atari-st", "atari-st-color", true)]
    [InlineData("atari-st", "atari-st-mono", true)]
    [InlineData("atari-st", "atari-ste-color", true)]
    [InlineData("archimedes", "arc-a440", true)]
    [InlineData("archimedes", "arc-a3000", false)]
    [InlineData("riscpc", "riscpc-610", true)]
    [InlineData("sms", "sms", false)]
    public void LvglEditorsFollowTheProjectAndTheMachine(string platformId, string hardwareId, bool offered)
    {
        Assert.Equal(offered, EditorLayouts.Capabilities(platformId, hardwareId).Designer);
        var prefs = new EditorPrefs([EditorIds.Designer, EditorIds.Flow], []);
        var form = EditorLayouts.Resolve(platformId, ProjectKind.Application, null, prefs, hardwareId);
        Assert.Equal(offered, form.Designer);
        // Plain C programs and games never get a form designer, even when the preferences ask for it.
        Assert.False(EditorLayouts.Resolve(platformId, ProjectKind.SourceApplication, null, prefs, hardwareId).Designer);
        if (platformId != "sms")
        {
            Assert.False(EditorLayouts.Resolve(platformId, ProjectKind.Game, GameProfile.Puzzle, prefs, hardwareId).Designer);
        }
    }

    [Theory]
    [InlineData("atari-st-color", true)]
    [InlineData("atari-ste-color", true)]
    [InlineData("atari-st-mono", false)]
    [InlineData("atari-ste-mono", false)]
    public void AtariStEditorsFollowTheProjectAndTheMonitor(string profile, bool colour)
    {
        var capable = EditorLayouts.Capabilities("atari-st", profile);
        Assert.Equal(colour, capable.Palette);
        Assert.True(capable.Sprites && capable.Tiles && capable.Level && capable.Data && capable.Sound);
        Assert.True(capable.Designer);   // the LVGL form; only application projects show it (LvglEditorsFollowTheProjectAndTheMachine)
        Assert.False(capable.Charset);   // the text editions draw with the machine's ROM font

        var strategy = EditorLayouts.Defaults("atari-st", ProjectKind.Game, GameProfile.Rts, profile);
        Assert.True(strategy.Sprites && strategy.Level && strategy.Unit && strategy.Tech && strategy.Tests);
        Assert.Equal(colour, strategy.Palette);

        var application = EditorLayouts.Resolve("atari-st", ProjectKind.SourceApplication, null,
            new EditorPrefs([EditorIds.Designer, EditorIds.Flow], []), profile);
        Assert.False(application.Designer || application.Flow || application.Sprites);
    }

    [Fact]
    public void GameBoyOffersOnlyTheEditorsAHandheldGameIsBuiltFrom()
    {
        var capable = EditorLayouts.Capabilities("gameboy", "gb");
        Assert.True(capable.Sprites && capable.Tiles && capable.Data && capable.Rules && capable.Level && capable.Sound);
        Assert.False(capable.Designer || capable.Flow || capable.Charset || capable.Palette);

        var application = EditorLayouts.Resolve("gameboy", ProjectKind.SourceApplication, null,
            new EditorPrefs([EditorIds.Designer, EditorIds.Flow], []), "gb");
        Assert.False(application.Designer || application.Flow || application.Sprites);

        var directory = Directory.CreateTempSubdirectory("cms-gameboy-layout-");
        try
        {
            GameWorkspace.CreateProject(DesignerPlatforms.For("gameboy"), "depot-shift+gfx",
                TargetProfileCatalog.Find("gb")!, Path.Combine(directory.FullName, "depot.cmideproj"));
            Assert.Equal(ProjectKind.Game, EditorLayouts.KindOf(directory.FullName, "src", "gameboy"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void TheGameBoyColorAddsThePaletteEditorToSpriteGames()
    {
        Assert.True(EditorLayouts.Capabilities("gameboy", "gbc").Palette);

        var directory = Directory.CreateTempSubdirectory("cms-gameboy-color-layout-");
        try
        {
            GameWorkspace.CreateProject(DesignerPlatforms.For("gameboy"), "depot-shift+gfx",
                TargetProfileCatalog.Find("gbc")!, Path.Combine(directory.FullName, "depot.cmideproj"));
            var profile = GameProfile.Detect(directory.FullName, "src");
            Assert.True(EditorLayouts.Defaults("gameboy", ProjectKind.Game, profile, "gbc").Palette);
            Assert.False(EditorLayouts.Defaults("gameboy", ProjectKind.Game, profile, "gb").Palette);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void GameBoyColorPalettesExportAsFifteenBitWords()
    {
        ClassicMacRgbColor[] colors = [new(255, 0, 0), new(0, 255, 0), new(0, 0, 255), new(255, 255, 255)];

        var bytes = ClassicMacIde.Core.Assets.PaletteCapabilities.ToGbcColorBytes(colors);

        Assert.Equal([0x1F, 0x00, 0xE0, 0x03, 0x00, 0x7C, 0xFF, 0x7F], bytes);
        Assert.Equal(colors, ClassicMacIde.Core.Assets.PaletteCapabilities.FromGbcColorBytes(bytes));
    }

    [Fact]
    public void AMonochromeSpriteExportsOneBitPerPixelWithTheLeftmostInBitSeven()
    {
        var bitmap = new ClassicMacIde.Core.Assets.IndexedBitmap(16, 1, 2);
        bitmap.Set(0, 0, 1);
        bitmap.Set(15, 0, 1);

        var text = ClassicMacIde.Core.Assets.RetroSpriteExporters.AtariStMonoC("dot", bitmap);

        Assert.Contains("0x80", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("0x01", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TextStageMachinesShowOnlyTheEditorsWhoseDocumentsTheTextGamesCompile()
    {
        foreach (var machine in ClassicMacIde.Core.Platforms.Source.RetroMachines.All)
        {
            var id = machine.PlatformId;
            // A machine's own editors (the Sorcerer's character set) come on top of the shared ones.
            IEnumerable<string> Shared(GameProfile game) => EditorLayouts.Defaults(id, ProjectKind.Game, game).Ids.Except(machine.ExtraEditors);
            Assert.Equal([EditorIds.Data, EditorIds.Tests], Shared(GameProfile.Management).Where(item => item != EditorIds.Hex));
            Assert.Equal([EditorIds.Rules, EditorIds.Tests], Shared(GameProfile.Board));
            Assert.True(EditorLayouts.Defaults(id, ProjectKind.Game, GameProfile.Strategy).Hex);
            Assert.True(EditorLayouts.Defaults(id, ProjectKind.Game, GameProfile.Roguelike).Generator);
            Assert.False(EditorLayouts.Defaults(id, ProjectKind.Game, GameProfile.Puzzle).Sprites);
            Assert.Equal(machine.ExtraEditors, EditorLayouts.Defaults(id, ProjectKind.SourceApplication, null).Ids);
            var capable = EditorLayouts.Capabilities(id);
            Assert.False(capable.Designer || capable.Sprites || capable.Sound || capable.Palette || capable.Level);
            Assert.Equal(machine.ExtraEditors.Contains(EditorIds.Charset), capable.Charset);
        }
    }

    [Theory]
    [InlineData("sms")]
    [InlineData("gamegear")]
    public void TheSegaConsolesShowTheirTileSpritePaletteAndSoundEditorsAndNoFormDesigner(string platformId)
    {
        var game = EditorLayouts.Defaults(platformId, ProjectKind.Game, GameProfile.Platform);

        Assert.True(game.Sprites && game.Tiles && game.Palette && game.Tests);
        Assert.False(game.Designer || game.Flow);
        Assert.True(PlatformEditors.For(platformId).Palette); // colour RAM is edited in the Palette editor
    }

    [Fact]
    public void TheLynxShowsItsSpriteTileAndPaletteEditorsAndNoFormDesigner()
    {
        var game = EditorLayouts.Defaults("lynx", ProjectKind.Game, GameProfile.Platform);

        Assert.True(game.Sprites && game.Tiles && game.Tests);
        Assert.False(game.Designer || game.Flow);
        Assert.True(PlatformEditors.For("lynx").Palette);
    }

    [Fact]
    public void TheNesShowsItsTileSpriteAndPaletteDataEditorsAndNoFormDesigner()
    {
        var game = EditorLayouts.Defaults("nes", ProjectKind.Game, GameProfile.Platform);

        Assert.True(game.Sprites && game.Tiles && game.Tests);
        Assert.False(game.Designer || game.Flow);
        Assert.False(PlatformEditors.For("nes").Palette); // the colours are chosen in nes.cmdata
    }

    [Fact]
    public void TheMegaDriveShowsItsTileSpriteAndDataEditorsAndNoFormDesigner()
    {
        var game = EditorLayouts.Defaults("megadrive", ProjectKind.Game, GameProfile.Platform);

        Assert.True(game.Sprites && game.Tiles && game.Tests);
        Assert.False(game.Designer || game.Flow);
        Assert.False(PlatformEditors.For("megadrive").Palette); // the colours are chosen in md.cmdata
    }

    [Fact]
    public void AMegaDriveGameWorkspaceShowsTheEditorsOfTheDocumentsItCompiles()
    {
        var folder = Path.Combine(Path.GetTempPath(), "layout-md-" + Guid.NewGuid());
        try
        {
            var platform = DesignerPlatforms.For("megadrive");
            GameWorkspace.CreateProject(platform, "depot-shift+gfx", platform.TargetProfiles[0], Path.Combine(folder, "Demo.cmideproj"));
            var profile = GameProfile.Detect(folder, GameWorkspace.ResolveSourceFolder(folder, "src"));

            Assert.NotNull(profile);
            Assert.Superset(new HashSet<string> { EditorIds.Sprites, EditorIds.Data, EditorIds.Sound }, profile.Editors.ToHashSet());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void AMegaDriveSgdkProgramShowsSpritesDataAndSound()
    {
        var folder = Path.Combine(Path.GetTempPath(), "layout-sgdk-" + Guid.NewGuid());
        try
        {
            var platform = DesignerPlatforms.For("megadrive");
            GameWorkspace.CreateProject(platform, "sgdk-program", platform.TargetProfiles[0], Path.Combine(folder, "Demo.cmideproj"));
            var profile = GameProfile.Detect(folder, GameWorkspace.ResolveSourceFolder(folder, "src"));

            Assert.NotNull(profile);
            Assert.Equal([EditorIds.Sprites, EditorIds.Data, EditorIds.Sound], profile.Editors);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void LevelEditorDefaultsToSpatialProfiles()
    {
        GameProfile[] spatial = [GameProfile.Puzzle, GameProfile.Strategy, GameProfile.RealTime,
            GameProfile.Platform, GameProfile.Scroller, GameProfile.TopDown, GameProfile.Pinball,
            GameProfile.Roguelike, GameProfile.PartyRpg, GameProfile.GridTactics, GameProfile.Stealth, GameProfile.Rts,
            GameProfile.SpaceTrader, GameProfile.Bomber];
        foreach (var platform in Platforms)
        {
            Assert.True(EditorLayouts.Capabilities(platform).Level);
            Assert.False(EditorLayouts.Resolve(platform, ProjectKind.Application, null, new EditorPrefs([EditorIds.Level], [])).Level);
            foreach (var profile in GameProfile.All)
                Assert.Equal(spatial.Contains(profile), EditorLayouts.Defaults(platform, ProjectKind.Game, profile).Level);
        }
    }

    [Fact]
    public void AnExplicitLevelAssetEnablesTheEditorInACustomGameWorkspace()
    {
        var folder = Path.Combine(Path.GetTempPath(), "layout-level-" + Guid.NewGuid());
        var source = Path.Combine(folder, "src");
        var levels = Path.Combine(folder, "assets", "levels");
        Directory.CreateDirectory(source);
        Directory.CreateDirectory(levels);
        try
        {
            File.WriteAllText(Path.Combine(source, "retro_game.h"), "");
            File.WriteAllText(Path.Combine(source, "race_engine.h"), "");
            Assert.False(GameProfile.Detect(folder, "src")!.Editors.Contains(EditorIds.Level));
            ClassicMacIde.Core.Assets.LevelDocument.Sample().Save(Path.Combine(levels, "level.cmlevel"));
            Assert.Contains(EditorIds.Level, GameProfile.Detect(folder, "src")!.Editors);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void ProceduralMeshAndConfigEditorsFollowTheirProfilesAndHardware()
    {
        foreach (var platform in Platforms)
        {
            var hardware = platform == "apple2" ? ClassicMacIde.Core.Platforms.Source.AppleGraphics.Enhanced128Id : null;
            var capable = EditorLayouts.Capabilities(platform, hardware);
            Assert.Equal(platform != "cpm-z80", capable.Mesh);
            Assert.True(capable.Generator && capable.Config);
            foreach (var profile in GameProfile.All)
            {
                var layout = EditorLayouts.Defaults(platform, ProjectKind.Game, profile, hardware);
                Assert.Equal((profile == GameProfile.Vector || profile == GameProfile.SpaceTrader) && capable.Mesh, layout.Mesh);
                Assert.Equal(profile == GameProfile.Roguelike, layout.Generator);
                GameProfile[] withConfig = [GameProfile.Arcade, GameProfile.Sports, GameProfile.Board, GameProfile.PartyRpg,
                    GameProfile.GridTactics, GameProfile.Fighting, GameProfile.Stealth, GameProfile.Rts,
                    GameProfile.SpaceTrader, GameProfile.Bomber];
                Assert.Equal(withConfig.Contains(profile), layout.Config);
            }
        }
        Assert.False(EditorLayouts.Capabilities("apple2", "apple-iie").Mesh);
        var application = EditorLayouts.Resolve("mac", ProjectKind.Application, null, new EditorPrefs(EditorIds.All, []));
        Assert.False(application.Mesh || application.Generator || application.Config);
    }

    [Fact]
    public void ALayoutNeverExceedsWhatThePlatformCanDo()
    {
        var everything = new EditorPrefs(EditorIds.All, []);
        foreach (var platform in Platforms)
        {
            var capable = EditorLayouts.Capabilities(platform);
            foreach (var kind in Enum.GetValues<ProjectKind>())
            {
                foreach (var game in GameProfile.All.Cast<GameProfile?>().Append(null))
                {
                    foreach (var prefs in new[] { EditorPrefs.Empty, everything })
                    {
                        var layout = EditorLayouts.Resolve(platform, kind, game, prefs);
                        foreach (var id in layout.Ids)
                        {
                            Assert.True(capable.Has(id), $"{platform}/{kind}/{game?.Id}: {id} is not available on this platform");
                        }
                    }
                }
            }
        }
    }

    [Fact]
    public void TheMusicDesignerIsOnlyOfferedWhereThePlatformHasSound()
    {
        foreach (var platform in Platforms)
        {
            var capable = EditorLayouts.Capabilities(platform).Sound;
            var everything = EditorLayouts.Resolve(platform, ProjectKind.Game, GameProfile.RealTime, new EditorPrefs(EditorIds.All, []));
            Assert.Equal(capable, everything.Sound);
            var plan = DockLayouts.DefaultPlan(ProjectKind.Game, everything);
            Assert.Equal(capable, plan.VisibleEditors.Contains(EditorIds.Sound));
            Assert.All(DockIds.MusicPanes, id => Assert.False(plan.Tool(id).Visible)); // they follow the document, not the plan
        }
    }

    [Fact]
    public void TheMusicDesignerOffersSeveralSidsOnlyOnTheCommodoreUltimate()
    {
        Assert.True(EditorLayouts.Capabilities("c64u").Sound);
        Assert.Equal([1, 2, 4, 8], SoundEditorAvailability.SidCounts("c64u"));
        Assert.Equal([1], SoundEditorAvailability.SidCounts("c64"));
        Assert.Empty(SoundEditorAvailability.SidCounts("amiga"));
        Assert.Contains(SoundExportFormat.SidPlayer, SoundEditorAvailability.Formats("c64u"));
        Assert.Contains(SoundExportFormat.GameSound, SoundEditorAvailability.Formats("c64u"));
        // the voice budget shows every voice of the platform's chips as a track
        foreach (var platform in new[] { "c64u", "amiga", "dos-x86", "apple2", "mac" })
        {
            Assert.All(SoundChips.For(platform), chip => Assert.True(VoiceBudgets.For(chip.Id).TotalVoices >= 1, platform + " " + chip.Id));
        }
    }

    [Fact]
    public void GamesDefaultToAssetEditorsAndApplicationsToTheDesigner()
    {
        foreach (var platform in Platforms)
        {
            var capable = EditorLayouts.Capabilities(platform);
            var app = EditorLayouts.Defaults(platform, ProjectKind.Application, null);
            Assert.Equal(capable.Designer, app.Designer);
            Assert.False(app.Sprites || app.Tiles || app.Data || app.Sound || app.Entities || app.Hex, platform);

            foreach (var game in GameProfile.All)
            {
                var layout = EditorLayouts.Defaults(platform, ProjectKind.Game, game);
                Assert.False(layout.Designer || layout.Flow, $"{platform}/{game.Id}");
                Assert.Equal(game.Editors.Contains(EditorIds.Entities) && capable.Entities, layout.Entities);
                Assert.Equal(game.Editors.Contains(EditorIds.Hex) && capable.Hex, layout.Hex);
            }
        }
    }

    [Fact]
    public void EntityAndAnimationEditorsOnlyAppearForGamesThatUseThem()
    {
        GameProfile[] withEntities = [GameProfile.RealTime, GameProfile.Arcade, GameProfile.Scroller, GameProfile.TopDown, GameProfile.Stealth, GameProfile.Rts];
        foreach (var game in GameProfile.All)
        {
            Assert.Equal(withEntities.Contains(game), game.Editors.Contains(EditorIds.Entities));
            Assert.Equal(game == GameProfile.RealTime || game == GameProfile.Fighting || game == GameProfile.Rts,
                game.Editors.Contains(EditorIds.Animation));
        }

        // The tile editor belongs to the games whose levels or rooms are tile maps.
        foreach (var game in new[] { GameProfile.Platform, GameProfile.Scroller, GameProfile.TopDown })
        {
            Assert.Contains(EditorIds.Tiles, game.Editors);
        }

        Assert.DoesNotContain(EditorIds.Tiles, GameProfile.Arcade.Editors);
    }

    [Fact]
    public void AnApplicationCanUseGameAssetsAndAGameCanUseWidgets()
    {
        foreach (var platform in Platforms)
        {
            var capable = EditorLayouts.Capabilities(platform);
            var app = EditorLayouts.Resolve(platform, ProjectKind.Application, null, new EditorPrefs([EditorIds.Sprites, EditorIds.Sound, EditorIds.Data], []));
            Assert.Equal(capable.Sprites, app.Sprites);
            Assert.Equal(capable.Sound, app.Sound);
            Assert.Equal(capable.Data, app.Data);

            var game = EditorLayouts.Resolve(platform, ProjectKind.Game, GameProfile.Puzzle, new EditorPrefs([EditorIds.Designer], []));
            Assert.Equal(capable.Designer, game.Designer);
        }
    }

    [Fact]
    public void PreferencesRoundTripAndOnlyStoreDifferencesFromTheDefaults()
    {
        var folder = Path.Combine(Path.GetTempPath(), "prefs-" + Guid.NewGuid());
        Directory.CreateDirectory(folder);
        try
        {
            var prefs = EditorPrefs.Empty
                .With(EditorIds.Sound, visible: false, visibleByDefault: true)
                .With(EditorIds.Designer, visible: true, visibleByDefault: false)
                .With(EditorIds.Sprites, visible: true, visibleByDefault: true);
            prefs.Save(folder);
            var loaded = EditorPrefs.Load(folder);
            Assert.Equal([EditorIds.Designer], loaded.Show);
            Assert.Equal([EditorIds.Sound], loaded.Hide);
            Assert.Equal(EditorPrefs.Empty, EditorPrefs.Load(Path.Combine(folder, "none")));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void AnHcmWorkspaceShowsOnlyInvestigationEditorsOnEveryPlatform()
    {
        string[] wanted = [EditorIds.Scene, EditorIds.Data, EditorIds.Sprites, EditorIds.Palette, EditorIds.Sound, EditorIds.Tests];
        foreach (var platform in Platforms)
        {
            var capable = EditorLayouts.Capabilities(platform);
            var layout = EditorLayouts.Resolve(platform, ProjectKind.Game, GameProfile.MuseumMystery, EditorPrefs.Empty);
            Assert.Equal(EditorIds.All.Where(id => wanted.Contains(id) && capable.Has(id)), EditorIds.All.Where(layout.Has));
            Assert.False(layout.Rules || layout.Tiles || layout.Hex || layout.Entities || layout.Track || layout.Charset || layout.Animation || layout.Flow || layout.Designer, platform);
        }
    }

    [Fact]
    public void APinballWorkspaceShowsTheTableAndArtEditorsOnly()
    {
        string[] wanted = [EditorIds.Sprites, EditorIds.Tiles, EditorIds.Palette, EditorIds.Data, EditorIds.Sound, EditorIds.Level, EditorIds.Tests];
        foreach (var platform in Platforms)
        {
            var capable = EditorLayouts.Capabilities(platform);
            var layout = EditorLayouts.Resolve(platform, ProjectKind.Game, GameProfile.Pinball, EditorPrefs.Empty);
            Assert.Equal(EditorIds.All.Where(id => wanted.Contains(id) && capable.Has(id)), EditorIds.All.Where(layout.Has));
            Assert.False(layout.Rules || layout.Scene || layout.Hex || layout.Entities || layout.Track || layout.Charset || layout.Animation || layout.Flow || layout.Designer, platform);
        }
    }

    [Fact]
    public void MarsConquestShowsLevelTechAndUnitsOnItsGamePlatforms()
    {
        foreach (var platform in new[] { "mac", "dos-x86", "amiga", "c64", "c64u", "apple2" })
        {
            var layout = EditorLayouts.Defaults(platform, ProjectKind.Game, GameProfile.Rts);
            Assert.True(layout.Level && layout.Tech && layout.Unit && layout.Config && layout.Tests, platform);
            Assert.False(layout.Track || layout.Hex || layout.Designer, platform);
            var puzzle = EditorLayouts.Defaults(platform, ProjectKind.Game, GameProfile.Puzzle);
            Assert.False(puzzle.Tech || puzzle.Unit, platform);
        }
    }

    [Fact]
    public void WorkshopGamesDefaultToTheirOwnAssetEditors()
    {
        var common = new[] { EditorIds.Data, EditorIds.Config, EditorIds.Sound, EditorIds.Tests };
        foreach (var platform in Platforms)
        {
            var capable = EditorLayouts.Capabilities(platform);
            foreach (var (profile, extras) in new (GameProfile, string[])[]
            {
                (GameProfile.PartyRpg, [EditorIds.Tiles, EditorIds.Level, EditorIds.Scene]),
                (GameProfile.GridTactics, [EditorIds.Tiles, EditorIds.Level]),
                (GameProfile.Fighting, [EditorIds.Animation]),
                (GameProfile.Stealth, [EditorIds.Tiles, EditorIds.Level, EditorIds.Entities]),
            })
            {
                var wanted = common.Concat(extras).Concat([EditorIds.Sprites, EditorIds.Palette]).ToHashSet();
                var layout = EditorLayouts.Defaults(platform, ProjectKind.Game, profile);
                Assert.Equal(EditorIds.All.Where(id => wanted.Contains(id) && capable.Has(id)), EditorIds.All.Where(layout.Has));
            }
        }
    }

    [Fact]
    public void OnlyLevelPackGamesShowTheRulesEditor()
    {
        foreach (var game in GameProfile.All)
        {
            Assert.Equal(game == GameProfile.Puzzle || game == GameProfile.Board, game.Editors.Contains(EditorIds.Rules));
        }
    }

    [Fact]
    public void EveryExampleWorkspaceMatchesItsGameProfileAndFolders()
    {
        var root = Path.Combine(Path.GetTempPath(), "layout-" + Guid.NewGuid());
        try
        {
            foreach (var platform in Platforms)
            {
                foreach (var example in ExampleGames.For(platform))
                {
                    var directory = Path.Combine(root, platform, example.TemplateId.Replace('+', '_'));
                    ExampleGames.Create(platform, example.TemplateId, directory);
                    var source = GameWorkspace.ResolveSourceFolder(directory, DesignerPlatforms.For(platform).SourceFolderName);
                    Assert.Equal("src", source);
                    var label = platform + "/" + example.TemplateId;
                    var profile = GameProfile.Detect(directory, source);
                    Assert.NotNull(profile);
                    var expected = example.TemplateId.Replace("+gfx", "") switch
                    {
                        "touchline-football" => GameProfile.Sports,
                        "harbor-management" => GameProfile.Management,
                        "metro-planner" => GameProfile.Management,
                        "watershed-strategy" => GameProfile.Strategy,
                        "cellar-chase" => GameProfile.RealTime,
                        "starfall-guard" => GameProfile.Arcade,
                        "ember-ledges" => GameProfile.Platform,
                        "canyon-strike" => GameProfile.Scroller,
                        "torchlight-crypt" => GameProfile.TopDown,
                        "comet-courier" => GameProfile.Scroller,
                        "sunset-circuit" => GameProfile.Racing,
                        "vector-arena" => GameProfile.Vector,
                        "lantern-reach" => GameProfile.SpaceTrader,
                        "thistle-raid" => GameProfile.Bomber,
                        "crypt-delve" => GameProfile.Roguelike,
                        "pong-duel" => GameProfile.Sports,
                        "orbit-pinball" => GameProfile.Pinball,
                        "hcm" => GameProfile.MuseumMystery,
                        "bellroot-caravan" => GameProfile.PartyRpg,
                        "floodplain-signals" => GameProfile.GridTactics,
                        "mars-conquest" => GameProfile.Rts,
                        "kiln-circuit" => GameProfile.Fighting,
                        "glass-archive" => GameProfile.Stealth,
                        "flip-fields" or "twentyone-table" => GameProfile.Board,
                        "lucky-reels" => GameProfile.Management,
                        _ => GameProfile.Puzzle,
                    };
                    Assert.Equal(expected.Id, profile!.Id);

                    var layout = EditorLayouts.Resolve(platform, ProjectKind.Game, profile, EditorPrefs.Empty);
                    Assert.False(layout.Designer, label);
                    Assert.Equal(expected.Editors.Contains(EditorIds.Entities) && EditorLayouts.Capabilities(platform).Entities, layout.Entities);
                    if (expected == GameProfile.MuseumMystery)
                    {
                        Assert.True(layout.Data && layout.Tests);
                        Assert.False(layout.Rules || layout.Tiles || layout.Flow, label);
                        Assert.Equal(EditorLayouts.Capabilities(platform).Sprites, layout.Sprites);
                        Assert.Equal(EditorLayouts.Capabilities(platform).Scene, layout.Scene);
                        Assert.False(layout.Hex || layout.Entities || layout.Track || layout.Animation);
                        foreach (var asset in new[] { "hcm.cmdata", "hcm_rooms.cmscene", "hcm.cmsound", "hcm-win.cmtest", "hcm-wrong-pair.cmtest", "hcm-wrong-media.cmtest", "hcm-wrong-machine.cmtest", "hcm-closed.cmtest" })
                        {
                            Assert.True(File.Exists(GameWorkspace.FindData(directory, source, asset)), label + " " + asset);
                        }
                    }
                    if (expected == GameProfile.Racing)
                    {
                        Assert.Equal(EditorLayouts.Capabilities(platform).Track, layout.Track);
                        Assert.False(layout.Hex || layout.Entities || layout.Animation || layout.Scene || layout.Flow || layout.Rules, label);
                        Assert.True(File.Exists(GameWorkspace.FindData(directory, source, "race.cmtrack")), label);
                    }

                    // Every visible asset editor has a folder in the workspace.
                    foreach (var folder in GameWorkspace.AssetFolders(platform, profile))
                    {
                        Assert.True(Directory.Exists(Path.Combine(directory, folder)), label + " " + folder);
                    }

                    if (layout.Sprites)
                    {
                        Assert.True(Directory.Exists(Path.Combine(directory, "assets", "sprites")), label);
                    }

                    // Every game that shows the Entity editor ships a starter file in its entities folder, and every
                    // data-driven real-time game a .cmdata with its tuning.
                    if (layout.Entities && expected.Editors.Contains(EditorIds.Entities) && expected != GameProfile.RealTime && expected != GameProfile.Rts)
                    {
                        Assert.NotEmpty(Directory.GetFiles(Path.Combine(directory, "assets", "entities"), "*.cments"));
                    }

                    if (example.TemplateId.EndsWith("+gfx", StringComparison.Ordinal) &&
                        expected != GameProfile.Vector && expected != GameProfile.Roguelike && expected != GameProfile.SpaceTrader && !example.TemplateId.StartsWith("pong-duel", StringComparison.Ordinal))
                    {
                        Assert.NotEmpty(Directory.GetFiles(Path.Combine(directory, "assets", "sprites"), "*.cmsprites"));
                    }

                    Assert.Empty(Directory.GetFiles(Path.Combine(directory, source), "*.cm*"));
                }
            }
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Theory]
    [InlineData("mac")]
    [InlineData("dos-x86")]
    [InlineData("amiga")]
    [InlineData("atari-st")]
    public void TheFlightGamesShowTheEditorsOfTheirContent(string platform)
    {
        var space = EditorLayouts.Resolve(platform, ProjectKind.Game, GameProfile.SpaceTrader, EditorPrefs.Empty);
        Assert.True(space.Mesh && space.Level && space.Data && space.Sound && space.Config);
        Assert.False(space.Designer || space.Sprites || space.Tiles || space.Track || space.Hex);
        var bomber = EditorLayouts.Resolve(platform, ProjectKind.Game, GameProfile.Bomber, EditorPrefs.Empty);
        Assert.True(bomber.Level && bomber.Sprites && bomber.Data && bomber.Sound && bomber.Config);
        Assert.False(bomber.Designer || bomber.Mesh || bomber.Track || bomber.Hex);
    }

    [Fact]
    public void EveryEditorTheLayoutShowsHasADocumentPanel()
    {
        foreach (var platform in Platforms)
        {
            foreach (var kind in Enum.GetValues<ProjectKind>())
            {
                var layout = EditorLayouts.Resolve(platform, kind, GameProfile.RealTime, new EditorPrefs(EditorIds.All, []));
                var plan = DockLayouts.DefaultPlan(kind, layout);
                foreach (var id in layout.Ids.Where(id => id != EditorIds.Tests))
                {
                    var pane = plan.Documents.Single(candidate => candidate.Editors.Contains(id));
                    Assert.Equal(EditorPanels.PaneOf(EditorPanels.GroupOf(id)), pane.Group);
                }
            }
        }
    }

    [Theory]
    [InlineData("zx-48k", "depot-shift+gfx", "sprites,data,sound")]
    [InlineData("atari-800xl", "cellar-chase+gfx", "sprites,level,sound")]
    [InlineData("atari-800xl", "watershed-strategy+gfx", "sprites,hex,sound")]
    [InlineData("zx-48k", "kiln-circuit+gfx", "sprites,data,animation,sound,cfg")]
    [InlineData("zx-48k", "flip-fields", "rules")]
    [InlineData("zx-128k", "depot-shift", "data")]
    [InlineData("vic20-8k", "depot-shift", "data")]
    [InlineData("vic20-unexpanded", "portable-puzzle", "")]
    public void EightBitGamesShowTheEditorsOfWhatTheirProgramCompiles(string profileId, string templateId, string editors)
    {
        var profile = TargetProfileCatalog.Find(profileId)!;
        var folder = Directory.CreateTempSubdirectory("cms-classic-layout-");
        try
        {
            GameWorkspace.CreateProject(DesignerPlatforms.For(profile.PlatformId), templateId, profile,
                Path.Combine(folder.FullName, "g.cmideproj"));
            var kind = EditorLayouts.KindOf(folder.FullName, "src", profile.PlatformId);
            var game = GameProfile.Detect(folder.FullName, "src");

            var layout = EditorLayouts.Resolve(profile.PlatformId, kind, game, EditorPrefs.Empty, profileId);

            Assert.Equal(ProjectKind.Game, kind);
            var expected = editors.Split(',', StringSplitOptions.RemoveEmptyEntries).Append(EditorIds.Tests);
            Assert.Equal(expected.Order(), layout.Ids.Order());
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("atari8")]
    [InlineData("zx-spectrum")]
    [InlineData("vic20")]
    public void EightBitProgramsThatAreNotGamesShowNoEditors(string platformId)
    {
        var prefs = new EditorPrefs(EditorIds.All, []);

        Assert.Empty(EditorLayouts.Resolve(platformId, ProjectKind.SourceApplication, null, prefs).Ids);
        Assert.False(EditorLayouts.Capabilities(platformId).Palette);
    }

    [Theory]
    [InlineData("atari8", "atari-800xl", true)]
    [InlineData("atari8", "atari-800", true)]
    [InlineData("zx-spectrum", "zx-48k", true)]
    [InlineData("zx-spectrum", "zx-128k", true)]
    [InlineData("vic20", "vic20-32k", true)]
    [InlineData("vic20", "vic20-8k", false)]
    [InlineData("vic20", "vic20-unexpanded", false)]
    public void TheClassicComputersHaveTheFormDesignerOnlyWhereItsLibraryFits(string platformId, string profileId, bool designer)
    {
        string[] expected = designer ? [EditorIds.Designer] : [];

        Assert.Equal(designer, EditorLayouts.Capabilities(platformId, profileId).Designer);
        Assert.Equal(expected, EditorLayouts.Defaults(platformId, ProjectKind.Application, null, profileId).Ids);
        Assert.Empty(EditorLayouts.Resolve(platformId, ProjectKind.SourceApplication, null,
            new EditorPrefs(EditorIds.All, []), profileId).Ids);
    }

    [Theory]
    [InlineData("atari-st", "atari-st-mono", "depot_mac.cmsprites")]
    public void NativeHighResolutionGamesShowTheSpriteEditorForTheirArt(string platformId, string profileId, string dataset)
    {
        var directory = Path.Combine(Path.GetTempPath(), "layout-native-" + Guid.NewGuid().ToString("N"));
        try
        {
            ExampleGames.Create(platformId, "depot-shift+gfx", directory, profileId);
            Assert.True(File.Exists(Path.Combine(directory, "assets", "sprites", dataset)));
            var profile = GameProfile.Detect(directory, "src");
            Assert.True(EditorLayouts.Resolve(platformId, ProjectKind.Game, profile, EditorPrefs.Empty, profileId).Sprites);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void AHighResolutionAmigaGameShowsTheSpriteEditorForItsNativeArt()
    {
        var directory = Path.Combine(Path.GetTempPath(), "layout-hires-" + Guid.NewGuid().ToString("N"));
        try
        {
            ExampleGames.Create("amiga", "depot-shift+gfx", directory, Core.Platforms.Source.AmigaWorkbench.A1200Hires);
            Assert.NotEmpty(Directory.GetFiles(Path.Combine(directory, "assets", "sprites"), "depot_hires.cmsprites"));
            var profile = GameProfile.Detect(directory, "src");
            Assert.True(EditorLayouts.Resolve("amiga", ProjectKind.Game, profile, EditorPrefs.Empty,
                Core.Platforms.Source.AmigaWorkbench.A1200Hires).Sprites);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void AHighResolutionDosGameShowsTheSpriteEditorForItsNativeArt()
    {
        var directory = Path.Combine(Path.GetTempPath(), "layout-doshires-" + Guid.NewGuid().ToString("N"));
        try
        {
            ExampleGames.Create("dos-x86", "depot-shift+gfx", directory, "dos-80386-vga-hires");
            Assert.NotEmpty(Directory.GetFiles(Path.Combine(directory, "assets", "sprites"), "depot_hires.cmsprites"));
            var profile = GameProfile.Detect(directory, "src");
            Assert.True(EditorLayouts.Resolve("dos-x86", ProjectKind.Game, profile, EditorPrefs.Empty, "dos-80386-vga-hires").Sprites);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void AHighResolutionColourMacGameShowsTheSpriteEditorForItsNativeArt()
    {
        var directory = Path.Combine(Path.GetTempPath(), "layout-machires-" + Guid.NewGuid().ToString("N"));
        try
        {
            ExampleGames.Create("mac", "depot-shift+gfx", directory, "mac-lc-iii-68k");
            Assert.NotEmpty(Directory.GetFiles(Path.Combine(directory, "assets", "sprites"), "depot_hires.cmsprites"));
            var profile = GameProfile.Detect(directory, "src");
            Assert.True(EditorLayouts.Resolve("mac", ProjectKind.Game, profile, EditorPrefs.Empty, "mac-lc-iii-68k").Sprites);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void AHighResolutionArchimedesGameShowsTheSpriteEditorForItsNativeArt()
    {
        var directory = Path.Combine(Path.GetTempPath(), "layout-archires-" + Guid.NewGuid().ToString("N"));
        try
        {
            ExampleGames.Create("archimedes", "depot-shift+gfx", directory, "arc-a440-vga");
            Assert.NotEmpty(Directory.GetFiles(Path.Combine(directory, "assets", "sprites"), "depot_hires.cmsprites"));
            var profile = GameProfile.Detect(directory, "src");
            Assert.True(EditorLayouts.Resolve("archimedes", ProjectKind.Game, profile, EditorPrefs.Empty, "arc-a440-vga").Sprites);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void AHighResolutionRiscPcGameShowsTheSpriteEditorForItsNativeArt()
    {
        var directory = Path.Combine(Path.GetTempPath(), "layout-rpchires-" + Guid.NewGuid().ToString("N"));
        try
        {
            ExampleGames.Create("riscpc", "depot-shift+gfx", directory, "riscpc-hires");
            Assert.NotEmpty(Directory.GetFiles(Path.Combine(directory, "assets", "sprites"), "depot_hires.cmsprites"));
            var profile = GameProfile.Detect(directory, "src");
            Assert.True(EditorLayouts.Resolve("riscpc", ProjectKind.Game, profile, EditorPrefs.Empty, "riscpc-hires").Sprites);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void TheDosDesktopShowsTheCodeEditorOnly()
    {
        Assert.Empty(EditorLayouts.Defaults("dos-desktop", ProjectKind.Application, null).Ids);
        Assert.Empty(EditorLayouts.Resolve("dos-desktop", ProjectKind.Application, null, new EditorPrefs([], [])).Ids);
    }
}
