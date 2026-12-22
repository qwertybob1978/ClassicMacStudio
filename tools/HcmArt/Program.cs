using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Assets;

// hcm-art <catalog.json> <cache-folder> <out.cmsprites>
// Reads every photo named in the catalog from the local scrape cache (file name = first 12 hex digits of the SHA-256 of
// the URL plus the extension), places it on the canvas, builds one 256-colour palette and writes the reduced pictures as
// a sprite dataset. The cache is never committed; the output is the only artwork that is.
if (args.Length != 3)
{
    Console.Error.WriteLine("usage: hcm-art <catalog.json> <cache-folder> <out.cmsprites>");
    return 2;
}

var catalog = JsonDocument.Parse(File.ReadAllText(args[0])).RootElement;
var width = catalog.GetProperty("canvas").GetProperty("width").GetInt32();
var height = catalog.GetProperty("canvas").GetProperty("height").GetInt32();
var backdrop = ClassicMacRgbColor.Parse(catalog.GetProperty("backdrop").GetString());
var placed = new List<(string Id, RgbImage Image)>();
foreach (var item in catalog.GetProperty("pictures").EnumerateArray())
{
    var url = item.GetProperty("source").GetString()!;
    var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url))).ToLowerInvariant()[..12];
    var file = Path.Combine(args[1], hash + Path.GetExtension(new Uri(url).AbsolutePath));
    if (!File.Exists(file)) { Console.Error.WriteLine("missing in cache: " + url); return 1; }
    var decoder = BitmapDecoder.Create(new Uri(Path.GetFullPath(file)), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
    var frame = new FormatConvertedBitmap(decoder.Frames[0], PixelFormats.Bgra32, null, 0);
    var stride = frame.PixelWidth * 4;
    var bgra = new byte[stride * frame.PixelHeight];
    frame.CopyPixels(bgra, stride, 0);
    var source = new RgbImage(frame.PixelWidth, frame.PixelHeight);
    for (var i = 0; i < frame.PixelWidth * frame.PixelHeight; i++)
    {
        // Composite on white so transparent studio shots cut out like the white ones.
        var a = bgra[i * 4 + 3];
        for (var c = 0; c < 3; c++) source.Rgb[i * 3 + c] = (byte)((bgra[i * 4 + 2 - c] * a + 255 * (255 - a)) / 255);
    }

    var fit = item.GetProperty("fit").GetString() == "cover" ? PhotoFit.Cover : PhotoFit.CutOut;
    var cropX = item.TryGetProperty("cropX", out var x) ? x.GetDouble() : 0.5;
    var cropY = item.TryGetProperty("cropY", out var y) ? y.GetDouble() : 0.5;
    placed.Add((item.GetProperty("id").GetString()!, PhotoArt.Place(source, width, height, fit, backdrop, cropX, cropY)));
}

var palette = PhotoArt.MedianCut(placed.Select(p => p.Image), 256, [backdrop]);
var dataset = new SpriteDataset { PlatformId = "generic" };
dataset.Palette.AddRange(palette);
foreach (var (id, image) in placed)
{
    var sprite = new DatasetSprite(id, width, height, "indexed-256", 256);
    var frame = sprite.AddFrame();
    var indexes = PhotoArt.Remap(image, palette, false);
    for (var i = 0; i < indexes.Length; i++) frame.Set(i % width, i / width, indexes[i]);
    dataset.Sprites.Add(sprite);
}

File.WriteAllText(args[2], dataset.ToJson());
Console.WriteLine($"wrote {dataset.Sprites.Count} pictures of {width}x{height}, {palette.Count} colours -> {args[2]}");
return 0;
