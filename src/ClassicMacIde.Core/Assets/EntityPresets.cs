namespace ClassicMacIde.Core.Assets;

/// <summary>
/// Ready-made movement patterns and attack waves modelled on the concepts of the Shoot-'Em-Up Construction Kit
/// (attack waves, movement paths with speed, formations, bosses), written from the documented ideas only.
/// Coordinates are in a 320x200 level; they are added to a document by name.
/// </summary>
public static class EntityPresets
{
    public static IReadOnlyList<string> PathNames { get; } = ["straight_down", "zigzag", "arc_left", "arc_right", "loop", "figure_eight"];

    public static IReadOnlyList<string> WaveNames { get; } = ["line_of_five", "vee_of_five", "column_of_six", "circle_of_eight", "strafing_pair"];

    /// <summary>A named movement pattern as a path; null when the name is unknown.</summary>
    public static EntityPath? Path(string name) => name switch
    {
        "straight_down" => Poly(name, false, (160, -16), (160, 216)),
        "zigzag" => Poly(name, false, (40, -16), (280, 50), (40, 100), (280, 150), (160, 216)),
        "arc_left" => Bezier(name, false, new PathPoint { X = 300, Y = -16, OutX = -20, OutY = 120 }, new PathPoint { X = 20, Y = 216, InX = 100, InY = -60 }),
        "arc_right" => Bezier(name, false, new PathPoint { X = 20, Y = -16, OutX = 20, OutY = 120 }, new PathPoint { X = 300, Y = 216, InX = -100, InY = -60 }),
        "loop" => Bezier(name, true, new PathPoint { X = 160, Y = 40, OutX = 80, OutY = 0, InX = -80, InY = 0 }, new PathPoint { X = 160, Y = 140, OutX = -80, OutY = 0, InX = 80, InY = 0 }),
        "figure_eight" => Bezier(name, true, new PathPoint { X = 160, Y = 100, OutX = 60, OutY = -80, InX = -60, InY = 80 }, new PathPoint { X = 240, Y = 100, OutX = 60, OutY = 80, InX = 60, InY = -80 }, new PathPoint { X = 80, Y = 100, OutX = -60, OutY = 80, InX = -60, InY = -80 }),
        _ => null,
    };

    /// <summary>A named attack wave spawning the given entity type; null when the name is unknown.</summary>
    public static SpawnWave? Wave(string name, string entityType, int at) => name switch
    {
        "line_of_five" => Make(name, at, entityType, 5, 0, Formation.Line, 40),
        "vee_of_five" => Make(name, at, entityType, 5, 0, Formation.Vee, 28),
        "column_of_six" => Make(name, at, entityType, 6, 14, Formation.Column, 0),
        "circle_of_eight" => Make(name, at, entityType, 8, 0, Formation.Circle, 48),
        "strafing_pair" => Make(name, at, entityType, 2, 30, Formation.Line, 120),
        _ => null,
    };

    private static SpawnWave Make(string name, int at, string type, int count, int spacing, Formation formation, double formationSpacing) => new()
    {
        Name = name,
        At = at,
        Spawns = [new WaveSpawn { Type = type, X = 160, Y = -16, Count = count, Spacing = spacing, Formation = formation, FormationSpacing = formationSpacing }],
    };

    private static EntityPath Poly(string name, bool closed, params (double X, double Y)[] points) => new()
    {
        Name = name,
        Closed = closed,
        Points = points.Select(p => new PathPoint { X = p.X, Y = p.Y }).ToList(),
    };

    private static EntityPath Bezier(string name, bool closed, params PathPoint[] points) => new()
    {
        Name = name,
        Kind = PathKind.Bezier,
        Closed = closed,
        Points = [.. points],
    };
}
