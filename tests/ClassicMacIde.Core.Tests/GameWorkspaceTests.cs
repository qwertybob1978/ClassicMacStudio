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
}
