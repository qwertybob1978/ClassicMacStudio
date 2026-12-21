namespace ClassicMacIde.Core.Assets;

/// <summary>Ready-made maps for the Map strategy editor.</summary>
public static class HexMapSamples
{
    /// <summary>A 20x15 pointy-top hex wargame: two armies on either side of a river with a road and three towns.</summary>
    public static HexMap Wargame20x15()
    {
        var map = new HexMap("river_war", MapGrid.HexPointy, 20, 15)
        {
            Sides = ["Blue", "Red"],
            UnitClasses = ["Foot", "Wheeled"],
        };
        map.Terrain =
        [
            new TerrainType { Name = "Clear", Glyph = ".", Defence = 0, MoveCosts = [1, 1] },
            new TerrainType { Name = "Forest", Glyph = "f", Defence = 25, MoveCosts = [2, 3] },
            new TerrainType { Name = "Hills", Glyph = "h", Defence = 40, MoveCosts = [2, 4] },
            new TerrainType { Name = "Mountain", Glyph = "M", Defence = 60, MoveCosts = [4, 255] },
            new TerrainType { Name = "Water", Glyph = "~", Defence = 0, MoveCosts = [255, 255] },
            new TerrainType { Name = "Town", Glyph = "T", Defence = 30, MoveCosts = [1, 1] },
        ];
        map.UnitTypes =
        [
            new UnitType { Name = "Infantry", Glyph = "I", UnitClass = 0, Move = 4, Attack = 4, Defence = 5 },
            new UnitType { Name = "Armour", Glyph = "A", UnitClass = 1, Move = 8, Attack = 8, Defence = 6 },
            new UnitType { Name = "Artillery", Glyph = "G", UnitClass = 1, Move = 4, Attack = 10, Defence = 2 },
        ];

        // Hills in the north-west, forests scattered, mountains in the north-east.
        foreach (var (col, row) in new[] { (2, 1), (3, 1), (2, 2), (3, 2), (4, 2), (3, 3) })
        {
            map.SetTerrain(col, row, 2);
        }

        foreach (var (col, row) in new[] { (6, 4), (7, 4), (7, 5), (13, 9), (14, 9), (14, 10), (5, 11), (6, 11), (16, 3) })
        {
            map.SetTerrain(col, row, 1);
        }

        foreach (var (col, row) in new[] { (17, 0), (18, 0), (18, 1), (17, 1) })
        {
            map.SetTerrain(col, row, 3);
        }

        // A two-hex wide north-south river (columns 9 and 10, so no diagonal gaps) with a ford on row 7.
        for (var row = 0; row < 15; row++)
        {
            foreach (var col in new[] { 9, 10 })
            {
                map.SetTerrain(col, row, row == 7 ? 0 : 4);
                map.SetOverlay(col, row, HexOverlay.River, true);
            }
        }

        foreach (var cell in HexGeometry.Line(map.Grid, new Cell(1, 7), new Cell(18, 7)))
        {
            map.SetOverlay(cell.Col, cell.Row, HexOverlay.Road, true);
            if (map.TerrainAt(cell.Col, cell.Row) is 3 or 4 && cell.Col != 9)
            {
                map.SetTerrain(cell.Col, cell.Row, 0);
            }
        }

        map.SetTerrain(9, 7, 0);
        map.SetTerrain(10, 7, 0);
        foreach (var (col, row) in new[] { (3, 7), (16, 7), (9, 7) })
        {
            map.SetTerrain(col, row, 5);
        }

        for (var row = 0; row < 15; row++)
        {
            for (var col = 0; col < 20; col++)
            {
                map.Owner[map.Index(col, row)] = (byte)(col < 9 ? 1 : col > 10 ? 2 : 0);
            }
        }

        var scenario = new Scenario { Name = "Battle at the ford", TurnLimit = 12, MaxStack = 2 };
        scenario.Units =
        [
            new Counter { Type = 0, Side = 0, Strength = 10, Col = 2, Row = 6 },
            new Counter { Type = 0, Side = 0, Strength = 10, Col = 2, Row = 8 },
            new Counter { Type = 1, Side = 0, Strength = 8, Col = 3, Row = 7 },
            new Counter { Type = 2, Side = 0, Strength = 6, Col = 1, Row = 7 },
            new Counter { Type = 0, Side = 1, Strength = 10, Col = 17, Row = 6 },
            new Counter { Type = 0, Side = 1, Strength = 10, Col = 17, Row = 8 },
            new Counter { Type = 1, Side = 1, Strength = 8, Col = 16, Row = 7, Hidden = true },
            new Counter { Type = 1, Side = 1, Strength = 8, Col = 18, Row = 7, ArrivalTurn = 5 },
        ];
        scenario.Objectives =
        [
            new Objective { Side = 0, Col = 16, Row = 7, Points = 2 },
            new Objective { Side = 0, Col = 9, Row = 7, Points = 1 },
            new Objective { Side = 1, Col = 3, Row = 7, Points = 2 },
            new Objective { Side = 1, Col = 9, Row = 7, Points = 1 },
        ];
        scenario.Victory = [new VictoryCondition { Kind = VictoryKind.HoldObjectives, Side = 0, Value = 3 }, new VictoryCondition { Kind = VictoryKind.HoldObjectives, Side = 1, Value = 3 }];
        map.Scenarios.Add(scenario);
        map.Scenarios.Add(new Scenario
        {
            Name = "Fog of war",
            TurnLimit = 15,
            FogOfWar = true,
            Units = [new Counter { Type = 0, Side = 0, Col = 1, Row = 7 }, new Counter { Type = 0, Side = 1, Col = 18, Row = 7, Hidden = true }],
            Objectives = [new Objective { Side = 0, Col = 16, Row = 7 }, new Objective { Side = 1, Col = 3, Row = 7 }],
            Victory = [new VictoryCondition { Kind = VictoryKind.DestroyEnemy, Side = 0 }],
        });
        return map;
    }
}
