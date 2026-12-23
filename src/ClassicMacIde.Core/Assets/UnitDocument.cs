
using System.Text.Json;

namespace ClassicMacIde.Core.Assets;

public sealed class UnitLayer
{
    public string Sprite { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
}

public sealed class UnitBlueprint
{
    public string Id { get; set; } = "unit";
    public string DataRef { get; set; } = "";
    public int Width { get; set; } = 1;
    public int Height { get; set; } = 1;
    public int Members { get; set; } = 1;
    public List<UnitLayer> Layers { get; set; } = [];
}

public sealed class UnitDocument
{
    public const string FileExtension = ".cmunit";
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;
    public string SpriteSet { get; set; } = "mars.cmsprites";

    /// <summary>Pixels per footprint cell: 8 for the colour editions, 16 for the native 1-bit editions.</summary>
    public int CellSize { get; set; } = 8;
    public List<UnitBlueprint> Units { get; set; } = [];

    public string ToJson() => JsonSerializer.Serialize(this, GameAssetJson.CamelCaseOptions);
    public static UnitDocument FromJson(string json) => GameAssetJson.Read<UnitDocument>(json, "unit", d => d.Version, CurrentVersion);
    public static UnitDocument Load(string path) => FromJson(File.ReadAllText(path));
    public void Save(string path) => File.WriteAllText(path, ToJson());

    public IReadOnlyList<string> Validate(SpriteDataset? sprites = null)
    {
        if (Units is null || Units.Count is < 1 or > 64 || Units.Any(u => u is null))
            return ["Use 1 to 64 unit definitions."];
        if (CellSize is not (8 or 16)) return ["Use a cell size of 8 or 16 pixels."];
        var errors = new List<string>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var u in Units)
        {
            if (!GameAssetJson.IsIdentifier(u.Id) || !ids.Add(u.Id)) errors.Add($"Unit '{u.Id}' needs a unique identifier.");
            if (u.Width is < 1 or > 3 || u.Height is < 1 or > 3 || u.Members is < 1 or > 3)
                errors.Add($"{u.Id}: footprint and squad size must be between 1 and 3.");
            if (u.Layers is null || u.Layers.Count is < 1 or > 8 || u.Layers.Any(l => l is null ||
                l.X is < -24 or > 24 || l.Y is < -24 or > 24 ||
                !GameAssetJson.IsIdentifier(l.Sprite) || sprites is not null && !sprites.Sprites.Any(s => s.Name == l.Sprite)))
                errors.Add($"{u.Id}: use 1 to 8 valid sprite layers with offsets from -24 to 24.");
        }
        return errors;
    }

    /// <summary>Composites the named sprite layers with palette index zero transparent.</summary>
    public IndexedBitmap Compose(UnitBlueprint unit, SpriteDataset sprites, int frame = 0)
    {
        var pixels = new IndexedBitmap(unit.Width * CellSize, unit.Height * CellSize, 16);
        foreach (var layer in unit.Layers)
        {
            if (sprites.Sprites.FirstOrDefault(s => s.Name == layer.Sprite) is not { Frames.Count: > 0 } sprite) continue;
            var bitmap = sprite.Frames[frame % sprite.Frames.Count];
            for (var y = 0; y < bitmap.Height; y++)
            for (var x = 0; x < bitmap.Width; x++)
            {
                var targetX = x + layer.X;
                var targetY = y + layer.Y;
                var ink = bitmap.Get(x, y);
                if (ink is > 0 and < 16 && targetX >= 0 && targetY >= 0 && targetX < pixels.Width && targetY < pixels.Height)
                    pixels.Set(targetX, targetY, ink);
            }
        }
        return pixels;
    }
}
