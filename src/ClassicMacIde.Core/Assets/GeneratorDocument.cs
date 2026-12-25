
using System.Text.Json;

namespace ClassicMacIde.Core.Assets;

public sealed class GeneratorTiles
{
    public int Wall { get; set; } = 1;
    public int Floor { get; set; }
    public int Door { get; set; } = 2;
    public int Stairs { get; set; } = 3;
    public int Water { get; set; } = 4;
    public int Hill { get; set; } = 5;

    internal int[] Ids() => [Wall, Floor, Door, Stairs, Water, Hill];
    internal static readonly string[] Names = ["wall", "floor", "door", "stairs", "water", "hill"];
}

public sealed class GeneratorStep
{
    public string Op { get; set; } = "rooms";
    public int Count { get; set; } = 8;
    public int MinSize { get; set; } = 3;
    public int MaxSize { get; set; } = 8;
    public int Attempts { get; set; } = 60;
    public string Style { get; set; } = "lshape";
    public bool Doors { get; set; }
    public int Depth { get; set; } = 3;
    public int MinLeaf { get; set; } = 6;
    public int Fill { get; set; } = 45;
    public int Iterations { get; set; } = 4;
    public int Birth { get; set; } = 5;
    public int Survive { get; set; } = 4;
    public string Algorithm { get; set; } = "dfs";
    public int Braid { get; set; }
    public int Octaves { get; set; } = 2;
    public int Scale { get; set; } = 16;
    public List<int> Thresholds { get; set; } = [80, 175];
    public int Tile { get; set; } = 3;
    public string Where { get; set; } = "floor";
    public bool FarFromStart { get; set; }
    public string Type { get; set; } = "enemy";
    public int MinDistance { get; set; } = 4;
    public string Rule { get; set; } = "B3/S23";
    public int Generations { get; set; } = 5;
}

public sealed class GeneratorCheck
{
    public string Op { get; set; } = "connected";
    public string From { get; set; } = "start";
    public string To { get; set; } = "stairs";
    public int Percent { get; set; } = 20;
    public int Attempts { get; set; } = 10;
}

public sealed class GeneratorDocument
{
    public const int CurrentVersion = 1;
    public const string FileExtension = ".cmgen";
    public static IReadOnlyDictionary<string, string[]> Operations { get; } = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["dungeon"] = ["rooms", "corridors", "bsp", "scatter", "objects"],
        ["cave"] = ["cellular", "corridors", "scatter", "objects"],
        ["maze"] = ["maze", "scatter", "objects"],
        ["terrain"] = ["heightmap", "scatter", "objects"],
        ["life"] = ["life", "scatter", "objects"],
    };

    private static readonly string[] ReducedOps = ["rooms", "corridors", "maze", "scatter", "objects"];

    public int Version { get; set; } = CurrentVersion;
    public string Name { get; set; } = "crypt";
    public string Kind { get; set; } = "dungeon";
    public int Width { get; set; } = 40;
    public int Height { get; set; } = 24;
    public int Seed { get; set; } = 12345;
    public GeneratorTiles Tiles { get; set; } = new();
    public List<GeneratorStep> Steps { get; set; } = [];
    public List<GeneratorCheck> Checks { get; set; } = [];

    public string ToJson() => JsonSerializer.Serialize(this, GameAssetJson.CamelCaseOptions);
    public static GeneratorDocument FromJson(string json)
    {
        var generator = GameAssetJson.Read<GeneratorDocument>(json, "generator", d => d.Version, CurrentVersion);
        if (generator.Name is null || generator.Kind is null || generator.Tiles is null ||
            generator.Steps is null || generator.Steps.Any(s => s?.Thresholds is null) ||
            generator.Checks is null || generator.Checks.Any(c => c?.Op is null))
            throw new InvalidDataException("A generator needs its name, kind, tile roles, steps and checks.");
        return generator;
    }
    public static GeneratorDocument Load(string path) => FromJson(File.ReadAllText(path));
    public void Save(string path) => File.WriteAllText(path, ToJson());
    public int StaticBytes() => Math.Max(1, Steps.Count) * 7 + Math.Max(1, Checks.Count) * 3 + 32;
    public bool PrefersPreGenerated(string platformId) => platformId is "apple2" or "cpm-z80" or "msx" or "nes" or "sms" or "gamegear" or "lynx" ||
        (GameAssetJson.IsEightBit(platformId) && Steps.Any(s => s.Op == "cellular" && s.Iterations > 4));

    public IReadOnlyList<string> Validate(string? platformId = null, bool runtime = true)
    {
        var errors = new List<string>();
        var kinds = Kind is not null && Operations.TryGetValue(Kind, out var ops) ? ops : [];
        if (kinds.Length == 0) errors.Add("Use dungeon, cave, maze, terrain or life for the kind.");
        if (!GameAssetJson.IsIdentifier(Name)) errors.Add("The generator name must be a C identifier.");
        if (Width is < 8 or > 128 || Height is < 8 or > 128) errors.Add("Width and height must each be between 8 and 128.");
        if (Seed is < 0 or > 65535) errors.Add("Seed must be between 0 and 65535.");
        if (Steps.Count is < 1 or > 32) errors.Add("Use 1 to 32 ordered steps.");
        if (Checks.Count > 32) errors.Add("Use at most 32 checks.");
        var ids = Tiles.Ids();
        for (var i = 0; i < ids.Length; i++)
            if (ids[i] is < 0 or > 31) errors.Add($"Tile {GeneratorTiles.Names[i]}: use an index from 0 to 31.");
        if (ids.Distinct().Count() != ids.Length) errors.Add("Use distinct indices for each tile role.");
        if (platformId is not null && GameAssetJson.IsEightBit(platformId) && (long)Width * Height > 4096)
            errors.Add("This target supports at most 4096 cells.");
        var reduced = runtime && platformId is "apple2" or "cpm-z80" or "msx" or "nes" or "sms" or "gamegear" or "lynx";
        if (reduced && (Width > 40 || Height > 24)) errors.Add("This runtime supports at most 40 by 24 cells.");
        var objectCount = 0;
        for (var i = 0; i < Steps.Count; i++)
        {
            var step = Steps[i];
            var label = $"Step {i + 1}";
            if (!kinds.Contains(step.Op)) errors.Add($"{label}: '{step.Op}' is unavailable for {Kind}.");
            if (reduced && !ReducedOps.Contains(step.Op)) errors.Add($"{label}: '{step.Op}' needs pre-generated levels on this target.");
            void Range(string field, int value, int lower, int upper)
            {
                if (value < lower || value > upper) errors.Add($"{label}: {field} must be between {lower} and {upper}.");
            }
            switch (step.Op)
            {
                case "rooms":
                    Range("count", step.Count, 1, 64);
                    Range("minimum size", step.MinSize, 2, 16);
                    Range("maximum size", step.MaxSize, Math.Max(2, step.MinSize), 32);
                    Range("attempts", step.Attempts, 1, 255);
                    break;
                case "corridors":
                    if (step.Style is not ("lshape" or "straight")) errors.Add($"{label}: use lshape or straight for the corridor style.");
                    break;
                case "bsp":
                    Range("depth", step.Depth, 1, 6);
                    Range("minimum leaf", step.MinLeaf, 4, 20);
                    break;
                case "cellular":
                    Range("fill", step.Fill, 20, 80);
                    Range("iterations", step.Iterations, 1, 10);
                    Range("birth", step.Birth, 1, 8);
                    Range("survive", step.Survive, 1, 8);
                    break;
                case "maze":
                    if (step.Algorithm is not ("dfs" or "prim")) errors.Add($"{label}: maze algorithm must be dfs or prim.");
                    Range("braid", step.Braid, 0, 100);
                    break;
                case "heightmap":
                    Range("octaves", step.Octaves, 1, 4);
                    Range("scale", step.Scale, 2, 64);
                    if (step.Thresholds.Count != 2 || step.Thresholds[0] is < 0 or > 255 || step.Thresholds[1] > 255 || step.Thresholds[0] >= step.Thresholds[1])
                        errors.Add($"{label}: use two increasing thresholds between 0 and 255.");
                    break;
                case "scatter":
                case "objects":
                    Range("count", step.Count, 1, 255);
                    if (!GeneratorTiles.Names.Contains(step.Where)) errors.Add($"{label}: select a known tile role to place on.");
                    if (step.Op == "scatter") Range("tile", step.Tile, 0, 31);
                    else
                    {
                        if (!GameAssetJson.IsIdentifier(step.Type)) errors.Add($"{label}: object type must be a C identifier.");
                        Range("minimum distance", step.MinDistance, 0, 254);
                        objectCount += Math.Clamp(step.Count, 0, 255);
                    }
                    break;
                case "life":
                    Range("fill", step.Fill, 0, 100);
                    Range("generations", step.Generations, 1, 255);
                    if (!TryLifeMasks(step.Rule, out _, out _)) errors.Add($"{label}: life rules use B<digits>/S<digits>, with distinct digits 0 to 8.");
                    break;
            }
        }
        if (objectCount > 255) errors.Add("The object steps may request at most 255 objects in total.");
        var seen = new HashSet<string>();
        for (var i = 0; i < Checks.Count; i++)
        {
            var check = Checks[i];
            var label = $"Check {i + 1}";
            switch (check.Op)
            {
                case "connected": break;
                case "reachable":
                    if (!Endpoint(check.From) || !Endpoint(check.To)) errors.Add($"{label}: choose start, floor, door or stairs for each endpoint.");
                    break;
                case "minFloor":
                    if (check.Percent is < 0 or > 100) errors.Add($"{label}: minimum floor must be between 0 and 100 percent.");
                    break;
                case "maxAttempts":
                    if (check.Attempts is < 1 or > 100 || !seen.Add(check.Op)) errors.Add($"{label}: use one maximum-attempts check, with 1 to 100 attempts.");
                    break;
                default: errors.Add($"{label}: unknown check '{check.Op}'."); break;
            }
        }
        if (runtime) EditorAssetExport.CheckBudget(errors, StaticBytes(), platformId);
        return errors;
    }

    private static bool Endpoint(string role) => role is "start" or "floor" or "door" or "stairs";

    internal static bool TryLifeMasks(string? rule, out int birth, out int survive)
    {
        birth = survive = 0;
        if (rule is null) return false;
        var sections = rule.Split('/');
        return sections.Length == 2 && Read(sections[0], 'B', out birth) && Read(sections[1], 'S', out survive);
        static bool Read(string text, char prefix, out int mask)
        {
            mask = 0;
            if (text.Length == 0 || text[0] != prefix) return false;
            foreach (var ch in text.AsSpan(1))
            {
                if (ch is < '0' or > '8' || (mask & (1 << (ch - '0'))) != 0) return false;
                mask |= 1 << (ch - '0');
            }
            return true;
        }
    }

    public static GeneratorDocument Sample(string kind = "dungeon") => new()
    {
        Kind = kind,
        Name = kind == "dungeon" ? "crypt" : kind,
        Steps = kind switch
        {
            "cave" => [new() { Op = "cellular", Fill = 42 }, new() { Op = "corridors" }],
            "maze" => [new() { Op = "maze" }],
            "terrain" => [new() { Op = "heightmap" }],
            "life" => [new() { Op = "life" }],
            _ => [new(), new() { Op = "corridors", Doors = true },
                new() { Op = "scatter", Count = 1, FarFromStart = true },
                new() { Op = "objects", Count = 6 }, new() { Op = "objects", Type = "item", Count = 3 }],
        },
        Checks = kind == "dungeon" ? [new(), new() { Op = "reachable" }, new() { Op = "maxAttempts" }] : [],
    };
}
