using ClassicMacIde.Core.Platforms.Toolchains;
using Xunit;

namespace ClassicMacIde.Core.Tests.Dos;

public sealed class Cpm1581DataDiskTests
{
    [Fact]
    public void WritesDirectoryEntryAndLinearBlocksAfterFourTracks()
    {
        var data = Enumerable.Range(0, 5000).Select(i => (byte)i).ToArray();
        var image = Cpm1581DataDisk.Build([("hello.com", data)]);

        Assert.Equal(Cpm1581DataDisk.ImageSize, image.Length);
        Assert.Equal(0xE5, image[0]);
        var entry = Cpm1581DataDisk.FirstByte;
        Assert.Equal(0, image[entry]);
        Assert.Equal("HELLO   COM", System.Text.Encoding.ASCII.GetString(image, entry + 1, 11));
        Assert.Equal(40, image[entry + 15]);                       // 5000 bytes = 40 records
        Assert.Equal([2, 3, 4], image.Skip(entry + 16).Take(3).Select(b => (int)b));
        Assert.Equal(0xE5, image[entry + 32]);                      // next directory slot is empty
        Assert.Equal(data[..16], image.Skip(Cpm1581DataDisk.FirstByte + 2 * 2048).Take(16));
        Assert.Equal(0, image[Cpm1581DataDisk.FirstByte + 2 * 2048 + 5000]);
    }

    [Fact]
    public void LargeFileUsesTwoExtentsPerEntryAndMoreEntries()
    {
        var image = Cpm1581DataDisk.Build([("BIG.DAT", new byte[40 * 1024])]);
        var first = Cpm1581DataDisk.FirstByte;
        Assert.Equal(1, image[first + 12]);                         // second 16K extent of the first entry
        Assert.Equal(128, image[first + 15]);
        var second = first + 32;
        Assert.Equal(2, image[second + 12]);
        Assert.Equal(64, image[second + 15]);
        Assert.Equal(18, image[second + 16]);                       // blocks 2..17 in the first entry, 18.. in the next
    }

    [Fact]
    public void RejectsBadNamesAndOverflow()
    {
        Assert.Throws<ArgumentException>(() => Cpm1581DataDisk.Build([("toolongname.com", new byte[1])]));
        Assert.Throws<IOException>(() => Cpm1581DataDisk.Build([("A.DAT", new byte[600 * 1024])]));
    }

    [Fact]
    public void MatchesTheDiskImageThatRanOnTheC128WhenAvailable()
    {
        var root = AppContext.BaseDirectory;
        while (root is not null && !Directory.Exists(Path.Combine(root, ".local-tools"))) root = Path.GetDirectoryName(root);
        if (root is null) return;
        var demo = Path.Combine(root, ".local-tools", "cpm128", "demo");
        var reference = Path.Combine(demo, "b3.d81");
        var asm = Path.Combine(demo, "asmhello.com");
        var hello = Path.Combine(demo, "hello.com");
        if (!File.Exists(reference) || !File.Exists(asm) || !File.Exists(hello)) return;

        var image = Cpm1581DataDisk.Build([("ASMHELLO.COM", File.ReadAllBytes(asm)), ("HELLO.COM", File.ReadAllBytes(hello))]);
        var expected = File.ReadAllBytes(reference);
        // cpmtools stores the last-record byte count in byte 13 of each entry; CP/M itself leaves it 0.
        for (var slot = 0; slot < 2; slot++) expected[Cpm1581DataDisk.FirstByte + slot * 32 + 13] = 0;
        var length = Cpm1581DataDisk.FirstByte + 2 * 2048 + 4096;
        Assert.Equal(expected[..length], image[..length]);
    }

    [Fact]
    public void CpmPlanRunsOnC128WithSystemDiskWhenAvailable()
    {
        var root = AppContext.BaseDirectory;
        while (root is not null && !Directory.Exists(Path.Combine(root, ".local-tools"))) root = Path.GetDirectoryName(root);
        if (root is null || Z88dkToolchain.Locate(root) is null) return;
        var system = Path.Combine(Path.GetTempPath(), "cpm-sys-" + Guid.NewGuid().ToString("N") + ".d71");
        File.WriteAllBytes(system, [1]);
        var project = Path.Combine(Path.GetTempPath(), "cpm-plan-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(project, "src"));
        File.WriteAllText(Path.Combine(project, "src", "main.c"), "int main(){return 0;}");
        try
        {
            var plan = SourceBuildPlan.Create("cpm-z80", "c128-cpm", "Hello", project, root,
                name => name == "CPM128_SYSTEM_DISK" ? system : null);
            Assert.Equal("c128", plan.RunnerPlatformId);
            Assert.EndsWith("hello.d81", plan.RunPath);
            Assert.Equal(system, plan.SystemDiskPath);
        }
        finally
        {
            File.Delete(system);
            Directory.Delete(project, true);
        }
    }
}
