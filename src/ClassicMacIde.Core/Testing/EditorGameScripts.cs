
using System.Text;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Testing;

internal static class EditorGameScripts
{
    internal static string? Keys(string game, string ending, IReadOnlyDictionary<string, string> sources)
    {
        return game switch
        {
            PortableGameTemplate.BellrootId => ending switch
            {
                "win" => sources.ContainsKey("fen.tiles.json") ? BellrootFenBoss + "kkeee" : BellrootBoss + "kkeeeeeeeeeeee",
                "lose" => (sources.ContainsKey("fen.tiles.json") ? BellrootFenBoss : BellrootBoss) + new string('f', 60),
                _ => "q",
            },
            PortableGameTemplate.FloodplainId => ending switch { "win" => Has(sources, "High Lantern") ? FloodplainWin : "eddddeedddenaaaedenaedeedddde", "lose" => new string('n', 30), _ => "q" },
            PortableGameTemplate.KilnId => ending switch { "win" => KilnWin, "lose" => "e" + new string('.', 720), _ => "q" },
            PortableGameTemplate.GlassId => ending switch
            {
                "win" => Has(sources, "Night Loft") ? GlassWin : new string('d', 22) + "sssssdddwwwwwdd",
                "lose" => "ssddd" + new string('e', 20),
                _ => "q",
            },
            PortableGameTemplate.VectorArenaId => ending switch { "win" => new string('z', 4000), "lose" => new string('.', 480), "quit" => "q", _ => null },
            // The test pilot ('z') in the engines' test hooks plays through the same controls as a player.
            PortableGameTemplate.LanternId => ending switch
            {
                "win" => new string('z', 9000),
                "lose" => "  dddd fffff" + new string('.', 3000),
                "quit" => "q",
                _ => null,
            },
            PortableGameTemplate.ThistleId => ending switch
            {
                "win" => new string('z', 24000),
                "lose" => "  " + string.Concat(Enumerable.Repeat("rrrrrrwss", 3)),
                "quit" => "q",
                _ => null,
            },
            PortableGameTemplate.MetroId => MetroScripts.Keys(ending),
            PortableGameTemplate.PongDuelId => ending switch
            {
                "player1" => "osaaaasd\r" + new string('.', 18),
                "player2" => "osaaaasd\rkkkkkkkk" + new string('.', 46),
                "quit" => "q",
                _ => null,
            },
            PortableGameTemplate.CryptDelveId => ending == "quit" ? "q" :
                sources.TryGetValue("crypt.cmgen", out var json) ? Delve(GeneratorDocument.FromJson(json), ending) : null,
            _ => null,
        };
    }

    private static string KilnWin => "e" + string.Concat(Enumerable.Repeat(
        new string('d', 24) + new string('e', 120) + new string('.', 36), 4));

    private const string BellrootBoss = "ddesewdddddddedddkkeeeeeddkkeeeeeddkkeeeeeddesdddddddd";

    // The longer scripts of machines with room for every level; they are found by searching the engines' own state.
    private const string BellrootFenBoss = "ddedddddddedddkddkeddkeddessddssdkddddsddwesdddddddd";
    private const string FloodplainWin = "eddddeesedddwenaaasedseawwesssewweweeddddendedssesseaawwedwedsssenaawwwwessedesedseawwedsssenwwweddedeaaassseddseaawwededdwwenassssedde";
    private const string GlassWin = "ddddddddddddddddddddsddsssddwdddwwwssssddddddwwssddwwwwddddssddsssaaaaewddsddddddd";

    private static bool Has(IReadOnlyDictionary<string, string> sources, string name) =>
        sources.TryGetValue("game.cmdata", out var data) && data.Contains(name, StringComparison.Ordinal);

    private static string? Delve(GeneratorDocument document, string ending)
    {
        if (document.Validate().Count != 0) return null;
        var keys = new StringBuilder();
        var width = document.Width;
        var height = document.Height;
        for (var floor = 0; floor < (ending == "win" ? 8 : 1); floor++)
        {
            var level = LevelGenerator.Generate(document, (document.Seed + floor) & 65535);
            if (level.Failed || level.Start < 0) return null;
            var enemies = level.Objects.Where(o => o.Type == "enemy").Select(o => o.Y * width + o.X).ToList();
            var visited = new Dictionary<int, (int Previous, char Key)> { [level.Start] = (-1, '\0') };
            var queue = new Queue<int>();
            queue.Enqueue(level.Start);
            var target = -1;
            while (queue.TryDequeue(out var i))
            {
                if (ending == "win" ? level.Tiles[i] == document.Tiles.Stairs : enemies.Contains(i)) { target = i; break; }
                var x = i % width;
                var y = i / width;
                foreach (var (n, key) in new[] { (y > 0 ? i - width : -1, 'w'), (x + 1 < width ? i + 1 : -1, 'd'),
                             (y + 1 < height ? i + width : -1, 's'), (x > 0 ? i - 1 : -1, 'a') })
                {
                    if (n < 0) continue;
                    var tile = level.Tiles[n];
                    if (tile != document.Tiles.Floor && tile != document.Tiles.Door && tile != document.Tiles.Stairs) continue;
                    if (ending != "win" && tile == document.Tiles.Stairs) continue;
                    if (visited.TryAdd(n, (i, key))) queue.Enqueue(n);
                }
            }
            if (target < 0) return null;
            var route = new Stack<(int Previous, int Cell, char Key)>();
            for (var at = target; at != level.Start; at = visited[at].Previous)
                route.Push((visited[at].Previous, at, visited[at].Key));
            while (route.TryPop(out var move))
            {
                if (ending == "win")
                {
                    while (enemies.Contains(move.Cell))
                    {
                        var which = enemies.FindIndex(enemy => Math.Abs(enemy % width - move.Previous % width) +
                            Math.Abs(enemy / width - move.Previous / width) == 1);
                        if (which < 0) return null;
                        enemies.RemoveAt(which);
                        keys.Append(' ');
                    }
                }
                keys.Append(move.Key, ending == "death" && move.Cell == target ? 3 : 1);
            }
        }
        return keys.ToString();
    }
}
