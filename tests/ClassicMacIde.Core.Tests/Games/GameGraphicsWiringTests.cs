using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;
using ClassicMacIde.Core.Sound;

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

        Assert.Equal(24, PortableGameTemplate.GraphicsTemplates.Count);
        Assert.Equal(24, PortableGameTemplate.GraphicsTemplates.Select(template => template.Id).Distinct().Count());
        Assert.All(PortableGameTemplate.GraphicsTemplates, t => Assert.EndsWith(" (graphics)", t.DisplayName));
    }

    [Theory]
    [InlineData(PortableGameTemplate.BellrootId, true)]
    [InlineData(PortableGameTemplate.FloodplainId, true)]
    [InlineData(PortableGameTemplate.KilnId, false)]
    [InlineData(PortableGameTemplate.GlassId, false)]
    public void WorkshopGamesOfferGraphicsAndTextOnTheIntendedProfiles(string id, bool hasTextEdition)
    {
        var graphics = id + PortableGameTemplate.GraphicsSuffix;
        foreach (var (platform, profile) in new[]
        {
            ("mac", "mac-se-68k"), ("dos-x86", "dos-80386-vga"), ("amiga", "amiga-1200"),
            ("c64", "c64-pal"), ("apple2", AppleGraphics.Enhanced128Id),
        })
            Assert.Contains(ExampleGames.For(platform, profile), example => example.TemplateId == graphics);
        Assert.DoesNotContain(ExampleGames.For("apple2", "apple-iie"), example => example.TemplateId == graphics);
        Assert.DoesNotContain(ExampleGames.For("cpm-z80"), example => example.TemplateId == graphics);
        Assert.Equal(hasTextEdition, ExampleGames.For("apple2", "apple-iie").Any(example => example.TemplateId == id));
        Assert.Equal(hasTextEdition, ExampleGames.For("cpm-z80").Any(example => example.TemplateId == id));
    }

    [Fact]
    public void BuildRegeneratesWorkshopSoundFromTheSavedScore()
    {
        ExampleGames.Create("mac", "bellroot-caravan+gfx", _root);
        var source = Path.Combine(_root, "src");
        var header = Path.Combine(source, GameSoundExporter.FileName);
        var initial = File.ReadAllText(header);
        var path = Path.Combine(_root, "assets", "sound", "bellroot.cmsound");
        var score = SoundProject.Load(path);
        score.Patterns[0].Channels[0][0].Pitch += 2;
        score.Save(path);
        Assert.Contains(GameSoundExporter.FileName, MacProjectSourceWriter.WriteStandaloneGameBuild(source, "Game"));
        Assert.NotEqual(initial, File.ReadAllText(header));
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
        Assert.Contains("-Or", graphics.Steps[0].Arguments);
        Assert.DoesNotContain("-DRETRO_FPS=1", graphics.Steps[0].Arguments);
        Assert.DoesNotContain("-DRETRO_C64_SPANS=1", graphics.Steps[0].Arguments);
        Assert.Contains(Path.Combine(_root, "src", "retro_gfx_c64.c"), graphics.Steps[0].Arguments);
        var instrumented = SourceBuildPlan.Create("c64", "c64-pal", "Depot", _root, _root,
            key => key is "RETRO_FPS" or "RETRO_C64_SPANS" ? "1" : null);
        Assert.Contains("-DRETRO_FPS=1", instrumented.Steps[0].Arguments);
        Assert.Contains("-DRETRO_C64_SPANS=1", instrumented.Steps[0].Arguments);
    }

    [Theory]
    [InlineData("retro_gfx_mac.c", true)]
    [InlineData("retro_gfx_dos.c", true)]
    [InlineData("retro_gfx_amiga.c", true)]
    [InlineData("retro_gfx_apple2.c", true)]
    [InlineData("retro_gfx_c64.c", false)]
    public void BackendHeadersShipWithGraphicalTemplates(string backend, bool dirtyCopy)
    {
        var sources = PortableGameTemplate.ReadSourceFiles(backend, PortableGameTemplate.PuzzleId + PortableGameTemplate.GraphicsSuffix);
        Assert.Equal(dirtyCopy, sources.ContainsKey("retro_gfx_dirty.h"));
        Assert.Contains("retro_gfx_fps.h", sources.Keys);
        Assert.Contains("retro_gfx_fps.h", sources[backend]);
    }

    [Fact]
    public void AppleAuxCacheAndAmigaBlitAreOptIn()
    {
        var cc65 = new Cc65Toolchain(_root);
        var enhanced = cc65.CreateBuild("apple2enh", ["retro_gfx_apple2.c"], "game", _root, true, "apple.cfg");
        Assert.DoesNotContain("-DRETRO_A2_AUX_SPRITES=1", enhanced.Arguments);
        var auxiliary = cc65.CreateBuild("apple2enh", ["retro_gfx_apple2.c"], "game", _root, true, "apple.cfg", auxSprites: true);
        Assert.Contains("-DRETRO_A2_AUX_SPRITES=1", auxiliary.Arguments);
        var singlePage = cc65.CreateBuild("apple2", ["retro_gfx_apple2.c"], "game", _root, true, auxSprites: true);
        Assert.DoesNotContain("-DRETRO_A2_AUX_SPRITES=1", singlePage.Arguments);

        var amiga = new AmigaGccToolchain("~/amiga/opt");
        var reference = amiga.CreateBuild(["retro_gfx_amiga.c"], "game", _root, graphics: true);
        Assert.DoesNotContain("RETRO_ASM_AMIGA_BLIT", reference.Arguments[^1]);
        var blitter = amiga.CreateBuild(["retro_gfx_amiga.c"], "game", _root, graphics: true, blitterTiles: true);
        Assert.Contains("-DRETRO_ASM_AMIGA_BLIT=1", blitter.Arguments[^1]);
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
        Assert.Contains("target_compile_definitions(Game PRIVATE RETRO_GRAPHICS=1 RETRO_GFX_CELL_DIFF=1)", text);
        Assert.Contains("option(RETRO_MAC_MONO_BUFFER \"Draw into a packed 1-bit game buffer\" OFF)", text);
        Assert.Contains("option(RETRO_ASM_MAC_SPAN \"Use 68000 longword stores for monochrome spans\" OFF)", text);
    }
}
