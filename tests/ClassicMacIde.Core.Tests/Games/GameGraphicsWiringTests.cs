using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests.Games;

/// <summary>The Graphics or Text choice: template ids, backend selection and build flags, independent of which backends exist yet.</summary>
public sealed class GameGraphicsWiringTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "gw-" + Guid.NewGuid().ToString("N"));

    public GameGraphicsWiringTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void Touch(params string[] parts)
    {
        var path = Path.Combine([_root, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "x");
    }

    [Fact]
    public void GraphicalVariantsAreListedExactlyWhereTheirBackendExists()
    {
        foreach (var platformId in new[] { "mac", "dos-x86", "amiga", "c64", "apple2", "cpm-z80" })
        {
            var platform = DesignerPlatforms.For(platformId);
            foreach (var version in platform.Versions)
            {
                foreach (var hardware in version.Hardware)
                {
                    var templates = platform.GetTemplates(version, hardware, RetroSoftwareType.Game);
                    if (templates.Count == 0)
                    {
                        continue; // hardware that cannot build offers no templates at all
                    }

                    var graphical = templates.Where(t => t.Id.EndsWith("+gfx", StringComparison.Ordinal)).Select(t => t.Id).ToArray();
                    var expected = PortableGameTemplate.GraphicsAvailable(platformId, hardware.Id);
                    Assert.True(expected == graphical.Length > 0, $"{platformId}/{hardware.Id}: backend={expected}, listed={graphical.Length}");
                }
            }
        }

        Assert.True(PortableGameTemplate.GraphicsTemplates.Count >= 18);
        Assert.All(PortableGameTemplate.GraphicsTemplates, t => Assert.EndsWith(" (graphics)", t.DisplayName));
    }

    [Fact]
    public void GraphicalProjectsAreBuiltWithTheGraphicsDefine()
    {
        Touch(".local-tools", "cc65", "bin", "cl65.exe");
        Touch("src", "main.c");
        Touch("src", "retro_game_cc65.c");
        var text = SourceBuildPlan.Create("c64", "c64-pal", "Depot", _root, _root, _ => null);
        Assert.DoesNotContain("-DRETRO_GRAPHICS=1", text.Steps[0].Arguments);

        File.Delete(Path.Combine(_root, "src", "retro_game_cc65.c"));
        Touch("src", "retro_gfx_c64.c");
        var graphics = SourceBuildPlan.Create("c64", "c64-pal", "Depot", _root, _root, _ => null);
        Assert.Contains("-DRETRO_GRAPHICS=1", graphics.Steps[0].Arguments);
        Assert.Contains(Path.Combine(_root, "src", "retro_gfx_c64.c"), graphics.Steps[0].Arguments);
    }

    [Fact]
    public void MacGraphicsProjectsGetTheirOwnCMakeBuild()
    {
        var source = Path.Combine(_root, "src");
        Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "retro_game_mac.c"), "x");
        MacProjectSourceWriter.WriteStandaloneGameBuild(source, "Game");
        var text = File.ReadAllText(Path.Combine(source, "CMakeLists.txt"));
        Assert.Contains("add_application(Game main.c retro_game_mac.c)", text);
        Assert.DoesNotContain("RETRO_GRAPHICS", text);

        File.Delete(Path.Combine(source, "retro_game_mac.c"));
        File.WriteAllText(Path.Combine(source, "retro_gfx_mac.c"), "x");
        Assert.Equal("retro_gfx_mac.c", MacProjectSourceWriter.FindStandaloneBackend(source));
        MacProjectSourceWriter.WriteStandaloneGameBuild(source, "Game");
        text = File.ReadAllText(Path.Combine(source, "CMakeLists.txt"));
        Assert.Contains("add_application(Game main.c retro_gfx_mac.c)", text);
        Assert.Contains("target_compile_definitions(Game PRIVATE RETRO_GRAPHICS=1)", text);
    }
}
