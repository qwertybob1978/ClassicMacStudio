using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.Core.Tests;

public sealed class AssetExporterTests
{
    [Fact]
    public void BitmapPaintFillFlipAndJsonRoundTrip()
    {
        var bitmap = new IndexedBitmap(4, 3, 4);
        bitmap.Set(0, 0, 3);
        Assert.Equal(11, bitmap.FloodFill(1, 0, 2));
        Assert.Equal(3, bitmap.Get(0, 0));
        Assert.Equal(2, bitmap.Get(3, 2));

        var flipped = bitmap.FlipHorizontal();
        Assert.Equal(3, flipped.Get(3, 0));

        var copy = IndexedBitmap.FromJson(bitmap.ToJson());
        Assert.Equal(bitmap.ToJson(), copy.ToJson());
        Assert.Throws<ArgumentOutOfRangeException>(() => bitmap.Set(0, 0, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => bitmap.Get(4, 0));
    }

    [Fact]
    public void C64HiresSpritePacksBitsMsbFirst()
    {
        var bitmap = new IndexedBitmap(24, 21, 2);
        bitmap.Set(0, 0, 1);
        bitmap.Set(9, 0, 1);
        bitmap.Set(23, 20, 1);

        var block = AssetExporters.ToCommodore64Sprite(bitmap);

        Assert.Equal(64, block.Length);
        Assert.Equal(0x80, block[0]);
        Assert.Equal(0x40, block[1]);
        Assert.Equal(0x01, block[62]);
        Assert.Equal(0, block[63]);
    }

    [Fact]
    public void C64MulticolorSpriteUsesTwoBitsPerPixel()
    {
        var bitmap = new IndexedBitmap(12, 21, 4);
        bitmap.Set(0, 0, 3);
        bitmap.Set(1, 0, 1);
        bitmap.Set(11, 0, 2);

        var block = AssetExporters.ToCommodore64Sprite(bitmap);

        Assert.Equal(0b11_01_00_00, block[0]);
        Assert.Equal(0b10, block[2] & 0b11);
    }

    [Fact]
    public void AmigaSpriteHasControlWordsRowsAndTerminator()
    {
        var bitmap = new IndexedBitmap(16, 2, 4);
        bitmap.Set(0, 0, 3);
        bitmap.Set(15, 1, 1);

        var words = AssetExporters.ToAmigaSprite(bitmap, verticalStart: 0x2C, horizontalStart: 0x81);

        Assert.Equal(2 + (2 * 2) + 2, words.Length);
        Assert.Equal(0x2C40, words[0]);
        Assert.Equal(0x2E01, words[1]);
        Assert.Equal(0x8000, words[2]);
        Assert.Equal(0x8000, words[3]);
        Assert.Equal(0x0001, words[4]);
        Assert.Equal(0x0000, words[5]);
        Assert.Equal(0, words[^1]);
    }

    [Fact]
    public void PlanarLayoutPutsPlanesBackToBack()
    {
        var bitmap = new IndexedBitmap(16, 2, 4);
        bitmap.Set(0, 0, 1);
        bitmap.Set(0, 1, 2);

        var data = AssetExporters.ToPlanar(bitmap, planes: 2);

        Assert.Equal(8, data.Length);
        Assert.Equal(0x80, data[0]);
        Assert.Equal(0x80, data[6]);
        Assert.Equal(0, data[2]);
    }

    [Fact]
    public void CArrayAndPalettes()
    {
        Assert.Equal("const unsigned char Sprite[3] = {\n    0x01, 0x02, 0xFF,\n};\n",
            AssetExporters.ToCArray("Sprite", [1, 2, 255]));
        Assert.Throws<ArgumentException>(() => AssetExporters.ToCArray("1bad", [1]));

        var c64 = RetroPalette.For(new GraphicsProfile(320, 200, 4, PaletteModel.Fixed));
        Assert.True(c64.IsFixed);
        Assert.Equal(16, c64.Colors.Count);
        Assert.Equal(new ClassicMacRgbColor(255, 255, 255), c64.Colors[1]);
        Assert.Equal(32, RetroPalette.For(new GraphicsProfile(320, 256, 5, PaletteModel.Clut)).Colors.Count);
    }
}
