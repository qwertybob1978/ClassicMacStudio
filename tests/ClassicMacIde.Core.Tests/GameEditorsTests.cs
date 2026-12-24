using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class GameEditorsTests
{
    private static readonly string[] Platforms = ["mac", "dos-x86", "amiga", "c64", "apple2", "cpm-z80"];

    [Fact]
    public void SokobanLevelsAreSolvedWithTheShortestMoveCount()
    {
        var pack = RulesPack.SampleSokoban();
        var checks = RulesChecker.Check(pack);
        Assert.All(checks, check => Assert.Equal(LevelStatus.Solved, check.Status));
        Assert.Equal(5, checks[0].ShortestMoves);
        RulesChecker.ApplyPar(pack, checks);
        Assert.Equal(5, pack.Levels[0].ParMoves);
    }

    [Fact]
    public void AnImpossibleSokobanLevelIsReportedUnsolvable()
    {
        var pack = RulesPack.SampleSokoban();
        pack.Levels = [new() { Name = "Stuck", Rows = ["#########", "#$      #", "#       #", "#   @   #", "#       #", "#     . #", "#########"] }];
        Assert.Equal(LevelStatus.Unsolvable, RulesChecker.Check(pack)[0].Status);
    }

    [Fact]
    public void ABadSokobanLevelFailsValidation()
    {
        var pack = RulesPack.SampleSokoban();
        pack.Levels[0].Rows[3] = "#   @@  #";
        Assert.NotEmpty(pack.Validate());
        pack.Levels[0].Rows[3] = "#   @  x#";
        Assert.Contains("unexpected character", pack.Validate()[0]);
    }

    [Fact]
    public void SlidingPuzzlesAreCheckedForSolvability()
    {
        var pack = RulesPack.SampleSliding();
        var solved = RulesChecker.Check(pack)[0];
        Assert.Equal(LevelStatus.Solved, solved.Status);
        Assert.True(solved.ShortestMoves > 0);
        pack.Levels = [new() { Name = "Swapped", Rows = ["213", "456", "78 "] }];
        Assert.Equal(LevelStatus.Unsolvable, RulesChecker.Check(pack)[0].Status);
    }

    [Fact]
    public void BoardAndCardRulesValidateWithoutASolver()
    {
        var board = RulesPack.SampleBoard();
        Assert.Empty(board.Validate());
        Assert.Equal(LevelStatus.NotChecked, RulesChecker.Check(board)[0].Status);
        board.Levels[0].Rows[0] = ".b.b.b.z";
        Assert.Contains("unknown piece glyph", board.Validate()[0]);

        var cards = RulesPack.SampleCards();
        Assert.Empty(cards.Validate());
        cards.Cards.HandSize = 40;
        Assert.Contains("deal", cards.Validate()[0]);
    }

    [Fact]
    public void RulesPacksRoundTripAndExportOnEveryPlatform()
    {
        foreach (var pack in new[] { RulesPack.SampleSokoban(), RulesPack.SampleSliding(), RulesPack.SampleBoard(), RulesPack.SampleCards() })
        {
            var again = RulesPack.FromJson(pack.ToJson());
            Assert.Equal(pack.ToJson(), again.ToJson());
            foreach (var platform in Platforms)
            {
                var text = pack.ToC(platform);
                Assert.Contains("#define " + pack.Name.ToUpperInvariant() + "_KIND", text);
            }
        }

        Assert.Contains("DEPOT_RULE_MOVE_LIMIT 200", RulesPack.SampleSokoban().ToC("c64"));
        Assert.Throws<InvalidDataException>(() => RulesPack.FromJson("{ \"Version\": 99 }"));
    }

    [Fact]
    public void ThePlaythroughFindsLockedRoomsAndMissingItems()
    {
        var scenes = SceneDocument.Sample();
        Assert.Empty(scenes.Validate());
        Assert.True(scenes.Playthrough().IsPlayable);

        scenes.Items.Add(new InventoryItem { Name = "lamp" });
        scenes.Scenes[1].Hotspots.Add(new Hotspot { Name = "cupboard", X = 100, Y = 100, Needs = "lamp", Take = "key" });
        var report = scenes.Playthrough();
        Assert.Contains("lamp", report.UnobtainableItems);
        Assert.Contains("hall/cupboard", report.DeadHotspots);

        scenes.Scenes[0].Hotspots.RemoveAll(spot => spot.Goto == "hall");
        Assert.Contains("hall", scenes.Playthrough().UnreachableScenes);
    }

    [Fact]
    public void SceneValidationCatchesBrokenReferencesAndAreas()
    {
        var scenes = SceneDocument.Sample();
        scenes.Scenes[0].Hotspots[0].Goto = "nowhere";
        scenes.Scenes[0].Hotspots[1].X = 400;
        var errors = scenes.Validate();
        Assert.Contains(errors, error => error.Contains("unknown scene"));
        Assert.Contains(errors, error => error.Contains("outside"));
        Assert.Throws<InvalidDataException>(() => scenes.Playthrough());
    }

    [Fact]
    public void ScenesRoundTripAndExportTables()
    {
        var scenes = SceneDocument.Sample();
        Assert.Equal(scenes.ToJson(), SceneDocument.FromJson(scenes.ToJson()).ToJson());
        foreach (var platform in Platforms)
        {
            var text = scenes.ToC(platform);
            Assert.Contains("CABIN_HOTSPOTS 3", text);
            Assert.Contains("cabin_hot_rect", text);
            Assert.Contains("\"A locked oak door.\"", text);
        }
    }

    [Fact]
    public void TheProjectedRoadNarrowsTowardsTheHorizonAndBendsWithTheCurve()
    {
        var track = TrackDocument.Sample();
        Assert.Empty(track.Validate());
        var straight = track.Project(155, 320, 200);
        Assert.True(straight.First().HalfWidth > straight.Last().HalfWidth);
        Assert.All(straight, strip => Assert.InRange(strip.Y, 100, 199));
        Assert.True(Math.Abs(straight.Last().CenterX - 160) < 2);

        var curved = track.Project(40, 320, 200);
        Assert.True(curved.Last().CenterX > 160 + 3);
        Assert.Equal(track.TotalSlices, track.Segments.Sum(segment => segment.Length));
        Assert.Equal(1, track.At(track.TotalSlices + 40).Segment);
    }

    [Fact]
    public void TracksValidateRoundTripAndExport()
    {
        var track = TrackDocument.Sample();
        Assert.Equal(track.ToJson(), TrackDocument.FromJson(track.ToJson()).ToJson());
        track.Segments[0].Curve = 500;
        track.Checkpoints.Add(99);
        Assert.Equal(2, track.Validate().Count);
        track = TrackDocument.Sample();
        foreach (var platform in Platforms)
        {
            var text = track.ToC(platform);
            Assert.Contains("COAST_SEGMENTS 6", text);
            Assert.Contains("signed char coast_curve", text);
            Assert.Contains("-75", text);
        }

        Assert.True(track.PlanView().Count > 10);
    }

    [Fact]
    public void CharsetPixelsEditAndTransform()
    {
        var chars = CharsetDocument.ForPlatform("c64");
        chars.SetPixel(1, 0, 0, 1);
        chars.SetPixel(1, 7, 7, 1);
        Assert.Equal(0x80, chars.GetGlyph(1)[0]);
        chars.FlipHorizontal(1);
        Assert.Equal(0x01, chars.GetGlyph(1)[0]);
        chars.FlipVertical(1);
        Assert.Equal(0x80, chars.GetGlyph(1)[0]);
        Assert.Equal(0x01, chars.GetGlyph(1)[7]);
        chars.Roll(1, 1, 0);
        Assert.Equal(0x40, chars.GetGlyph(1)[0]);
        Assert.Equal(0x80, chars.GetGlyph(1)[7]);
        chars.Invert(2);
        Assert.All(chars.GetGlyph(2), row => Assert.Equal(0xFF, row));
        chars.Clear(2);
        Assert.All(chars.GetGlyph(2), row => Assert.Equal(0, row));
    }

    [Fact]
    public void MulticolourPixelsUseTwoBits()
    {
        var chars = CharsetDocument.ForPlatform("c64");
        chars.Mode = CharsetMode.Multicolor;
        Assert.Equal(4, chars.PixelWidth);
        chars.SetPixel(0, 1, 0, 3);
        chars.SetPixel(0, 3, 0, 2);
        Assert.Equal(0b00_11_00_10, chars.GetGlyph(0)[0]);
        Assert.Equal(3, chars.GetPixel(0, 1, 0));
        var amiga = CharsetDocument.ForPlatform("amiga");
        amiga.Mode = CharsetMode.Multicolor;
        Assert.NotEmpty(amiga.Validate());
    }

    [Fact]
    public void AppleIiExportReversesTheBitOrderAndDropsTheTopBit()
    {
        var chars = CharsetDocument.ForPlatform("apple2");
        Assert.Equal(7, chars.PixelWidth);
        Assert.Equal(128, chars.Count);
        chars.SetPixel(0, 0, 0, 1);
        Assert.Equal(0x01, chars.ToBinary()[0]);
        chars.SetPixel(0, 6, 0, 1);
        Assert.Equal(0x41, chars.ToBinary()[0]);
        Assert.Equal(128 * 8, chars.ToBinary().Length);
        Assert.Throws<ArgumentOutOfRangeException>(() => chars.SetPixel(0, 7, 0, 1));
    }

    [Fact]
    public void CharsetsRoundTripAndExportForTheirPlatforms()
    {
        foreach (var platform in new[] { "c64", "apple2", "amiga" })
        {
            var chars = CharsetDocument.Sample(platform);
            var again = CharsetDocument.FromJson(chars.ToJson());
            Assert.Equal(chars.Data, again.Data);
            Assert.Contains("TILES_COUNT " + chars.Count, chars.ToC());
            Assert.Equal(chars.Count * 8, chars.ToBinary().Length);
        }

        Assert.Throws<ArgumentException>(() => CharsetDocument.ForPlatform("cpm-z80"));
        Assert.False(CharsetPlatforms.Supports("cpm-z80"));
    }

    [Theory]
    [InlineData(".cmrules", "assets/rules")]
    [InlineData(".cmscene", "assets/scenes")]
    [InlineData(".cmtrack", "assets/tracks")]
    [InlineData(".cmchars", "assets/charsets")]
    public void NewAssetKindsHaveTheirOwnWorkspaceFolder(string extension, string folder)
    {
        Assert.Equal(folder, GameWorkspace.AssetFolderFor("thing" + extension));
        Assert.True(GameWorkspace.IsDataFile("thing" + extension));
    }

    [Fact]
    public void ProfilesShowOnlyTheEditorsThatFitTheirGameAndPlatform()
    {
        foreach (var platform in Platforms)
        {
            var capable = EditorLayouts.Capabilities(platform);
            Assert.Equal(CharsetPlatforms.Supports(platform), capable.Charset);
            Assert.True(capable.Rules);
            Assert.Equal(capable.Sprites || platform == "cpm-z80", capable.Scene);
            Assert.Equal(capable.Sprites, capable.Track);

            Assert.Equal(capable.Rules, EditorLayouts.Defaults(platform, ProjectKind.Game, GameProfile.Puzzle).Rules);
            Assert.Equal(capable.Scene, EditorLayouts.Defaults(platform, ProjectKind.Game, GameProfile.Adventure).Scene);
            Assert.Equal(capable.Track, EditorLayouts.Defaults(platform, ProjectKind.Game, GameProfile.Racing).Track);
            // DOS has a character set for the tracker's Hercules screen only: no DOS game reads one.
            Assert.Equal(capable.Charset && platform != "dos-x86", EditorLayouts.Defaults(platform, ProjectKind.Game, GameProfile.TextGame).Charset);

            foreach (var other in new[] { GameProfile.Sports, GameProfile.Management, GameProfile.Strategy, GameProfile.RealTime })
            {
                var layout = EditorLayouts.Defaults(platform, ProjectKind.Game, other);
                Assert.False(layout.Rules || layout.Scene || layout.Track || layout.Charset, platform + "/" + other.Id);
            }

            var app = EditorLayouts.Defaults(platform, ProjectKind.Application, null);
            Assert.False(app.Rules || app.Scene || app.Track || app.Charset, platform);
        }

        Assert.DoesNotContain(EditorIds.Charset, GameProfile.Racing.Editors);
        Assert.DoesNotContain(EditorIds.Entities, GameProfile.Adventure.Editors);
    }

    [Fact]
    public void AGameWorkspaceIsRecognisedByItsAssets()
    {
        var root = Path.Combine(Path.GetTempPath(), "profiles-" + Guid.NewGuid());
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "src"));
            File.WriteAllText(Path.Combine(root, "src", "retro_game.h"), "");
            Assert.Equal(GameProfile.Puzzle.Id, GameProfile.Detect(root, "src")!.Id);

            GameWorkspace.Scaffold(root, "c64", "src", "Demo");
            SceneDocument.Sample().Save(GameWorkspace.EnsureAssetPath(Path.Combine(root, "assets"), "cabin.cmscene"));
            Assert.True(File.Exists(Path.Combine(root, "assets", "scenes", "cabin.cmscene")));
            Assert.Equal(GameProfile.Adventure.Id, GameProfile.Detect(root, "src")!.Id);

            File.Delete(Path.Combine(root, "assets", "scenes", "cabin.cmscene"));
            TrackDocument.Sample().Save(GameWorkspace.EnsureAssetPath(Path.Combine(root, "assets"), "coast.cmtrack"));
            Assert.Equal(GameProfile.Racing.Id, GameProfile.Detect(root, "src")!.Id);

            File.Delete(Path.Combine(root, "assets", "tracks", "coast.cmtrack"));
            RulesPack.SampleBoard().Save(GameWorkspace.EnsureAssetPath(Path.Combine(root, "assets"), "checkers.cmrules"));
            Assert.Equal(GameProfile.Board.Id, GameProfile.Detect(root, "src")!.Id);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
