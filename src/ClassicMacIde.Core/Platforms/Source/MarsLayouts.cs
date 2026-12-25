namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The starting battlefields of the campaign, drawn on a 32 by 32 grid (the compact maps; larger editions stretch it).
/// Only new projects use these: the maps of a project are its <c>.cmlevel</c> files, edited in the Level editor.
/// </summary>
internal sealed record MarsLayout((int X, int Y) Home, (int X, int Y) Enemy,
    (int X, int Y, int Amount, bool FullOnly)[] Ore, (string Id, int X, int Y, int Side)[] Guards, (char Kind, int X, int Y, int W, int H)[] Shapes,
    (int X, int Y)? Beacon = null)
{
    /// <summary>The grid as [row, column]: '.' sand, '#' cliff, 'o' crater, 'r' rock to build on. Later shapes win.</summary>
    internal char[,] Draw()
    {
        var grid = new char[32, 32];
        for (var y = 0; y < 32; y++)
        for (var x = 0; x < 32; x++)
            grid[y, x] = '.';
        void Fill(char kind, int left, int top, int width, int height)
        {
            for (var y = Math.Max(0, top); y < Math.Min(32, top + height); y++)
            for (var x = Math.Max(0, left); x < Math.Min(32, left + width); x++)
                grid[y, x] = kind;
        }

        Fill('r', Home.X - 3, Home.Y - 4, 10, 9);
        Fill('r', Enemy.X - 4, Enemy.Y - 3, 9, 8);
        foreach (var (kind, x, y, w, h) in Shapes) Fill(kind, x, y, w, h);
        return grid;
    }
}

internal static class MarsLayouts
{
    internal static readonly MarsLayout[] All =
    [
        // 1 Red Plain: an open field, crossed by a broken ridge with two wide passes.
        new((5, 24), (24, 6),
            [(10, 22, 6200, false), (21, 10, 2600, false), (20, 24, 5400, true)],
            [],
            [('#', 6, 13, 5, 2), ('#', 14, 14, 4, 3), ('#', 21, 16, 9, 2), ('o', 13, 6, 3, 3), ('o', 24, 24, 3, 2)]),
        // 2 Valley of Winds: two long walls force a zigzag from one end of the valley to the other.
        new((3, 25), (25, 5),
            [(8, 27, 4000, false), (15, 16, 6000, false), (27, 11, 3000, false), (16, 4, 3000, true)],
            [("turris", 22, 26, 1)],
            [('#', 10, 8, 2, 24), ('#', 20, 0, 2, 24), ('o', 14, 8, 2, 2), ('o', 15, 23, 3, 2)]),
        // 3 The Long Night: the camp stands in a ring of cliffs with three gates, the Syndicate in a corner.
        new((14, 15), (25, 4),
            [(12, 19, 6000, false), (18, 12, 3000, false), (27, 9, 4000, false)],
            [],
            [('r', 9, 9, 14, 14), ('#', 7, 7, 18, 2), ('#', 7, 23, 18, 2), ('#', 7, 7, 2, 18), ('#', 23, 7, 2, 18),
                ('.', 14, 7, 4, 2), ('.', 23, 14, 2, 4), ('.', 7, 19, 2, 3), ('o', 3, 3, 2, 2), ('o', 27, 27, 3, 3)]),
        // 4 Iron Gorge: a gorge with two narrow bridges splits the map; the rich field lies on the far side.
        new((14, 25), (15, 5),
            [(8, 27, 2500, false), (26, 20, 2500, false), (6, 11, 7000, false), (25, 9, 5000, true)],
            [("turris", 14, 9, 1)],
            [('#', 0, 14, 32, 4), ('.', 5, 14, 3, 4), ('.', 24, 14, 3, 4), ('o', 14, 20, 4, 2), ('o', 19, 9, 2, 3)]),
        // 5 The Relay: two ridges make a long snake of the way to the mast; the Syndicate camp watches the middle.
        new((4, 26), (5, 14),
            [(11, 27, 5000, false), (10, 16, 3000, false), (24, 17, 4000, true)],
            [("legionary", 27, 7, 1), ("legionary", 24, 6, 1), ("turris", 22, 6, 1)],
            [('#', 0, 21, 25, 2), ('#', 8, 9, 24, 2), ('o', 17, 25, 3, 3), ('o', 18, 13, 2, 4), ('o', 13, 3, 2, 3)],
            (28, 3)),
        // 6 Olympus Gate: the headquarters inside its walls, with a front gate and a narrow way round the back.
        new((5, 24), (23, 6),
            [(11, 26, 6000, false), (27, 4, 5000, false), (5, 7, 4000, true), (19, 24, 3000, false)],
            [("turris", 18, 10, 1), ("turris", 23, 10, 1), ("legionary", 20, 11, 1), ("legionary", 21, 11, 1)],
            [('#', 15, 0, 2, 15), ('#', 15, 13, 17, 2), ('.', 20, 13, 3, 2), ('.', 15, 2, 2, 2), ('o', 8, 14, 4, 3), ('o', 22, 20, 3, 2),
                ('#', 3, 16, 3, 2)]),
    ];
}
