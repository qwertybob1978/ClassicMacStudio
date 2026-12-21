using System.Diagnostics;
using ClassicMacIde.Core.Assets;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class HexMapTests
{
    [Theory]
    [InlineData(MapGrid.HexPointy)]
    [InlineData(MapGrid.HexFlat)]
    public void OffsetAndAxialRoundTrip(MapGrid grid)
    {
        for (var col = 0; col < 8; col++)
        {
            for (var row = 0; row < 8; row++)
            {
                var cell = new Cell(col, row);
                Assert.Equal(cell, HexGeometry.FromAxial(grid, HexGeometry.ToAxial(grid, cell)));
            }
        }
    }

    [Fact]
    public void PointyNeighboursFollowOddRowShift()
    {
        var even = HexGeometry.Neighbours(MapGrid.HexPointy, new Cell(3, 2), 10, 10);
        Assert.Equal(6, even.Count);
        Assert.Contains(new Cell(2, 1), even);
        Assert.Contains(new Cell(3, 1), even);
        Assert.Contains(new Cell(2, 3), even);
        Assert.Contains(new Cell(3, 3), even);
        var odd = HexGeometry.Neighbours(MapGrid.HexPointy, new Cell(3, 3), 10, 10);
        Assert.Contains(new Cell(3, 2), odd);
        Assert.Contains(new Cell(4, 2), odd);
        Assert.Contains(new Cell(4, 4), odd);
    }

    [Fact]
    public void FlatNeighboursFollowOddColumnShift()
    {
        var even = HexGeometry.Neighbours(MapGrid.HexFlat, new Cell(2, 3), 10, 10);
        Assert.Contains(new Cell(1, 2), even);
        Assert.Contains(new Cell(3, 2), even);
        Assert.Contains(new Cell(1, 3), even);
        Assert.Contains(new Cell(3, 3), even);
        Assert.Contains(new Cell(2, 2), even);
        Assert.Contains(new Cell(2, 4), even);
    }

    [Fact]
    public void NeighboursAreClippedAtTheEdge()
    {
        Assert.Equal(2, HexGeometry.Neighbours(MapGrid.Square, new Cell(0, 0), 5, 5).Count);
        Assert.True(HexGeometry.Neighbours(MapGrid.HexPointy, new Cell(0, 0), 5, 5).Count < 6);
    }

    [Theory]
    [InlineData(MapGrid.HexPointy)]
    [InlineData(MapGrid.HexFlat)]
    public void DistanceMatchesBreadthFirstSearch(MapGrid grid)
    {
        var origin = new Cell(5, 5);
        var seen = new Dictionary<Cell, int> { [origin] = 0 };
        var queue = new Queue<Cell>([origin]);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var next in HexGeometry.Neighbours(grid, current, 12, 12))
            {
                if (seen.TryAdd(next, seen[current] + 1))
                {
                    queue.Enqueue(next);
                }
            }
        }

        foreach (var (cell, steps) in seen)
        {
            Assert.Equal(steps, HexGeometry.Distance(grid, origin, cell));
        }
    }

    [Fact]
    public void SquareDistanceIsManhattan() => Assert.Equal(7, HexGeometry.Distance(MapGrid.Square, new Cell(1, 1), new Cell(4, 5)));

    [Theory]
    [InlineData(MapGrid.HexPointy)]
    [InlineData(MapGrid.HexFlat)]
    [InlineData(MapGrid.Square)]
    public void LineIsConnectedAndHasDistancePlusOneCells(MapGrid grid)
    {
        var a = new Cell(1, 1);
        var b = new Cell(9, 6);
        var line = HexGeometry.Line(grid, a, b);
        Assert.Equal(HexGeometry.Distance(grid, a, b) + 1, line.Count);
        Assert.Equal(a, line[0]);
        Assert.Equal(b, line[^1]);
        for (var index = 1; index < line.Count; index++)
        {
            Assert.Equal(1, HexGeometry.Distance(grid, line[index - 1], line[index]));
        }
    }

    [Fact]
    public void RangeAndRingCountsMatchHexFormula()
    {
        var centre = new Cell(10, 10);
        Assert.Equal(19, HexGeometry.Range(MapGrid.HexPointy, centre, 2, 30, 30).Count);
        Assert.Equal(12, HexGeometry.Ring(MapGrid.HexPointy, centre, 2, 30, 30).Count);
        Assert.Equal(37, HexGeometry.Range(MapGrid.HexFlat, centre, 3, 30, 30).Count);
        Assert.Equal(13, HexGeometry.Range(MapGrid.Square, centre, 2, 30, 30).Count);
    }

    [Fact]
    public void FloodFillChangesOnlyTheConnectedRegion()
    {
        var map = new HexMap("m", MapGrid.Square, 4, 4);
        map.Terrain.Add(new TerrainType { Name = "Wall", Glyph = "#", MoveCosts = [1] });
        map.Terrain.Add(new TerrainType { Name = "Grass", Glyph = "g", MoveCosts = [1] });
        for (var row = 0; row < 4; row++)
        {
            map.SetTerrain(2, row, 1);
        }

        Assert.Equal(8, map.FloodFill(new Cell(0, 0), 2));
        Assert.Equal(2, map.TerrainAt(0, 0));
        Assert.Equal(0, map.TerrainAt(3, 0));
        Assert.Equal(0, map.FloodFill(new Cell(0, 0), 2));
    }

    [Fact]
    public void PathfinderPrefersCheapTerrainAndRoads()
    {
        var map = new HexMap("m", MapGrid.Square, 5, 3);
        map.Terrain.Add(new TerrainType { Name = "Swamp", Glyph = "s", MoveCosts = [5] });
        map.Terrain.Add(new TerrainType { Name = "Wall", Glyph = "#", MoveCosts = [255] });
        for (var col = 1; col < 4; col++)
        {
            map.SetTerrain(col, 1, 1);
        }

        var path = HexPathfinder.FindPath(map, 0, new Cell(0, 1), new Cell(4, 1));
        Assert.NotNull(path);
        Assert.Equal(6, path.Cost);   // detour over clear row beats three swamp cells
        for (var col = 1; col < 4; col++)
        {
            map.SetOverlay(col, 1, HexOverlay.Road, true);
        }

        Assert.Equal(4, HexPathfinder.FindPath(map, 0, new Cell(0, 1), new Cell(4, 1))!.Cost);
        for (var row = 0; row < 3; row++)
        {
            map.SetTerrain(2, row, 2);
        }

        Assert.Null(HexPathfinder.FindPath(map, 0, new Cell(0, 1), new Cell(4, 1)));
    }

    [Fact]
    public void SampleScenarioIsValidAndReachable()
    {
        var map = HexMapSamples.Wargame20x15();
        Assert.Equal(20, map.Columns);
        Assert.Equal(15, map.Rows);
        Assert.Empty(map.Validate());
        Assert.Empty(HexPathfinder.CheckMap(map));
    }

    [Fact]
    public void CheckReportsUnreachableUnits()
    {
        var map = HexMapSamples.Wargame20x15();
        // Wheeled units cannot cross mountains or water: wall off the river ford for them.
        map.SetTerrain(9, 7, 4);
        map.SetTerrain(10, 7, 4);
        var problems = HexPathfinder.CheckMap(map);
        Assert.Contains(problems, problem => problem.Contains("Armour"));
    }

    [Fact]
    public void ValidationFindsBadData()
    {
        var map = HexMapSamples.Wargame20x15();
        map.Scenarios[0].Units.Add(new Counter { Type = 0, Side = 0, Col = 9, Row = 0 });   // water
        map.Scenarios[0].Units.Add(new Counter { Type = 9, Col = 1, Row = 1 });
        map.Terrain[1].Glyph = "?";
        var problems = map.Validate();
        Assert.Contains(problems, p => p.Contains("impassable"));
        Assert.Contains(problems, p => p.Contains("unknown unit type"));
        Assert.Contains(problems, p => p.Contains("glyph"));
    }

    [Fact]
    public void JsonRoundTripsAndRejectsBadVersions()
    {
        var map = HexMapSamples.Wargame20x15();
        var clone = HexMap.FromJson(map.ToJson());
        Assert.Equal(map.Cells, clone.Cells);
        Assert.Equal(map.Scenarios[0].Units.Count, clone.Scenarios[0].Units.Count);
        Assert.Equal(map.Terrain[2].MoveCosts, clone.Terrain[2].MoveCosts);
        Assert.Throws<InvalidDataException>(() => HexMap.FromJson(map.ToJson().Replace("\"Version\": 1", "\"Version\": 99")));
        Assert.Throws<InvalidDataException>(() => HexMap.FromJson("{not json"));
        Assert.Throws<InvalidDataException>(() => HexMap.FromJson("{\"Version\":1,\"Columns\":4,\"Rows\":4}"));
    }

    [Theory]
    [InlineData("mac")]
    [InlineData("dos-x86")]
    [InlineData("amiga")]
    [InlineData("c64")]
    [InlineData("apple2")]
    [InlineData("cpm-z80")]
    public void ExportsCForEveryPlatform(string platform)
    {
        var map = HexMapSamples.Wargame20x15();
        map.Provinces =
        [
            new Province { Name = "North", Owner = 1, Col = 2, Row = 2, Neighbours = [1] },
            new Province { Name = "South", Owner = 2, Col = 15, Row = 12 },
        ];
        var text = HexMapExporters.ToC(map, platform);
        Assert.Contains("RIVER_WAR_COLUMNS 20", text);
        Assert.Contains("river_war_terrain[300]", text);
        Assert.Contains("river_war_cost[12]", text);
        Assert.Contains("river_war_s0_units[56]", text);
        Assert.Contains("river_war_province_edges[2]", text);
        Assert.Equal(platform == "cpm-z80", text.Contains("river_war_text"));
        Assert.True(HexEditorPlatforms.IsVisible(platform));
    }

    [Fact]
    public void ExportRejectsUnsupportedPlatformsAndInvalidMaps()
    {
        Assert.False(HexEditorPlatforms.IsVisible("unknown"));
        Assert.Throws<ArgumentException>(() => HexMapExporters.ToC(HexMapSamples.Wargame20x15(), "unknown"));
        var bad = HexMapSamples.Wargame20x15();
        bad.Cells[0] = 99;
        Assert.Throws<ArgumentException>(() => HexMapExporters.ToC(bad, "c64"));
    }

    [Theory]
    [InlineData("c64", "c64")]
    [InlineData("apple2", "apple2")]
    public void ExportCompilesWithCc65(string platform, string target)
    {
        var cl65 = FindCl65();
        if (cl65 is null)
        {
            return;
        }

        var map = HexMapSamples.Wargame20x15();
        map.Scenarios.Add(new Scenario { Name = "empty" });
        map.Provinces = [new Province { Name = "A", Neighbours = [1] }, new Province { Name = "B" }];
        var directory = Path.Combine(Path.GetTempPath(), "hexmap-cc65-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "map.h"), HexMapExporters.ToC(map, platform));
            File.WriteAllText(Path.Combine(directory, "main.c"), "#include \"map.h\"\nint main(void) { return river_war_terrain[0] + river_war_s1_units[0] + river_war_province_start[1]; }\n");
            var toolRoot = Path.GetDirectoryName(Path.GetDirectoryName(cl65))!;
            var start = new ProcessStartInfo(cl65, $"-t {target} -o out.bin main.c")
            {
                WorkingDirectory = directory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            start.Environment["CC65_HOME"] = toolRoot;
            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, output);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static string? FindCl65()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, ".local-tools", "cc65", "bin", "cl65.exe");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }
}
