using System.Text;

namespace ClassicMacIde.Core.Assets;

/// <summary>A roadside object (tree, sign, billboard, rival) placed on a track segment.</summary>
public sealed class TrackObject
{
    public string Type { get; set; } = "tree";

    /// <summary>Sideways position in percent of the road half width: 0 centre, 100 right edge, -150 left of the road.</summary>
    public int Offset { get; set; } = 130;
}

/// <summary>A run of equal road: <see cref="Length"/> slices with one curve and one hill value.</summary>
public sealed class TrackSegment
{
    public int Length { get; set; } = 20;

    /// <summary>-100 sharp left to 100 sharp right.</summary>
    public int Curve { get; set; }

    /// <summary>-100 steep descent to 100 steep climb (change of height per slice).</summary>
    public int Hill { get; set; }

    public List<TrackObject> Objects { get; set; } = [];
}

public sealed class TrackCar
{
    public string Name { get; set; } = "rival";

    /// <summary>Top speed 0-255.</summary>
    public int Speed { get; set; } = 120;

    /// <summary>Lane position in percent of the road half width.</summary>
    public int Lane { get; set; }
}

/// <summary>One scanline of the projected road.</summary>
public readonly record struct RoadStrip(int Y, double CenterX, double HalfWidth, bool Stripe, int Segment);

/// <summary>
/// A pseudo-3D racing track: segments with curve, hill and roadside objects, checkpoints and rival cars. Stored as versioned
/// JSON (.cmtrack) and exported as C tables. <see cref="Project"/> gives the scanline road used for the preview and by games.
/// </summary>
public sealed class TrackDocument
{
    public const int CurrentVersion = 1;
    public const string FileExtension = ".cmtrack";

    public int Version { get; set; } = CurrentVersion;

    public string Name { get; set; } = "track1";

    /// <summary>Road half width on screen at the bottom, in percent of the screen width.</summary>
    public int RoadWidth { get; set; } = 60;

    public int Laps { get; set; } = 3;

    public List<TrackSegment> Segments { get; set; } = [];

    /// <summary>Indices of segments that count as checkpoints (the last one is the finish line).</summary>
    public List<int> Checkpoints { get; set; } = [];

    public List<TrackCar> Cars { get; set; } = [];

    public int TotalSlices => Segments.Sum(segment => segment.Length);

    public string ToJson() => System.Text.Json.JsonSerializer.Serialize(this, GameAssetJson.Options);

    public static TrackDocument FromJson(string json) => GameAssetJson.Read<TrackDocument>(json, "track", d => d.Version, CurrentVersion);

    public static TrackDocument Load(string path) => FromJson(File.ReadAllText(path));

    public void Save(string path) => File.WriteAllText(path, ToJson());

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (!GameAssetJson.IsIdentifier(Name)) errors.Add("The track name must be a C identifier.");
        if (Segments.Count is < 1 or > 255) errors.Add("A track needs 1 to 255 segments.");
        if (RoadWidth is < 10 or > 100) errors.Add("The road width must be 10 to 100 percent.");
        if (Laps is < 1 or > 99) errors.Add("Use 1 to 99 laps.");
        for (var i = 0; i < Segments.Count; i++)
        {
            var segment = Segments[i];
            if (segment.Length is < 1 or > 255) errors.Add($"Segment {i + 1}: use a length of 1 to 255 slices.");
            if (Math.Abs(segment.Curve) > 100) errors.Add($"Segment {i + 1}: the curve must be between -100 and 100.");
            if (Math.Abs(segment.Hill) > 100) errors.Add($"Segment {i + 1}: the hill must be between -100 and 100.");
            if (segment.Objects.Any(item => string.IsNullOrWhiteSpace(item.Type) || Math.Abs(item.Offset) > 255)) errors.Add($"Segment {i + 1}: objects need a type and an offset within 255 percent.");
        }

        if (Checkpoints.Any(index => index < 0 || index >= Segments.Count)) errors.Add("A checkpoint refers to a segment that does not exist.");
        if (Checkpoints.Distinct().Count() != Checkpoints.Count) errors.Add("A segment is a checkpoint twice.");
        if (Cars.Any(car => car.Speed is < 0 or > 255 || Math.Abs(car.Lane) > 100)) errors.Add("Rival cars need a speed of 0-255 and a lane within 100 percent.");
        if (Cars.Count > 16) errors.Add("A track holds at most 16 rival cars.");
        return errors;
    }

    /// <summary>The slice (segment and distance into it) at a track position, wrapping around the lap.</summary>
    public (int Segment, int Slice) At(int position)
    {
        var total = Math.Max(TotalSlices, 1);
        var p = ((position % total) + total) % total;
        for (var i = 0; i < Segments.Count; i++)
        {
            if (p < Segments[i].Length) return (i, p);
            p -= Segments[i].Length;
        }

        return (0, 0);
    }

    /// <summary>
    /// Projects the road ahead of a position into scanlines below the horizon (the classic segment-based pseudo-3D idea:
    /// scanline distance falls off as 1/y, curves shift the centre with accumulated lateral offset, hills lift the horizon).
    /// </summary>
    public IReadOnlyList<RoadStrip> Project(int position, int width, int height, double playerX = 0)
    {
        var strips = new List<RoadStrip>();
        if (Segments.Count == 0) return strips;

        var horizon = height / 2;
        var lateral = 0.0;
        var slopeLift = 0.0;
        var half = width * RoadWidth / 100.0 / 2;
        for (var y = height - 1; y > horizon; y--)
        {
            var depth = (double)(height - 1 - y) / Math.Max(horizon, 1);
            var distance = depth * 60;
            var (segment, _) = At(position + (int)distance);
            var scale = (double)(y - horizon) / Math.Max(horizon, 1);
            var curve = Segments[segment].Curve / 100.0;
            lateral += curve * (1 - scale) * 0.9;
            slopeLift += Segments[segment].Hill / 100.0 * (1 - scale) * 0.02;
            var screenY = (int)Math.Round(y - (slopeLift * horizon * (1 - scale)));
            var center = (width / 2.0) + (lateral * width * 0.2) - (playerX * half * scale);
            strips.Add(new RoadStrip(Math.Clamp(screenY, horizon, height - 1), center, half * scale, (((int)(distance + position)) / 8) % 2 == 0, segment));
        }

        return strips;
    }

    /// <summary>A top-down outline of the track: heading turns with each segment's curve, for the map view.</summary>
    public IReadOnlyList<(double X, double Y)> PlanView()
    {
        var points = new List<(double, double)> { (0, 0) };
        double x = 0, y = 0, heading = -Math.PI / 2;
        foreach (var segment in Segments)
        {
            for (var i = 0; i < segment.Length; i++)
            {
                heading += segment.Curve / 100.0 * 0.05;
                x += Math.Cos(heading);
                y += Math.Sin(heading);
                if (i % 4 == 3) points.Add((x, y));
            }
        }

        points.Add((x, y));
        return points;
    }

    public string ToC(string platformId)
    {
        var problems = Validate();
        if (problems.Count > 0) throw new ArgumentException("The track is not valid: " + problems[0]);

        var name = Name;
        var prefix = GameAssetJson.Upper(name);
        var text = new StringBuilder();
        text.AppendLine($"/* {platformId}: track '{name}' (generated by the Track editor) */");
        text.AppendLine($"#define {prefix}_SEGMENTS {Segments.Count}");
        text.AppendLine($"#define {prefix}_SLICES {TotalSlices}");
        text.AppendLine($"#define {prefix}_ROAD_WIDTH {RoadWidth}");
        text.AppendLine($"#define {prefix}_LAPS {Laps}");
        if (GameAssetJson.IsEightBit(platformId) && TotalSlices > 255)
        {
            text.AppendLine($"/* note: {TotalSlices} slices need 16-bit positions on an 8-bit target. */");
        }

        text.AppendLine($"/* {name}_length / curve / hill: one entry per segment; curve and hill are signed */");
        text.Append(GameAssetJson.Bytes(name + "_length", Segments.Select(segment => (byte)segment.Length).ToArray()));
        text.Append(GameAssetJson.Bytes(name + "_curve", Segments.Select(segment => (byte)(sbyte)segment.Curve).ToArray(), signed: true));
        text.Append(GameAssetJson.Bytes(name + "_hill", Segments.Select(segment => (byte)(sbyte)segment.Hill).ToArray(), signed: true));
        var types = Segments.SelectMany(segment => segment.Objects).Select(item => item.Type).Distinct().ToList();
        var objects = Segments.SelectMany((segment, index) => segment.Objects.Select(item => (index, item))).ToArray();
        text.AppendLine($"#define {prefix}_OBJECTS {objects.Length}");
        for (var i = 0; i < types.Count; i++) text.AppendLine($"#define {prefix}_OBJ_{GameAssetJson.Upper(new string(types[i].Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_').ToArray()))} {i}");
        text.AppendLine($"/* {name}_obj_segment / obj_type / obj_offset (signed, percent of road half width) */");
        text.Append(GameAssetJson.Bytes(name + "_obj_segment", objects.Select(pair => (byte)pair.index).ToArray()));
        text.Append(GameAssetJson.Bytes(name + "_obj_type", objects.Select(pair => (byte)types.IndexOf(pair.item.Type)).ToArray()));
        text.Append(GameAssetJson.Bytes(name + "_obj_offset", objects.Select(pair => (byte)(sbyte)Math.Clamp(pair.item.Offset, -127, 127)).ToArray(), signed: true));
        text.AppendLine($"#define {prefix}_CHECKPOINTS {Checkpoints.Count}");
        text.Append(GameAssetJson.Bytes(name + "_checkpoints", Checkpoints.OrderBy(index => index).Select(index => (byte)index).ToArray()));
        text.AppendLine($"#define {prefix}_CARS {Cars.Count}");
        text.Append(GameAssetJson.Bytes(name + "_car_speed", Cars.Select(car => (byte)car.Speed).ToArray()));
        text.Append(GameAssetJson.Bytes(name + "_car_lane", Cars.Select(car => (byte)(sbyte)car.Lane).ToArray(), signed: true));
        text.Append(GameAssetJson.Strings(name + "_car_names", Cars.Select(car => car.Name).ToArray()));
        text.Append(GameAssetJson.Strings(name + "_obj_types", types));
        return text.ToString();
    }

    /// <summary>A short oval-ish circuit: straights, an easy right, a hill and a hairpin left.</summary>
    public static TrackDocument Sample() => new()
    {
        Name = "coast",
        Segments =
        [
            new() { Length = 40, Objects = [new() { Type = "sign", Offset = 120 }] },
            new() { Length = 30, Curve = 40, Objects = [new() { Type = "tree", Offset = -140 }, new() { Type = "tree", Offset = 140 }] },
            new() { Length = 25, Hill = 50 },
            new() { Length = 25, Hill = -50 },
            new() { Length = 35, Curve = -75, Objects = [new() { Type = "billboard", Offset = 160 }] },
            new() { Length = 30 },
        ],
        Checkpoints = [2, 4, 5],
        Cars = [new() { Name = "rival1", Speed = 110, Lane = -40 }, new() { Name = "rival2", Speed = 140, Lane = 40 }],
    };
}
