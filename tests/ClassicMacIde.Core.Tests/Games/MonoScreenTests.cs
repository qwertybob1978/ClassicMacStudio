using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Tests.Games;

/// <summary>The native 1-bit screens of the games with their own art, rendered by the host backend. Set CMS_RENDER_OUT to keep the pictures.</summary>
public sealed class MonoScreenTests
{
    [GameHostFact]
    public void GamesUseTheWholeNativeScreenWithTheirOwnArt()
    {
        // Game and the keys that bring up its playing screen.
        foreach (var (game, keys) in new[]
        {
            ("depot-shift", ".."), ("cellar-chase", "........"), ("flip-fields", "1..."), ("twentyone-table", " .. ........................................."), ("lucky-reels", " . ........................"),
            ("watershed-strategy", "1......."),
            ("harbor-management", "1......."),
            ("metro-planner", "1 .........."),
            ("bellroot-caravan", "........"),
            ("floodplain-signals", "........"),
            ("glass-archive", "........"),
            ("kiln-circuit", "e.............................."),
            ("ember-ledges", "1....... ........"),
            ("starfall-guard", "1.......   .........."),
            ("canyon-strike", "1....... ............."),
            ("torchlight-crypt", "1....... ...."),
            ("comet-courier", "1....... ..........."),
            ("orbit-pinball", "1....... ...."),
            ("touchline-football", "1....... .........."),
            ("vector-arena", "......"),
            ("pong-duel", " .........."),
            ("crypt-delve", "......"),
            ("sunset-circuit", "1....... w........................................................................................................."),
        })
        {
            foreach (var (mode, width, height) in new[] { (1, 512, 342), (2, 720, 348) })
            {
                var directory = Directory.CreateTempSubdirectory("mono-").FullName;
                try
                {
                    var exe = GameHost.Build(game, directory, "-DRETRO_HOST_MONO=" + mode);
                    var png = Path.Combine(directory, "screen.png");
                    var state = GameHost.Play(exe, keys, png);
                    Assert.True(state["mono_missing"] == "0", $"{game}: {state["mono_missing"]} cells without a picture");
                    var bytes = File.ReadAllBytes(png);
                    Assert.Equal(width, bytes[16] << 24 | bytes[17] << 16 | bytes[18] << 8 | bytes[19]);
                    Assert.Equal(height, bytes[20] << 24 | bytes[21] << 16 | bytes[22] << 8 | bytes[23]);
                    if (Environment.GetEnvironmentVariable("CMS_RENDER_OUT") is { } keep)
                        File.Copy(png, Path.Combine(keep, $"{game}-{width}.png"), overwrite: true);
                }
                finally
                {
                    Directory.Delete(directory, recursive: true);
                }
            }
        }
    }

    [Fact]
    public void ProjectsCarryBothPictureSetsAndTheExportedHeader()
    {
        foreach (var backend in new[] { "retro_gfx_dos.c", "retro_gfx_mac.c" })
        {
            var sources = PortableGameTemplate.ReadSourceFiles(backend, "depot-shift" + PortableGameTemplate.GraphicsSuffix);
            Assert.Contains("depot_mac.cmsprites", sources.Keys);
            Assert.Contains("depot_herc.cmsprites", sources.Keys);
            Assert.Contains("static void mono_art_register(void)", sources["mono_art.h"]);
        }

        Assert.DoesNotContain("mono_art.h", PortableGameTemplate.ReadSourceFiles("retro_gfx_amiga.c", "depot-shift" + PortableGameTemplate.GraphicsSuffix).Keys);
    }
}
