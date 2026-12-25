using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Tests.Games;

/// <summary>The native 1-bit screens of games with their own art, rendered by the host backend.</summary>
public sealed class MonoScreenTests
{
    [GameHostFact]
    public void DepotShiftUsesTheWholeNativeScreenWithItsOwnArt()
    {
        foreach (var (mode, width, height) in new[] { (1, 512, 342), (2, 720, 348) })
        {
            var directory = Directory.CreateTempSubdirectory("mono-").FullName;
            try
            {
                var exe = GameHost.Build("depot-shift", directory, "-DRETRO_HOST_MONO=" + mode);
                var png = Path.Combine(directory, "screen.png");
                GameHost.Play(exe, "..", png);
                var bytes = File.ReadAllBytes(png);
                Assert.Equal(width, bytes[16] << 24 | bytes[17] << 16 | bytes[18] << 8 | bytes[19]);
                Assert.Equal(height, bytes[20] << 24 | bytes[21] << 16 | bytes[22] << 8 | bytes[23]);
                if (Environment.GetEnvironmentVariable("CMS_RENDER_OUT") is { } keep)
                    File.Copy(png, Path.Combine(keep, mode == 1 ? "depot-mac.png" : "depot-herc.png"), overwrite: true);
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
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
            Assert.Contains("#define MONO_ART_ROW_BYTES 6", sources["mono_art.h"]);
            Assert.Contains("#define MONO_ART_ROW_BYTES 4", sources["mono_art.h"]);
        }

        Assert.DoesNotContain("mono_art.h", PortableGameTemplate.ReadSourceFiles("retro_gfx_amiga.c", "depot-shift" + PortableGameTemplate.GraphicsSuffix).Keys);
    }
}
