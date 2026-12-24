using ClassicMacIde.Core.Platforms;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class CryptDelveSourceTests
{
    [Fact]
    public void TheC64GraphicsEditionUsesHighResolutionTextAndAPlainTileChoice()
    {
        var root = Directory.CreateTempSubdirectory("cms-crypt-");
        try
        {
            var platform = DesignerPlatforms.For("c64");
            var profile = platform.TargetProfiles.Single(item => item.Id == "c64-pal");
            GameWorkspace.CreateProject(platform, "crypt-delve+gfx", profile, Path.Combine(root.FullName, "Crypt.cmideproj"));
            var source = Path.Combine(root.FullName, "src");

            Assert.Contains("#define RETRO_C64_HIRES 1", File.ReadAllText(Path.Combine(source, "retro_gfx_c64.c")));
            // cc65 2.19 draws the wrong characters when the tile is chosen by one chained ?: expression.
            var game = File.ReadAllText(Path.Combine(source, "main.c"));
            Assert.Contains("else if (i == gen_crypt.door) line[x] = '+';", game);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
