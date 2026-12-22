
using System.Globalization;
using System.Text;

namespace ClassicMacIde.Core.Assets;

public static class GeneratorExporters
{
    public static (string Header, string Source) ToC(GeneratorDocument document, string platformId)
    {
        EditorAssetExport.RequireValid(document.Validate(platformId));
        var name = document.Name;
        var stem = "gen_" + name;
        var ids = document.Tiles.Ids();
        var types = document.Steps.Where(s => s.Op == "objects").Select(s => s.Type).Distinct(StringComparer.Ordinal).ToList();
        var h = new StringBuilder($"#ifndef CMS_{stem}_H\n#define CMS_{stem}_H\n#include \"retro_gen.h\"\nextern const RetroGenDoc {stem};\n");
        h.Append(CultureInfo.InvariantCulture, $"#define {stem}_WIDTH {document.Width}\n#define {stem}_HEIGHT {document.Height}\n#define {stem}_SEED {document.Seed}U\n");
        for (var i = 0; i < types.Count; i++) h.Append(CultureInfo.InvariantCulture, $"#define {stem}_object_{types[i]} {i}\n");
        h.Append("#endif\n");

        var c = new StringBuilder();
        void Line(FormattableString line) => c.Append(line.ToString(CultureInfo.InvariantCulture)).Append('\n');
        Line($"/* {EditorAssetExport.SizeLine(document.StaticBytes(), platformId)}. */");
        Line($"#include \"{stem}.h\"");
        Line($"static const RetroGenStep {name}_steps[] = {{");
        foreach (var s in document.Steps)
        {
            var where = Array.IndexOf(GeneratorTiles.Names, s.Where);
            int[] p = s.Op switch
            {
                "rooms" => [1, s.Count, s.MinSize, s.MaxSize, s.Attempts],
                "corridors" => [2, s.Style == "straight" ? 1 : 0, s.Doors ? 1 : 0],
                "bsp" => [3, s.Depth, s.MinLeaf],
                "cellular" => [4, s.Fill, s.Iterations, s.Birth, s.Survive],
                "maze" => [5, s.Algorithm == "prim" ? 1 : 0, s.Braid],
                "heightmap" => [6, s.Octaves, s.Scale, s.Thresholds[0], s.Thresholds[1]],
                "scatter" => [7, s.Tile, s.Count, ids[where], s.FarFromStart ? 1 : 0],
                "objects" => [8, types.IndexOf(s.Type), s.Count, ids[where], s.MinDistance],
                "life" => Life(s),
                _ => throw new InvalidDataException("Unknown generator operation."),
            };
            Line($"    {{ {Numbers(p.Concat(Enumerable.Repeat(0, 7 - p.Length)))} }},");
        }
        Line($"}};");
        Line($"static const RetroGenCheck {name}_checks[] = {{");
        if (document.Checks.Count == 0) Line($"    {{ 0, 0, 0 }},");
        foreach (var check in document.Checks)
        {
            var (op, a, b) = check.Op switch
            {
                "connected" => (1, 0, 0),
                "reachable" => (2, Role(check.From), Role(check.To)),
                "minFloor" => (3, check.Percent, 0),
                _ => (4, check.Attempts, 0),
            };
            Line($"    {{ {op}, {a}, {b} }},");
        }
        Line($"}};");
        Line($"const RetroGenDoc {stem} = {{ {document.Width}, {document.Height}, {Numbers(ids)}, {document.Steps.Count}, {document.Checks.Count}, {name}_steps, {name}_checks }};");
        return EditorAssetExport.Pair(stem, h.ToString(), c.ToString());

        int Role(string role) => role == "start" ? 255 : ids[Array.IndexOf(GeneratorTiles.Names, role)];
        static string Numbers(IEnumerable<int> values) => string.Join(", ", values.Select(v => v.ToString(CultureInfo.InvariantCulture)));
        static int[] Life(GeneratorStep s)
        {
            GeneratorDocument.TryLifeMasks(s.Rule, out var birth, out var survive);
            return [9, s.Fill, s.Generations, birth & 255, birth >> 8, survive & 255, survive >> 8];
        }
    }

    public static IReadOnlyDictionary<string, string> ToMaps(GeneratorDocument document, string platformId, int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, 100);
        var errors = document.Validate(platformId, runtime: false).ToList();
        EditorAssetExport.CheckBudget(errors, count * document.Width * document.Height * 2, platformId);
        EditorAssetExport.RequireValid(errors);
        var maps = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < count; i++)
        {
            var level = LevelGenerator.Generate(document, (document.Seed + i) & 65535);
            if (level.Failed) throw new InvalidDataException($"Level {i + 1} could not meet the generator checks.");
            maps.Add(FormattableString.Invariant($"{document.Name}_{i + 1}.cmmap"), level.ToTileMap().ToJson());
        }
        return maps;
    }
}
