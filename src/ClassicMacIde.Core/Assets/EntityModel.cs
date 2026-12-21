using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClassicMacIde.Core.Assets;

/// <summary>Built-in behaviours an entity type can have; the exported tables refer to them by number.</summary>
public enum EntityBehaviour
{
    Static = 0,
    Linear = 1,
    Sine = 2,
    Chase = 3,
    Flee = 4,
    PatrolPath = 5,
    Turret = 6,
    Bounce = 7,
    Homing = 8,
}

public enum PathKind { Polyline, Bezier }

public enum WaveTrigger { Time, Scroll }

public enum Formation { Single, Line, Column, Vee, Circle }

/// <summary>A kind of enemy, obstacle or actor. Sizes are in level pixels, speed in pixels per tick.</summary>
public sealed class EntityType
{
    public string Name { get; set; } = "enemy";
    public string Sprite { get; set; } = string.Empty;
    public int HitBoxWidth { get; set; } = 16;
    public int HitBoxHeight { get; set; } = 16;
    public int HitPoints { get; set; } = 1;
    public double Speed { get; set; } = 1;
    public EntityBehaviour Behaviour { get; set; } = EntityBehaviour.Linear;
    /// <summary>Direction in degrees for linear/bounce (0 = right, 90 = down).</summary>
    public double Direction { get; set; } = 90;
    /// <summary>Sine amplitude in pixels; also the turn rate (degrees per tick) for homing.</summary>
    public double Amplitude { get; set; } = 24;
    /// <summary>Sine period in ticks.</summary>
    public int Period { get; set; } = 64;
    /// <summary>Ticks between aimed shots (turret); 0 means never fires.</summary>
    public int FireInterval { get; set; }
}

/// <summary>A waypoint. For Bezier paths In/Out are the control-handle offsets from the point.</summary>
public sealed class PathPoint
{
    public double X { get; set; }
    public double Y { get; set; }
    /// <summary>Speed along the segment that starts here; 0 means the entity type's speed.</summary>
    public double Speed { get; set; }
    public double InX { get; set; }
    public double InY { get; set; }
    public double OutX { get; set; }
    public double OutY { get; set; }
    /// <summary>Ticks to wait on reaching this point (patrols).</summary>
    public int Wait { get; set; }
}

public sealed class EntityPath
{
    public string Name { get; set; } = "path1";
    public PathKind Kind { get; set; } = PathKind.Polyline;
    public bool Closed { get; set; }
    public List<PathPoint> Points { get; set; } = [];

    /// <summary>The path as a dense polyline (Bezier segments are flattened), starting at the first point.</summary>
    public List<(double X, double Y)> Flatten(int steps = 12)
    {
        var result = new List<(double, double)>();
        if (Points.Count == 0)
        {
            return result;
        }

        result.Add((Points[0].X, Points[0].Y));
        var count = Closed && Points.Count > 2 ? Points.Count : Points.Count - 1;
        for (var i = 0; i < count; i++)
        {
            var a = Points[i];
            var b = Points[(i + 1) % Points.Count];
            if (Kind == PathKind.Bezier)
            {
                var (x1, y1) = (a.X + a.OutX, a.Y + a.OutY);
                var (x2, y2) = (b.X + b.InX, b.Y + b.InY);
                for (var s = 1; s <= steps; s++)
                {
                    var t = (double)s / steps;
                    var u = 1 - t;
                    result.Add((
                        (u * u * u * a.X) + (3 * u * u * t * x1) + (3 * u * t * t * x2) + (t * t * t * b.X),
                        (u * u * u * a.Y) + (3 * u * u * t * y1) + (3 * u * t * t * y2) + (t * t * t * b.Y)));
                }
            }
            else
            {
                result.Add((b.X, b.Y));
            }
        }

        return result;
    }
}

/// <summary>One group of entities a wave spawns.</summary>
public sealed class WaveSpawn
{
    public string Type { get; set; } = string.Empty;
    public double X { get; set; }
    public double Y { get; set; }
    /// <summary>Optional path (by name) the spawned entities follow instead of their own behaviour.</summary>
    public string Path { get; set; } = string.Empty;
    public int Count { get; set; } = 1;
    /// <summary>Ticks between members of the group.</summary>
    public int Spacing { get; set; } = 8;
    public Formation Formation { get; set; } = Formation.Single;
    public double FormationSpacing { get; set; } = 24;
}

public sealed class SpawnWave
{
    public string Name { get; set; } = "wave1";
    public WaveTrigger Trigger { get; set; } = WaveTrigger.Time;
    /// <summary>Ticks (Time) or scrolled pixels (Scroll) at which the wave starts.</summary>
    public int At { get; set; }
    /// <summary>Extra times the wave repeats after the first.</summary>
    public int Repeat { get; set; }
    /// <summary>Ticks (Time) or pixels (Scroll) between repeats.</summary>
    public int RepeatInterval { get; set; } = 120;
    public List<WaveSpawn> Spawns { get; set; } = [];
}

/// <summary>A boss phase: it begins when the boss falls to the given percentage of its hit points.</summary>
public sealed class BossPhase
{
    public string Name { get; set; } = "phase1";
    public string Boss { get; set; } = string.Empty;
    public int BelowPercent { get; set; } = 100;
    public EntityBehaviour Behaviour { get; set; } = EntityBehaviour.Sine;
    public int FireInterval { get; set; } = 30;
    /// <summary>Wave (by name) started when the phase begins; empty for none.</summary>
    public string Wave { get; set; } = string.Empty;
}

/// <summary>A guard that walks a path and sees in a cone (stealth).</summary>
public sealed class PatrolRoute
{
    public string Name { get; set; } = "guard1";
    public string Type { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public double VisionRange { get; set; } = 64;
    /// <summary>Half the cone's opening angle in degrees.</summary>
    public double VisionHalfAngle { get; set; } = 30;
}

/// <summary>An entity/wave/path/AI data set for one level; stored as versioned JSON (.cments).</summary>
public sealed class EntityDocument
{
    public const int CurrentVersion = 1;
    public const string FileExtension = ".cments";

    public int Version { get; set; } = CurrentVersion;
    public string Name { get; set; } = "level1";
    public int LevelWidth { get; set; } = 320;
    public int LevelHeight { get; set; } = 200;
    /// <summary>Vertical scroll speed in pixels per tick for scroll-triggered waves (0 = none).</summary>
    public double ScrollSpeed { get; set; }
    public List<EntityType> Types { get; set; } = [];
    public List<EntityPath> Paths { get; set; } = [];
    public List<SpawnWave> Waves { get; set; } = [];
    public List<BossPhase> BossPhases { get; set; } = [];
    public List<PatrolRoute> Patrols { get; set; } = [];

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static EntityDocument FromJson(string json)
    {
        try
        {
            var document = JsonSerializer.Deserialize<EntityDocument>(json, Options) ?? throw new InvalidDataException("Empty entity document.");
            if (document.Version < 1 || document.Version > CurrentVersion)
            {
                throw new InvalidDataException($"Unsupported entity document version {document.Version}.");
            }

            return document;
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("Invalid entity document: " + error.Message, error);
        }
    }

    public static EntityDocument Load(string path) => FromJson(File.ReadAllText(path));

    public void Save(string path) => File.WriteAllText(path, ToJson());

    public EntityType? FindType(string name) => Types.FirstOrDefault(t => t.Name == name);

    public EntityPath? FindPath(string name) => Paths.FirstOrDefault(p => p.Name == name);

    /// <summary>Problems that would make the data unusable; empty when valid.</summary>
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (LevelWidth < 1 || LevelHeight < 1)
        {
            errors.Add("Level size must be positive.");
        }

        CheckNames("entity type", Types.Select(t => t.Name), errors);
        CheckNames("path", Paths.Select(p => p.Name), errors);
        CheckNames("wave", Waves.Select(w => w.Name), errors);
        CheckNames("patrol", Patrols.Select(p => p.Name), errors);
        foreach (var type in Types)
        {
            if (type.HitPoints < 0 || type.Speed < 0 || type.HitBoxWidth < 1 || type.HitBoxHeight < 1 || type.Period < 1 || type.FireInterval < 0)
            {
                errors.Add($"Entity type '{type.Name}' has an out-of-range value.");
            }
        }

        foreach (var path in Paths)
        {
            if (path.Points.Count < 2)
            {
                errors.Add($"Path '{path.Name}' needs at least two points.");
            }
        }

        foreach (var wave in Waves)
        {
            if (wave.At < 0 || wave.Repeat < 0 || wave.RepeatInterval < 1 && wave.Repeat > 0)
            {
                errors.Add($"Wave '{wave.Name}' has an out-of-range value.");
            }

            foreach (var spawn in wave.Spawns)
            {
                if (FindType(spawn.Type) is null)
                {
                    errors.Add($"Wave '{wave.Name}' spawns unknown entity type '{spawn.Type}'.");
                }

                if (spawn.Path.Length > 0 && FindPath(spawn.Path) is null)
                {
                    errors.Add($"Wave '{wave.Name}' uses unknown path '{spawn.Path}'.");
                }

                if (spawn.Count < 1 || spawn.Spacing < 0)
                {
                    errors.Add($"Wave '{wave.Name}' has a spawn with an out-of-range count or spacing.");
                }
            }
        }

        foreach (var phase in BossPhases)
        {
            if (FindType(phase.Boss) is null)
            {
                errors.Add($"Boss phase '{phase.Name}' refers to unknown entity type '{phase.Boss}'.");
            }

            if (phase.BelowPercent is < 0 or > 100)
            {
                errors.Add($"Boss phase '{phase.Name}' percentage must be 0..100.");
            }

            if (phase.Wave.Length > 0 && Waves.All(w => w.Name != phase.Wave))
            {
                errors.Add($"Boss phase '{phase.Name}' starts unknown wave '{phase.Wave}'.");
            }
        }

        foreach (var patrol in Patrols)
        {
            if (FindType(patrol.Type) is null)
            {
                errors.Add($"Patrol '{patrol.Name}' refers to unknown entity type '{patrol.Type}'.");
            }

            if (FindPath(patrol.Path) is null)
            {
                errors.Add($"Patrol '{patrol.Name}' refers to unknown path '{patrol.Path}'.");
            }

            if (patrol.VisionRange < 0 || patrol.VisionHalfAngle is < 0 or > 180)
            {
                errors.Add($"Patrol '{patrol.Name}' has an invalid vision cone.");
            }
        }

        return errors;
    }

    private static void CheckNames(string kind, IEnumerable<string> names, List<string> errors)
    {
        var seen = new HashSet<string>();
        foreach (var name in names)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(name, "^[A-Za-z_][A-Za-z0-9_]*$"))
            {
                errors.Add($"The {kind} name '{name}' is not a valid identifier.");
            }
            else if (!seen.Add(name))
            {
                errors.Add($"Duplicate {kind} name '{name}'.");
            }
        }
    }

    /// <summary>
    /// Level size in pixels from a saved Tiles-editor document (<c>*.tiles.json</c>): map cells times tile size.
    /// Returns null when the text is not such a document.
    /// </summary>
    public static (int Width, int Height)? LevelSizeFromTilesJson(string json)
    {
        try
        {
            using var outer = JsonDocument.Parse(json);
            var map = TileMap.FromJson(outer.RootElement.GetProperty("Map").GetString()!);
            var tiles = TileSet.FromJson(outer.RootElement.GetProperty("Tiles").GetString()!);
            return (map.Columns * tiles.TileWidth, map.Rows * tiles.TileHeight);
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidDataException or InvalidOperationException or ArgumentException or FormatException)
        {
            return null;
        }
    }

    /// <summary>A vertical shoot-'em-up wave set: scouts in a vee, a sine-wave column, a turret and a boss.</summary>
    public static EntityDocument SampleShmup() => new()
    {
        Name = "shmup",
        LevelWidth = 320,
        LevelHeight = 200,
        ScrollSpeed = 0.5,
        Types =
        [
            new EntityType { Name = "scout", Sprite = "scout", HitBoxWidth = 16, HitBoxHeight = 16, HitPoints = 1, Speed = 1.5, Behaviour = EntityBehaviour.Linear, Direction = 90 },
            new EntityType { Name = "weaver", Sprite = "weaver", HitBoxWidth = 16, HitBoxHeight = 16, HitPoints = 2, Speed = 1, Behaviour = EntityBehaviour.Sine, Direction = 90, Amplitude = 40, Period = 80 },
            new EntityType { Name = "turret", Sprite = "turret", HitBoxWidth = 16, HitBoxHeight = 16, HitPoints = 4, Speed = 0.5, Behaviour = EntityBehaviour.Turret, Direction = 90, FireInterval = 45 },
            new EntityType { Name = "swooper", Sprite = "swooper", HitBoxWidth = 16, HitBoxHeight = 16, HitPoints = 2, Speed = 2, Behaviour = EntityBehaviour.PatrolPath },
            new EntityType { Name = "boss", Sprite = "boss", HitBoxWidth = 48, HitBoxHeight = 32, HitPoints = 40, Speed = 0.75, Behaviour = EntityBehaviour.Sine, Direction = 0, Amplitude = 80, Period = 160, FireInterval = 40 },
        ],
        Paths =
        [
            new EntityPath
            {
                Name = "swoop",
                Kind = PathKind.Bezier,
                Points =
                [
                    new PathPoint { X = 20, Y = -16, Speed = 2, OutX = 0, OutY = 80 },
                    new PathPoint { X = 160, Y = 100, Speed = 2, InX = -80, InY = 0, OutX = 80, OutY = 0 },
                    new PathPoint { X = 300, Y = -16, InX = 0, InY = 80 },
                ],
            },
            new EntityPath
            {
                Name = "guard_loop",
                Closed = true,
                Points =
                [
                    new PathPoint { X = 40, Y = 40, Wait = 20 },
                    new PathPoint { X = 280, Y = 40, Wait = 20 },
                    new PathPoint { X = 280, Y = 160, Wait = 20 },
                    new PathPoint { X = 40, Y = 160, Wait = 20 },
                ],
            },
        ],
        Waves =
        [
            new SpawnWave { Name = "scouts", Trigger = WaveTrigger.Time, At = 30, Repeat = 2, RepeatInterval = 150, Spawns = [new WaveSpawn { Type = "scout", X = 160, Y = -16, Count = 5, Spacing = 0, Formation = Formation.Vee, FormationSpacing = 28 }] },
            new SpawnWave { Name = "weavers", Trigger = WaveTrigger.Time, At = 300, Spawns = [new WaveSpawn { Type = "weaver", X = 160, Y = -16, Count = 4, Spacing = 20, Formation = Formation.Column }] },
            new SpawnWave { Name = "swoopers", Trigger = WaveTrigger.Scroll, At = 120, Spawns = [new WaveSpawn { Type = "swooper", X = 20, Y = -16, Path = "swoop", Count = 3, Spacing = 24 }] },
            new SpawnWave { Name = "turrets", Trigger = WaveTrigger.Time, At = 500, Spawns = [new WaveSpawn { Type = "turret", X = 60, Y = -16, Count = 2, Spacing = 0, Formation = Formation.Line, FormationSpacing = 200 }] },
            new SpawnWave { Name = "boss_escort", Trigger = WaveTrigger.Time, At = 60000 /* only started by a boss phase */, Spawns = [new WaveSpawn { Type = "scout", X = 160, Y = -16, Count = 6, Spacing = 0, Formation = Formation.Circle, FormationSpacing = 40 }] },
            new SpawnWave { Name = "boss_wave", Trigger = WaveTrigger.Time, At = 900, Spawns = [new WaveSpawn { Type = "boss", X = 160, Y = -40 }] },
        ],
        BossPhases =
        [
            new BossPhase { Name = "phase1", Boss = "boss", BelowPercent = 100, Behaviour = EntityBehaviour.Sine, FireInterval = 40 },
            new BossPhase { Name = "phase2", Boss = "boss", BelowPercent = 50, Behaviour = EntityBehaviour.Homing, FireInterval = 25, Wave = "boss_escort" },
        ],
    };

    /// <summary>A stealth example: two guards walking a loop with vision cones.</summary>
    public static EntityDocument SampleStealth() => new()
    {
        Name = "stealth",
        LevelWidth = 320,
        LevelHeight = 200,
        Types =
        [
            new EntityType { Name = "guard", Sprite = "guard", HitBoxWidth = 8, HitBoxHeight = 12, HitPoints = 3, Speed = 0.75, Behaviour = EntityBehaviour.PatrolPath },
            new EntityType { Name = "dog", Sprite = "dog", HitBoxWidth = 12, HitBoxHeight = 8, HitPoints = 2, Speed = 1.25, Behaviour = EntityBehaviour.PatrolPath },
        ],
        Paths =
        [
            new EntityPath
            {
                Name = "yard_loop",
                Closed = true,
                Points =
                [
                    new PathPoint { X = 50, Y = 50, Wait = 30 },
                    new PathPoint { X = 270, Y = 50, Wait = 30 },
                    new PathPoint { X = 270, Y = 150, Wait = 30 },
                    new PathPoint { X = 50, Y = 150, Wait = 30 },
                ],
            },
            new EntityPath
            {
                Name = "corridor",
                Points = [new PathPoint { X = 100, Y = 100, Wait = 40 }, new PathPoint { X = 220, Y = 100, Wait = 40 }],
            },
        ],
        Patrols =
        [
            new PatrolRoute { Name = "guard1", Type = "guard", Path = "yard_loop", VisionRange = 70, VisionHalfAngle = 35 },
            new PatrolRoute { Name = "dog1", Type = "dog", Path = "corridor", VisionRange = 40, VisionHalfAngle = 60 },
        ],
    };
}
