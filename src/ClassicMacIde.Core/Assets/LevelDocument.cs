using System.Text.Json;

namespace ClassicMacIde.Core.Assets;

public enum LevelEncoding { StringRows, Bytes }

[Flags]
public enum LevelCollision : byte { None = 0, Solid = 1, Ladder = 2, Hazard = 4, Door = 8 }

public sealed record LevelTile(string Name, byte Value, int Art = -1, bool Solid = false, bool Collectible = false);

public sealed record LevelObject(string Kind, int X, int Y, byte? Symbol = null, bool PlayerStart = false, bool Start = false,
    Dictionary<string, string>? Properties = null);

/// <summary>Row-major tile, collision and object data for a grid level.</summary>
public sealed class LevelDocument
{
    public const int CurrentVersion = 1;
    public const string FileExtension = ".cmlevel";
    public const int MaximumDimension = 256;
    public const int MaximumCells = 65535;

    public int Version { get; set; } = CurrentVersion;
    public string Name { get; set; } = "level";
    public int Order { get; set; }
    public string ArrayName { get; set; } = "level_rows";
    public int Width { get; set; } = 16;
    public int Height { get; set; } = 12;
    public int TileWidth { get; set; } = 8;
    public int TileHeight { get; set; } = 8;
    public string TileSet { get; set; } = "";
    public string Music { get; set; } = "";
    public LevelEncoding Encoding { get; set; }
    public bool GridValidation { get; set; }
    public List<LevelTile> Tiles { get; set; } = [new("floor", (byte)' ', 0)];
    public byte[] Cells { get; set; } = new byte[16 * 12];
    public byte[] Foreground { get; set; } = [];
    public byte[] Collision { get; set; } = [];
    public List<LevelObject> Objects { get; set; } = [];

    public string ToJson() => JsonSerializer.Serialize(this, GameAssetJson.CamelCaseOptions);

    public static LevelDocument FromJson(string json) =>
        GameAssetJson.Read<LevelDocument>(json, "level", d => d.Version, CurrentVersion);

    public static LevelDocument Load(string path) => FromJson(File.ReadAllText(path));

    public void Save(string path) => File.WriteAllText(path, ToJson());

    public static LevelDocument Sample() => new();

    public static bool FitsDimensions(int width, int height) =>
        width is >= 1 and <= MaximumDimension && height is >= 1 and <= MaximumDimension && width * height <= MaximumCells;

    public void Resize(int width, int height, int offsetX = 0, int offsetY = 0)
    {
        if (!FitsDimensions(width, height)) throw new ArgumentOutOfRangeException(nameof(width), "Invalid level dimensions.");
        Cells = ResizeLayer(Cells, 0);
        Foreground = ResizeLayer(Foreground, 255);
        Collision = ResizeLayer(Collision, 0);
        Objects = Objects.Select(o => o with { X = o.X + offsetX, Y = o.Y + offsetY })
            .Where(o => o.X >= 0 && o.Y >= 0 && o.X < width && o.Y < height).ToList();
        Width = width;
        Height = height;

        byte[] ResizeLayer(byte[] layer, byte blank)
        {
            if (layer.Length == 0) return [];
            var resized = new byte[width * height];
            Array.Fill(resized, blank);
            for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var left = x + offsetX;
                var top = y + offsetY;
                if (left >= 0 && top >= 0 && left < width && top < height)
                    resized[top * width + left] = layer[y * Width + x];
            }
            return resized;
        }
    }

    /// <summary>Updates artwork references while preserving cell IDs and the C values used by the engine.</summary>
    public void RemapArt(IReadOnlyList<int> indexes)
    {
        for (var i = 0; i < Tiles.Count; i++)
        {
            var tile = Tiles[i];
            if (tile.Art >= 0 && tile.Art < indexes.Count)
                Tiles[i] = tile with { Art = indexes[tile.Art] };
        }
    }

    /// <summary>C storage including NULs, row pointers and the five bytes of each object record.</summary>
    public int StaticBytes(string platformId)
    {
        var rowPointer = platformId is "mac" or "amiga" or "atari-st" or "archimedes" or "riscpc" ? 4 : 2;
        return Cells.Length + Foreground.Length + Collision.Length +
            (Encoding == LevelEncoding.StringRows ? Height * (1 + rowPointer) : 0) + Objects.Count * 5;
    }

    public IReadOnlyList<string> Validate(string? platformId = null, bool checkReachability = true)
    {
        var errors = new List<string>();
        if (Name is null || !GameAssetJson.IsIdentifier(Name)) errors.Add("The level name must be a C identifier.");
        if (ArrayName is null || !GameAssetJson.IsIdentifier(ArrayName)) errors.Add("The C array name must be a C identifier.");
        if (!FitsDimensions(Width, Height)) errors.Add($"Use dimensions 1 to {MaximumDimension} and at most {MaximumCells} cells.");
        if (TileWidth is < 1 or > 64 || TileHeight is < 1 or > 64) errors.Add("Tile dimensions must be 1 to 64 pixels.");
        if (!Enum.IsDefined(Encoding)) errors.Add("Unknown C encoding.");
        if (Cells is null || Tiles is null || Foreground is null || Collision is null || Objects is null)
        {
            errors.Add("A level is missing its tiles, cells or layers.");
            return errors;
        }
        if (errors.Count != 0) return errors;
        var count = Width * Height;
        if (Cells.Length != count || Foreground.Length != 0 && Foreground.Length != count ||
            Collision.Length != 0 && Collision.Length != count)
            errors.Add("Each enabled layer must contain width x height cells.");
        if (Tiles.Count is < 1 or > 256 || Tiles.Any(tile => tile is null) ||
            Tiles.Select(tile => tile.Value).Distinct().Count() != Tiles.Count)
            errors.Add("Use 1 to 256 tiles with unique C values.");
        else
            for (var i = 0; i < Tiles.Count; i++)
                if (string.IsNullOrWhiteSpace(Tiles[i].Name) || Tiles[i].Art is < -1 or > ushort.MaxValue)
                    errors.Add($"Tile {i}: expected a name and an art index from -1 to 65535.");
        if (Array.FindIndex(Cells, cell => cell >= Tiles.Count) is var invalid && invalid >= 0)
            errors.Add($"Tile layer cell {invalid}: missing tile definition.");
        if (Array.FindIndex(Foreground, cell => cell != 255 && cell >= Tiles.Count) is var foreground && foreground >= 0)
            errors.Add($"Foreground cell {foreground}: missing tile definition.");
        if (Array.FindIndex(Collision, cell => cell > 15) is var collision && collision >= 0)
            errors.Add($"Collision cell {collision}: invalid flags (expected 0 to 15).");

        var symbols = new HashSet<(int, int)>();
        for (var i = 0; i < Objects.Count; i++)
        {
            var obj = Objects[i];
            if (obj is null || obj.Kind is null || !GameAssetJson.IsIdentifier(obj.Kind) ||
                obj.X < 0 || obj.Y < 0 || obj.X >= Width || obj.Y >= Height)
                errors.Add($"Object {i}: expected a C identifier and a position within the level.");
            else if (obj.Symbol is not null && !symbols.Add((obj.X, obj.Y)))
                errors.Add($"Object {i}: another C symbol already occupies this cell.");
        }

        EditorAssetExport.CheckBudget(errors, StaticBytes(platformId ?? "mac"), platformId);
        if (errors.Count == 0 && GridValidation && checkReachability) ValidateGrid(errors);
        return errors;
    }

    private void ValidateGrid(List<string> errors)
    {
        var starts = Objects.Where(obj => obj.PlayerStart).ToArray();
        if (starts.Length != 1) errors.Add("Place exactly one player start.");
        foreach (var obj in Objects.Where(obj => obj.PlayerStart || obj.Start))
            if (IsWall(obj.Y * Width + obj.X))
                errors.Add($"{obj.Kind} start ({obj.X}, {obj.Y}) is inside a wall.");
        if (starts.Length != 1) return;
        var index = starts[0].Y * Width + starts[0].X;
        if (IsWall(index)) return;

        var seen = new bool[Cells.Length];
        var queue = new Queue<int>();
        Visit(index);
        while (queue.TryDequeue(out var cell))
        {
            if (cell % Width > 0) Visit(cell - 1);
            if (cell % Width + 1 < Width) Visit(cell + 1);
            if (cell >= Width) Visit(cell - Width);
            if (cell + Width < Cells.Length) Visit(cell + Width);
        }

        var unreachable = Enumerable.Range(0, Cells.Length).Where(i => !seen[i] && Tiles[Cells[i]].Collectible).ToArray();
        if (unreachable.Length != 0)
            errors.Add($"{unreachable.Length} unreachable collectibles. First at ({unreachable[0] % Width}, {unreachable[0] / Width}).");

        bool IsWall(int cell) => Tiles[Cells[cell]].Solid ||
            (Collision.Length != 0 && (Collision[cell] & (byte)LevelCollision.Solid) != 0);
        void Visit(int cell)
        {
            if (seen[cell] || IsWall(cell)) return;
            seen[cell] = true;
            queue.Enqueue(cell);
        }
    }
}
