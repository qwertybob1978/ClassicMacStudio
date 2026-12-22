using ClassicMacIde.Core.Platforms;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class GameWorkspaceTests
{
    [Fact]
    public void ScaffoldCreatesAssetFoldersAndMovesDataOutOfSource()
    {
        var root = Path.Combine(Path.GetTempPath(), "ws-" + Guid.NewGuid());
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "src"));
            File.WriteAllText(Path.Combine(root, "src", "depot.cmdata"), "{}");
            File.WriteAllText(Path.Combine(root, "src", "main.c"), "int main(void){return 0;}");
            GameWorkspace.Scaffold(root, "c64", "src", "Demo");

            Assert.True(File.Exists(Path.Combine(root, "assets", "data", "depot.cmdata")));
            Assert.False(File.Exists(Path.Combine(root, "src", "depot.cmdata")));
            Assert.True(File.Exists(Path.Combine(root, "src", "main.c")));
            foreach (var folder in new[] { "assets/sprites", "assets/tiles", "assets/charsets", "docs", "build" })
            {
                Assert.True(Directory.Exists(Path.Combine(root, folder)), folder);
            }

            Assert.Equal(Path.Combine(root, "assets", "data", "depot.cmdata"), GameWorkspace.FindData(root, "src", "depot.cmdata"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void FoldersFollowThePlatformEditors()
    {
        Assert.DoesNotContain("assets/sprites", GameWorkspace.AssetFolders("cpm-z80"));
        Assert.DoesNotContain("assets/charsets", GameWorkspace.AssetFolders("dos-x86"));
        Assert.Contains("assets/sprites", GameWorkspace.AssetFolders("amiga"));
    }

    [Fact]
    public void EveryExampleBecomesAGameWorkspace()
    {
        var root = Path.Combine(Path.GetTempPath(), "ex-" + Guid.NewGuid());
        try
        {
            foreach (var platform in ExampleGames.PlatformIds)
            {
                foreach (var example in ExampleGames.For(platform))
                {
                    var directory = Path.Combine(root, platform, example.TemplateId);
                    var file = ExampleGames.Create(platform, example.TemplateId, directory);
                    Assert.True(File.Exists(file), platform + "/" + example.TemplateId);
                    var source = GameWorkspace.ResolveSourceFolder(directory, DesignerPlatforms.For(platform).SourceFolderName);
                    Assert.True(GameWorkspace.IsGameProject(directory, source), platform + "/" + example.TemplateId);
                    Assert.True(Directory.Exists(Path.Combine(directory, "assets", "data")));
                    Assert.Empty(Directory.GetFiles(Path.Combine(directory, source), "*.cmdata"));
                }
            }
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void MacGameTilesExportAsLogicalColourBytes()
    {
        var bitmap = new ClassicMacIde.Core.Assets.IndexedBitmap(8, 8, 16);
        bitmap.Set(1, 0, 7);
        var text = ClassicMacIde.Core.Assets.RetroSpriteExporters.GameArtC("tile", bitmap);
        Assert.Contains("tile", text);
        Assert.Contains("0x07", text, StringComparison.OrdinalIgnoreCase);
        Assert.Throws<ArgumentException>(() => ClassicMacIde.Core.Assets.RetroSpriteExporters.GameArtC("x", new ClassicMacIde.Core.Assets.IndexedBitmap(7, 8, 16)));
    }

    [Fact]
    public void TheRealTimeGameBringsItsEntityAnimationAndSoundAssets()
    {
        var root = Path.Combine(Path.GetTempPath(), "rt-" + Guid.NewGuid());
        try
        {
            foreach (var platform in new[] { "mac", "dos-x86", "amiga", "c64", "apple2" })
            {
                var directory = Path.Combine(root, platform);
                ExampleGames.Create(platform, "cellar-chase+gfx", directory);
                var layout = EditorLayouts.Resolve(platform, ProjectKind.Game, GameProfile.RealTime, EditorPrefs.Empty);
                if (layout.Entities)
                {
                    var entities = Directory.GetFiles(Path.Combine(directory, "assets", "entities"), "*.cments");
                    Assert.Single(entities);
                    Assert.NotEmpty(ClassicMacIde.Core.Assets.EntityDocument.FromJson(File.ReadAllText(entities[0])).Patrols);
                }

                if (layout.Animation)
                {
                    Assert.Single(Directory.GetFiles(Path.Combine(directory, "assets", "animations"), "*.cmanim"));
                }

                if (layout.Sound)
                {
                    Assert.Single(Directory.GetFiles(Path.Combine(directory, "assets", "sound"), "*.cmsound"));
                }
            }
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
