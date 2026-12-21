using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;

namespace ClassicMacIde.Core.Platforms.Source;

internal static class PortableGameTemplate
{
    internal const string PuzzleId = "portable-puzzle";
    internal const string HarborId = "harbor-management";
    internal const string WatershedId = "watershed-strategy";
    internal const string TouchlineId = "touchline-football";
    internal const string DepotId = "depot-shift";

    internal static RetroProjectTemplate Harbor { get; } = new(
        HarborId, "Breakwater Ledger", "Trade cargo and run a coastal shipping business.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Watershed { get; } = new(
        WatershedId, "Watershed Councils", "Explore a river basin and build a realm in a turn-based strategy game.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Touchline { get; } = new(
        TouchlineId, "Touchline Cup", "Play a short turn-based football match against a CPU club.", RetroSoftwareType.Game);

    internal static RetroProjectTemplate Depot { get; } = new(
        DepotId, "Depot Shift", "Push crates onto marked spaces in a warehouse puzzle.", RetroSoftwareType.Game);

    internal static bool IsGame(string templateId) => templateId is PuzzleId or HarborId or WatershedId or TouchlineId or DepotId;

    internal static Dictionary<string, string> ReadSourceFiles(string backend, string templateId = PuzzleId)
    {
        var assembly = typeof(PortableGameTemplate).Assembly;
        var sources = new Dictionary<string, string>();
        var drawing = backend is "retro_game_cc65.c" or "retro_game_cpm.c"
            ? "retro_text_cells.h"
            : "retro_bitmap.h";
        string[] gameFiles = templateId switch
        {
            HarborId => ["harbor_main.c", "management_engine.h", "harbor.cmdata"],
            WatershedId => ["watershed_main.c", "strategy_engine.h", "watershed.cmhex"],
            TouchlineId => ["touchline_main.c", "football_engine.h", "touchline.cmdata"],
            DepotId => ["depot_main.c", "depot_engine.h", "depot.cmdata"],
            _ => ["main.c", "puzzle_level.h"],
        };
        foreach (var fileName in gameFiles.Concat(["retro_game.h", backend, drawing]))
        {
            using var stream = assembly.GetManifestResourceStream($"ClassicMacIde.Games.{fileName}")
                ?? throw new InvalidOperationException($"Missing game template resource '{fileName}'.");
            using var reader = new StreamReader(stream);
            sources.Add(fileName.EndsWith("_main.c", StringComparison.Ordinal) ? "main.c" : fileName, reader.ReadToEnd());
        }
        var dataName = templateId switch
        {
            HarborId => "harbor",
            TouchlineId => "touchline",
            _ => null,
        };
        if (dataName is not null)
        {
            sources[dataName + "_data.h"] = DataTableExporters.ToC(DataSet.FromJson(sources[dataName + ".cmdata"]));
        }
        if (templateId == DepotId)
        {
            sources["depot_data.h"] = DepotLevelPack.Export(DataSet.FromJson(sources["depot.cmdata"]));
        }
        if (templateId == WatershedId)
        {
            sources["watershed_map.h"] = HexMapExporters.ToC(HexMap.FromJson(sources["watershed.cmhex"]), "mac");
        }
        return sources;
    }
}
