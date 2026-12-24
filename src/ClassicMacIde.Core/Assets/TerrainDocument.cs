using System.Text.Json;

namespace ClassicMacIde.Core.Assets;

public sealed class TerrainLight
{
    public int Angle { get; set; } = 45;
    public int Elevation { get; set; } = 40;
    public int Ambient { get; set; }
    public int BumpNoise { get; set; } = 3;
}

public sealed class TerrainRules
{
    public int SandBand { get; set; } = 4;
    public int GrassMaxSlope { get; set; } = 6;
    public int RockMinSlope { get; set; } = 14;
}

public sealed class TerrainObject
{
    public string Type { get; set; } = "target";
    public int X { get; set; }
    public int Y { get; set; }
}

/// <summary>A height-field landscape (<c>.cmterrain</c>, JSON): heights, painted materials, light, water and objects.</summary>
public sealed class TerrainDocument
{
    public const int CurrentVersion = 1;
    public const string FileExtension = ".cmterrain";

    /// <summary>Object types, in the order of the game's codes (1 = start).</summary>
    public static readonly string[] ObjectTypes = ["start", "extraction", "target", "drone", "ammo", "health", "boost"];

    /// <summary>Material names; the index is the code (0 = derived from height and slope).</summary>
    public static readonly string[] MaterialNames = ["auto", "water", "sand", "soil", "grass", "rock", "snow"];

    public int Version { get; set; } = CurrentVersion;
    public int Size { get; set; } = 128;
    public int WaterLevel { get; set; } = 60;
    public int SnowLine { get; set; } = 200;
    public int WadeDepth { get; set; } = 6;
    public TerrainLight Light { get; set; } = new();
    public byte[] Heights { get; set; } = [];
    public byte[] Materials { get; set; } = [];
    public TerrainRules Rules { get; set; } = new();
    public string Palette { get; set; } = "ridge.cmspal";
    public List<TerrainObject> Objects { get; set; } = [];
    public int Seed { get; set; } = 1234;

    public static TerrainDocument Create(int size, int height = 80) => new()
    {
        Size = size,
        Heights = Enumerable.Repeat((byte)height, size * size).ToArray(),
        Materials = new byte[size * size],
    };

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (Size is not (64 or 128 or 256)) { errors.Add("The size must be 64, 128 or 256."); }
        else if (Heights.Length != Size * Size || Materials.Length != Size * Size) { errors.Add("Heights and materials must hold size x size bytes."); }
        if (Materials.Any(m => m >= MaterialNames.Length)) { errors.Add("Unknown material code."); }
        if (WaterLevel is < 0 or > 255 || SnowLine is < 0 or > 255) { errors.Add("Water level and snow line must be 0 to 255."); }
        if (WadeDepth is < 0 or > 255) { errors.Add("Wade depth must be 0 to 255."); }
        if (Objects.Any(o => !ObjectTypes.Contains(o.Type) || o.X < 0 || o.Y < 0 || o.X >= Size || o.Y >= Size)) { errors.Add("An object has an unknown type or lies off the map."); }
        return errors;
    }

    public string ToJson() => JsonSerializer.Serialize(this, GameAssetJson.CamelCaseOptions);

    public static TerrainDocument FromJson(string json)
    {
        var document = GameAssetJson.Read<TerrainDocument>(json, "terrain", d => d.Version, CurrentVersion);
        var errors = document.Validate();
        return errors.Count == 0 ? document : throw new InvalidDataException(errors[0]);
    }

    public static TerrainDocument Load(string path) => FromJson(File.ReadAllText(path));

    public void Save(string path) => File.WriteAllText(path, ToJson());
}
