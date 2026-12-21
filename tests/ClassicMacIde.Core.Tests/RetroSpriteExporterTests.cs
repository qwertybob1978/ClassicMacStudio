using System.Diagnostics;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.Core.Tests;

public sealed class RetroSpriteExporterTests
{
    [Fact]
    public void AmigaAttachedSpritePairSplitsPlanesAndSetsAttachBit()
    {
        var bitmap = new IndexedBitmap(16, 2, 16);
        bitmap.Set(0, 0, 15);
        bitmap.Set(15, 0, 4);
        bitmap.Set(1, 1, 10);

        var (even, odd) = RetroSpriteExporters.ToAmigaAttachedSprites(bitmap, verticalStart: 0x2C, horizontalStart: 0x81);

        // SPRxPOS = VSTART<<8 | HSTART>>1; SPRxCTL = VSTOP<<8 | ATTACH(bit 7) | HSTART bit 0.
        Assert.Equal<ushort[]>([0x2C40, 0x2E01, 0x8000, 0x8000, 0x0000, 0x4000, 0, 0], even);
        Assert.Equal<ushort[]>([0x2C40, 0x2E81, 0x8001, 0x8000, 0x0000, 0x4000, 0, 0], odd);
    }

    [Fact]
    public void AmigaBobNonInterleavedWithMask()
    {
        var bob = RetroSpriteExporters.ToAmigaBob(BobBitmap(), planes: 2, interleaved: false, withMask: true);
        Assert.Equal(2, bob.RowBytes);
        Assert.Equal<byte>([0xC0, 0x00, 0x01, 0x00, 0xA0, 0x00, 0x00, 0x00], bob.Image);
        Assert.Equal<byte>([0xE0, 0x00, 0x01, 0x00], bob.Mask!);
    }

    [Fact]
    public void AmigaBobInterleavedReplicatesMaskPerPlaneAndAddsShiftWord()
    {
        var bob = RetroSpriteExporters.ToAmigaBob(BobBitmap(), planes: 2, interleaved: true, withMask: true);
        Assert.Equal<byte>([0xC0, 0x00, 0xA0, 0x00, 0x01, 0x00, 0x00, 0x00], bob.Image);
        Assert.Equal<byte>([0xE0, 0x00, 0xE0, 0x00, 0x01, 0x00, 0x01, 0x00], bob.Mask!);

        var shifted = RetroSpriteExporters.ToAmigaBob(BobBitmap(), planes: 2, interleaved: false, withMask: false, shiftWord: true);
        Assert.Equal(4, shifted.RowBytes);
        Assert.Null(shifted.Mask);
        Assert.Equal<byte>([0xC0, 0, 0, 0, 0x01, 0, 0, 0, 0xA0, 0, 0, 0, 0, 0, 0, 0], shifted.Image);
    }

    [Fact]
    public void AppleHiResShapeTablePacksPlotVectors()
    {
        var shape = new IndexedBitmap(2, 2, 2);
        shape.Set(0, 0, 1);
        shape.Set(1, 1, 1);

        // Vectors 101 001 | 10 (down) / 011 011 | 01 (right) / 101: plot-right, right, down, left, left, right, plot-right.
        Assert.Equal<byte>([0x01, 0x00, 0x04, 0x00, 0x8D, 0x5B, 0x05, 0x00], RetroSpriteExporters.ToAppleHiResShapeTable([shape]));

        var two = RetroSpriteExporters.ToAppleHiResShapeTable([shape, shape]);
        Assert.Equal(2, two[0]);
        Assert.Equal(6, two[2] | (two[3] << 8));
        Assert.Equal(6 + 4, two[4] | (two[5] << 8));
    }

    [Fact]
    public void AppleHiResShiftedSpriteMovesBitsAcrossBytesWithMasks()
    {
        var bitmap = new IndexedBitmap(3, 1, 2);
        bitmap.Set(0, 0, 1);
        bitmap.Set(1, 0, 1);

        var sprite = RetroSpriteExporters.ToAppleHiResShifted(bitmap);
        Assert.Equal(2, sprite.BytesPerRow);
        Assert.Equal<byte>([0x03, 0x00], sprite.Images[0]);
        Assert.Equal<byte>([0x7C, 0xFF], sprite.Masks[0]);
        Assert.Equal<byte>([0x60, 0x00], sprite.Images[5]);
        Assert.Equal<byte>([0x1F, 0xFF], sprite.Masks[5]);
        Assert.Equal<byte>([0x40, 0x01], sprite.Images[6]);
        Assert.Equal<byte>([0x3F, 0x7E], sprite.Masks[6]);
        Assert.Equal<byte>([0x83, 0x00], RetroSpriteExporters.ToAppleHiResShifted(bitmap, paletteBit: true).Images[0]);
    }

    [Fact]
    public void AppleDoubleHiResSpreadsDotsAcrossAuxAndMainBytes()
    {
        var bitmap = new IndexedBitmap(7, 1, 16);
        bitmap.Set(0, 0, 15);
        bitmap.Set(1, 0, 1);
        bitmap.Set(2, 0, 8);
        bitmap.Set(4, 0, 2);
        bitmap.Set(6, 0, 4);

        var sprite = RetroSpriteExporters.ToAppleDoubleHiRes(bitmap);
        Assert.Equal(2, sprite.BytesPerRow);
        Assert.Equal<byte>([0x1F, 0x08], sprite.Aux);
        Assert.Equal<byte>([0x10, 0x20], sprite.Main);
    }

    [Fact]
    public void GeneratedCSourceCompilesWithCc65()
    {
        var cc65 = FindCc65();
        if (cc65 is null)
        {
            return; // cc65 is a local, git-ignored tool.
        }

        var sprite = new IndexedBitmap(16, 4, 16);
        sprite.Set(2, 1, 9);
        sprite.Set(5, 2, 3);
        var mono = new IndexedBitmap(14, 4, 2);
        mono.Set(3, 1, 1);
        var source = string.Join(
            "\n",
            RetroSpriteExporters.AmigaSpriteC("hw_sprite", new IndexedBitmap(16, 4, 4), 0x2C, 0x80, attached: false),
            RetroSpriteExporters.AmigaSpriteC("att_sprite", sprite, 0x2C, 0x80, attached: true),
            RetroSpriteExporters.AmigaBobC("bob", sprite, 4, interleaved: true, withMask: true, shiftWord: true),
            RetroSpriteExporters.AppleHiResShapeTableC("shapes", [mono, mono]),
            RetroSpriteExporters.AppleHiResShiftedC("shifted", mono, paletteBit: true),
            RetroSpriteExporters.AppleDoubleHiResC("dhgr", sprite));
        Assert.Contains("#define SHIFTED_BYTES_PER_ROW 3", source);

        var directory = Directory.CreateTempSubdirectory("spritec");
        try
        {
            var input = Path.Combine(directory.FullName, "sprites.c");
            File.WriteAllText(input, source);
            var start = new ProcessStartInfo(Path.Combine(cc65.FullName, "bin", "cc65.exe"))
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = directory.FullName,
            };
            start.Environment["CC65_HOME"] = cc65.FullName;
            foreach (var argument in new[] { "-t", "apple2", "-o", Path.Combine(directory.FullName, "sprites.s"), input })
            {
                start.ArgumentList.Add(argument);
            }

            using var process = Process.Start(start)!;
            var errors = process.StandardError.ReadToEnd() + process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, errors);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private static IndexedBitmap BobBitmap()
    {
        var bitmap = new IndexedBitmap(8, 2, 4);
        bitmap.Set(0, 0, 3);
        bitmap.Set(1, 0, 1);
        bitmap.Set(2, 0, 2);
        bitmap.Set(7, 1, 1);
        return bitmap;
    }

    private static DirectoryInfo? FindCc65()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, ".local-tools", "cc65");
            if (File.Exists(Path.Combine(candidate, "bin", "cc65.exe")))
            {
                return new DirectoryInfo(candidate);
            }
        }

        var fallback = @"D:\Repository\retro\ClassicMacStudio\.local-tools\cc65";
        return File.Exists(Path.Combine(fallback, "bin", "cc65.exe")) ? new DirectoryInfo(fallback) : null;
    }
}
