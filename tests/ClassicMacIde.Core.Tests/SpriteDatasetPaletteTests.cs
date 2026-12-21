using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.Core.Tests;

public sealed class SpriteDatasetPaletteTests
{
    private static SpriteDataset Sample()
    {
        var dataset = new SpriteDataset { PlatformId = "amiga" };
        dataset.Palette.AddRange(Enumerable.Range(0, 4).Select(i => new ClassicMacRgbColor((byte)(i * 85), 0, 0)));
        var sprite = new DatasetSprite("hero", 8, 4, "indexed-4", 4);
        sprite.AddFrame().Set(1, 2, 3);
        sprite.AddFrame().Set(7, 3, 2);
        sprite.Animations.Add(new SpriteAnimation("walk", [new(0, 100), new(1, 150)]));
        dataset.Sprites.Add(sprite);
        dataset.Sprites.Add(new DatasetSprite("empty", 4, 4, "indexed-4", 4));
        return dataset;
    }

    [Fact]
    public void DatasetRoundTrips()
    {
        var copy = SpriteDataset.FromJson(Sample().ToJson());
        Assert.Equal("amiga", copy.PlatformId);
        Assert.Equal(4, copy.Palette.Count);
        Assert.Equal(2, copy.Sprites.Count);
        var hero = copy.Sprites[0];
        Assert.Equal(2, hero.Frames.Count);
        Assert.Equal(3, hero.Frames[0].Get(1, 2));
        Assert.Equal(2, hero.Frames[1].Get(7, 3));
        Assert.Equal(150, hero.Animations[0].Steps[1].DurationMs);
        Assert.Equal(Sample().ToJson(), copy.ToJson());
    }

    [Fact]
    public void ValidationRejectsBadData()
    {
        var dataset = Sample();
        dataset.Sprites[0].Animations.Add(new SpriteAnimation("bad", [new(5, 10)]));
        Assert.Throws<InvalidDataException>(dataset.ToJson);

        var dup = Sample();
        dup.Sprites[1].Name = "hero";
        Assert.Throws<InvalidDataException>(dup.ToJson);

        Assert.Throws<InvalidDataException>(() => SpriteDataset.FromJson(Sample().ToJson().Replace("\"version\": 1", "\"version\": 99")));
        Assert.Throws<InvalidDataException>(() => SpriteDataset.FromJson("not json"));
    }

    [Theory]
    [InlineData("c64", PaletteKind.Fixed, false)]
    [InlineData("apple2", PaletteKind.Fixed, false)]
    [InlineData("mda", PaletteKind.None, false)]
    [InlineData("hercules", PaletteKind.None, false)]
    [InlineData("cga", PaletteKind.SelectableOnly, false)]
    [InlineData("ega", PaletteKind.SelectableSubset, true)]
    [InlineData("vga", PaletteKind.CustomClut, true)]
    [InlineData("amiga-ocs", PaletteKind.CustomClut, true)]
    [InlineData("amiga-aga", PaletteKind.CustomClut, true)]
    [InlineData("mac", PaletteKind.CustomClut, true)]
    public void CapabilitiesTable(string mode, PaletteKind kind, bool editable)
    {
        var caps = PaletteCapabilities.For("x", mode);
        Assert.Equal(kind, caps.Kind);
        Assert.Equal(editable, caps.CanEditColors);
    }

    [Fact]
    public void PlatformDefaultsAndEditorVisibility()
    {
        Assert.Equal(32, PaletteCapabilities.For("amiga").EntryCount);
        Assert.Equal(256, PaletteCapabilities.For("amiga", "amiga-aga").EntryCount);
        Assert.True(PaletteCapabilities.For("amiga").PerScanline);
        Assert.False(PlatformEditors.For("c64").Palette);
        Assert.True(PlatformEditors.For("amiga").Palette);
        Assert.True(PlatformEditors.For("dos-x86").Palette);
        Assert.False(PlatformEditors.For("cpm-z80").Palette);
    }

    [Fact]
    public void QuantisationToAmigaTwelveBitAndBack()
    {
        var amiga = PaletteCapabilities.For("amiga");
        Assert.Equal(15, amiga.Quantize(255));
        Assert.Equal(0, amiga.Quantize(0));
        Assert.Equal(255, amiga.Expand(15));
        Assert.Equal(0x11, amiga.Expand(1));
        var snapped = amiga.Snap(new ClassicMacRgbColor(250, 130, 3));
        Assert.Equal(new ClassicMacRgbColor(255, 136, 0), snapped);
        Assert.Equal(snapped, amiga.Snap(snapped));

        var bytes = PaletteCapabilities.ToAmigaColorBytes([new(255, 0, 0), new(0x11, 0x22, 0x33)]);
        Assert.Equal(new byte[] { 0x0F, 0x00, 0x01, 0x23 }, bytes);
        Assert.Equal(new ClassicMacRgbColor(0x11, 0x22, 0x33), PaletteCapabilities.FromAmigaColorBytes(bytes)[1]);
    }

    [Fact]
    public void VgaAndMacNativeBytesRoundTrip()
    {
        var dac = PaletteCapabilities.ToVgaDacBytes([new(255, 0, 128)]);
        Assert.Equal(63, dac[0]);
        Assert.Equal(0, dac[1]);
        Assert.Equal(32, dac[2]);
        Assert.Equal(255, PaletteCapabilities.FromVgaDacBytes(dac)[0].Red);

        var clut = PaletteCapabilities.ToMacClut([new(1, 2, 3), new(255, 128, 0)]);
        var back = PaletteCapabilities.FromMacClut(clut);
        Assert.Equal(2, back.Count);
        Assert.Equal(new ClassicMacRgbColor(255, 128, 0), back[1]);
    }

    [Fact]
    public void PaletteDocumentRoundTripsQuantised()
    {
        var doc = new PaletteDocument("amiga", "amiga-ocs", [new(250, 130, 3)]);
        var copy = PaletteDocument.FromJson(doc.ToJson());
        Assert.Equal(new ClassicMacRgbColor(255, 136, 0), copy.Colors[0]);
        Assert.Equal("amiga-ocs", copy.ModeId);
    }
}
