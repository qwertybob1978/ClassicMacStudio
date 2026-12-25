namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>The native pictures of each game, in the order of its tile ids.</summary>
internal static partial class MonoGameArt
{
    private static readonly Dictionary<string, (string Stem, Picture[] Pictures)> Games = new()
    {
        [PortableGameTemplate.DepotId] = ("depot", Depot()),
    };

    private static Picture Tile(string name, int id, string shapes) => new(name, id, 1, 1, false, shapes);

    private static Picture Big(string name, int id, string shapes) => new(name, id, 2, 2, false, shapes);

    private static Picture Actor(string name, int id, string shapes) => new(name, id, 1, 1, true, shapes);

    private static Picture[] Depot()
    {
        const string worker = "b 13 3 6 6; -b 14 5 1 2; -b 17 5 1 2; b 11 10 10 9; b 8 11 3 7; b 21 11 3 7; b 12 19 3 6; " +
                              "b 17 19 3 6; b 11 25 4 2; b 17 25 4 2; -b 11 15 10 1";
        const string braces = "r 4 4 24 20; l 5 5 26 22; l 26 5 5 22";
        return
        [
            Big("floor", 0, "b 7 7 1 1; b 23 21 1 1"),
            Big("wall", 4, "b 0 0 32 6; b 0 7 32 6; b 0 14 32 6; b 0 21 32 6; -b 8 0 1 6; -b 24 0 1 6; -b 0 7 1 6; -b 16 7 1 6; " +
                           "-b 8 14 1 6; -b 24 14 1 6; -b 0 21 1 6; -b 16 21 1 6"),
            Big("goal", 8, "p 16 3 29 14 16 25 3 14; -p 16 7 24 14 16 21 8 14; e 16 14 3 3"),
            Big("crate", 12, "r 1 1 30 26; " + braces),
            Big("crate_done", 16, "b 1 1 30 26; -r 4 4 24 20; -l 5 5 26 22; -l 26 5 5 22"),
            Big("worker", 20, worker),
            Big("worker_goal", 24, worker + "; b 0 0 5 2; b 27 0 5 2; b 0 26 5 2; b 27 26 5 2"),
        ];
    }
}
