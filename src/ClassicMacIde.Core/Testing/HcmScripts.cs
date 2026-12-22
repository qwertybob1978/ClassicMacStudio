using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;

namespace ClassicMacIde.Core.Testing;

/// <summary>
/// The known play-throughs of HCM, derived from the scene and data assets so they follow the room menus: for each case a
/// careful investigation that gathers the clues of every medium and machine lead, and the five endings (win, wrong pair,
/// wrong medium, wrong computer, closing time). Menu numbers come from the scene, so the compact editions get their own.
/// </summary>
internal static class HcmScripts
{
    /// <summary>The topics a careful investigator visits, per room, in an order that satisfies the gates. Absent topics are skipped.</summary>
    private static readonly (string Room, string[] Topics)[] Route =
    [
        ("shop", ["Bargain bin", "Mira's remark", "Order slip"]),
        ("repair", ["Loupe check", "Ruud's remark", "Bench test"]),
        ("library", ["Ines's remark", "Loan card"]),
        ("cafe", ["Visitor's remark", "Guest book"]),
    ];

    public static int CaseCount(IReadOnlyDictionary<string, string> sources) => DataSet.FromJson(sources["hcm.cmdata"]).FindTable("cases")!.Rows.Count;

    public static string? Keys(IReadOnlyDictionary<string, string> sources, int variant, string ending)
    {
        var data = DataSet.FromJson(sources["hcm.cmdata"]);
        var scene = SceneDocument.FromJson(sources["hcm_rooms.cmscene"]);
        var cases = data.FindTable("cases")!.Rows;
        if (variant >= cases.Count) return null;
        int medium = int.Parse(cases[variant][1]), machine = int.Parse(cases[variant][2]);
        int media = data.FindTable("media")!.Rows.Count, machines = data.FindTable("machines")!.Rows.Count;

        string Go(string room) => "g" + (scene.Scenes.FindIndex(scene => scene.Name == room) + 1);
        string Topic(string room, string item)
        {
            var spots = scene.Scenes.First(candidate => candidate.Name == room).Hotspots.Where(spot => spot.Take is { Length: > 0 }).ToList();
            var at = spots.FindIndex(spot => spot.Take == item);
            return at < 0 ? string.Empty : (at + 1).ToString();
        }

        var keys = new System.Text.StringBuilder();
        keys.Append(variant + 1).Append(' ');
        if (ending == "closed")
        {
            for (var i = 0; i < 45; i++) keys.Append("g2g1");
            return keys.ToString();
        }

        // A look at the computers on show in the first gallery: list, first exhibit, its media, and back.
        keys.Append("c12bb");
        foreach (var (room, topics) in Route)
        {
            keys.Append(Go(room));
            foreach (var topic in topics) keys.Append(Topic(room, topic));
        }

        var pickedMedium = ending is "win" or "wrong-machine" ? medium : (medium + 1) % media;
        var pickedMachine = ending is "win" or "wrong-media" ? machine : (machine + 1) % machines;
        keys.Append('a').Append(pickedMedium + 1).Append(pickedMachine + 1).Append('y');
        return keys.ToString();
    }
}
