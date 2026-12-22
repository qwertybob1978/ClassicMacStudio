using System.Text;

namespace ClassicMacIde.Core.Assets;

/// <summary>An area of a scene the player can look at, use, take from or walk through.</summary>
public sealed class Hotspot
{
    public string Name { get; set; } = "hotspot";

    public int X { get; set; }

    public int Y { get; set; }

    public int Width { get; set; } = 32;

    public int Height { get; set; } = 32;

    /// <summary>Text shown for Look.</summary>
    public string Look { get; set; } = string.Empty;

    /// <summary>Text shown for Use.</summary>
    public string Use { get; set; } = string.Empty;

    /// <summary>Name of an inventory item picked up by using this hotspot (empty for none).</summary>
    public string Take { get; set; } = string.Empty;

    /// <summary>Name of the inventory item the player must hold to use this hotspot (empty for none).</summary>
    public string Needs { get; set; } = string.Empty;

    /// <summary>Name of the scene this hotspot leads to (empty for none).</summary>
    public string Goto { get; set; } = string.Empty;
}

public sealed class InventoryItem
{
    public string Name { get; set; } = "item";

    public string Description { get; set; } = string.Empty;
}

public sealed class Scene
{
    public string Name { get; set; } = "room1";

    /// <summary>Sprite or image asset file used as the backdrop (empty for a plain screen).</summary>
    public string Background { get; set; } = string.Empty;

    public List<Hotspot> Hotspots { get; set; } = [];
}

/// <summary>What <see cref="SceneDocument.Playthrough"/> found by walking every scene with every item the player can get.</summary>
public sealed record SceneReport(IReadOnlyList<string> UnreachableScenes, IReadOnlyList<string> UnobtainableItems, IReadOnlyList<string> DeadHotspots)
{
    public bool IsPlayable => UnreachableScenes.Count == 0 && UnobtainableItems.Count == 0 && DeadHotspots.Count == 0;
}

/// <summary>
/// A graphic adventure: scenes with hotspots, an inventory and the exits between rooms. Stored as versioned JSON
/// (.cmscene) and exported as C tables; <see cref="Playthrough"/> proves every room and item can be reached.
/// </summary>
public sealed class SceneDocument
{
    public const int CurrentVersion = 1;
    public const string FileExtension = ".cmscene";
    public const int MaxItems = 30;
    public const int None = 255;

    public int Version { get; set; } = CurrentVersion;

    public string Name { get; set; } = "adventure1";

    /// <summary>The screen the scenes are drawn for.</summary>
    public int ScreenWidth { get; set; } = 320;

    public int ScreenHeight { get; set; } = 200;

    public string Start { get; set; } = "room1";

    public List<InventoryItem> Items { get; set; } = [];

    public List<Scene> Scenes { get; set; } = [];

    public string ToJson() => System.Text.Json.JsonSerializer.Serialize(this, GameAssetJson.Options);

    public static SceneDocument FromJson(string json) => GameAssetJson.Read<SceneDocument>(json, "scene", d => d.Version, CurrentVersion);

    public static SceneDocument Load(string path) => FromJson(File.ReadAllText(path));

    public void Save(string path) => File.WriteAllText(path, ToJson());

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (!GameAssetJson.IsIdentifier(Name)) errors.Add("The adventure name must be a C identifier.");
        if (ScreenWidth < 8 || ScreenHeight < 8 || ScreenWidth > 1024 || ScreenHeight > 1024) errors.Add("Use a screen size between 8 and 1024.");
        if (Scenes.Count is < 1 or > 200) errors.Add("An adventure needs 1 to 200 scenes.");
        if (Items.Count > MaxItems) errors.Add($"An adventure holds at most {MaxItems} items.");
        foreach (var group in Scenes.GroupBy(scene => scene.Name).Where(group => group.Count() > 1))
        {
            errors.Add($"Scene '{group.Key}' is defined twice.");
        }

        foreach (var group in Items.GroupBy(item => item.Name).Where(group => group.Count() > 1))
        {
            errors.Add($"Item '{group.Key}' is defined twice.");
        }

        if (Scenes.All(scene => scene.Name != Start)) errors.Add($"The start scene '{Start}' does not exist.");
        foreach (var scene in Scenes)
        {
            if (!GameAssetJson.IsIdentifier(scene.Name)) errors.Add($"Scene name '{scene.Name}' must be a C identifier.");
            if (scene.Hotspots.Count > 64) errors.Add($"Scene '{scene.Name}' has more than 64 hotspots.");
            foreach (var spot in scene.Hotspots)
            {
                var label = $"{scene.Name}/{spot.Name}";
                if (string.IsNullOrWhiteSpace(spot.Name)) errors.Add($"A hotspot of '{scene.Name}' has no name.");
                if (spot.Width < 1 || spot.Height < 1 || spot.X < 0 || spot.Y < 0 || spot.X + spot.Width > ScreenWidth || spot.Y + spot.Height > ScreenHeight)
                {
                    errors.Add($"{label}: the area lies outside the {ScreenWidth}x{ScreenHeight} screen.");
                }

                if (spot.Goto.Length > 0 && Scenes.All(other => other.Name != spot.Goto)) errors.Add($"{label}: goes to the unknown scene '{spot.Goto}'.");
                if (spot.Take.Length > 0 && Items.All(item => item.Name != spot.Take)) errors.Add($"{label}: takes the unknown item '{spot.Take}'.");
                if (spot.Needs.Length > 0 && Items.All(item => item.Name != spot.Needs)) errors.Add($"{label}: needs the unknown item '{spot.Needs}'.");
            }
        }

        return errors;
    }

    /// <summary>
    /// Plays every reachable (scene, inventory) combination: follows exits, picks up items and respects the items hotspots
    /// need. Reports scenes never entered, items never obtainable and hotspots that can never be used.
    /// </summary>
    public SceneReport Playthrough()
    {
        var problems = Validate();
        if (problems.Count > 0) throw new InvalidDataException(problems[0]);

        var itemIndex = Items.Select((item, index) => (item.Name, index)).ToDictionary(pair => pair.Name, pair => pair.index);
        var sceneByName = Scenes.ToDictionary(scene => scene.Name);
        var visited = new HashSet<(string Scene, uint Items)>();
        var usedSpots = new HashSet<Hotspot>();
        var enteredScenes = new HashSet<string>();
        var gotItems = 0u;
        var queue = new Queue<(string Scene, uint Items)>();
        queue.Enqueue((Start, 0));
        visited.Add((Start, 0));
        while (queue.TryDequeue(out var state))
        {
            enteredScenes.Add(state.Scene);
            foreach (var spot in sceneByName[state.Scene].Hotspots)
            {
                if (spot.Needs.Length > 0 && (state.Items & (1u << itemIndex[spot.Needs])) == 0) continue;
                var items = state.Items;
                var scene = state.Scene;
                var acts = false;
                if (spot.Take.Length > 0)
                {
                    items |= 1u << itemIndex[spot.Take];
                    acts = true;
                }

                if (spot.Goto.Length > 0)
                {
                    scene = spot.Goto;
                    acts = true;
                }

                if (acts) usedSpots.Add(spot);
                gotItems |= items;
                if (visited.Add((scene, items))) queue.Enqueue((scene, items));
            }
        }

        var dead = Scenes.Where(scene => enteredScenes.Contains(scene.Name))
            .SelectMany(scene => scene.Hotspots.Where(spot => (spot.Take.Length > 0 || spot.Goto.Length > 0) && !usedSpots.Contains(spot)).Select(spot => $"{scene.Name}/{spot.Name}"))
            .ToArray();
        return new SceneReport(
            Scenes.Where(scene => !enteredScenes.Contains(scene.Name)).Select(scene => scene.Name).ToArray(),
            Items.Where((item, index) => (gotItems & (1u << index)) == 0).Select(item => item.Name).ToArray(),
            dead);
    }

    /// <summary>Exports scene, hotspot and item tables as portable C89; coordinates are 16-bit so every screen size fits.</summary>
    public string ToC(string platformId)
    {
        var problems = Validate();
        if (problems.Count > 0) throw new ArgumentException("The adventure is not valid: " + problems[0]);

        var name = Name;
        var prefix = GameAssetJson.Upper(name);
        var text = new StringBuilder();
        text.AppendLine($"/* {platformId}: adventure '{name}' (generated by the Scene editor) */");
        text.AppendLine($"#define {prefix}_SCREEN_WIDTH {ScreenWidth}");
        text.AppendLine($"#define {prefix}_SCREEN_HEIGHT {ScreenHeight}");
        text.AppendLine($"#define {prefix}_SCENES {Scenes.Count}");
        text.AppendLine($"#define {prefix}_ITEMS {Items.Count}");
        text.AppendLine($"#define {prefix}_NONE {None}");
        text.AppendLine($"#define {prefix}_START {Scenes.FindIndex(scene => scene.Name == Start)}");
        for (var i = 0; i < Scenes.Count; i++) text.AppendLine($"#define {prefix}_SCENE_{GameAssetJson.Upper(Scenes[i].Name)} {i}");
        for (var i = 0; i < Items.Count; i++) text.AppendLine($"#define {prefix}_ITEM_{GameAssetJson.Upper(Regex(Items[i].Name))} {i}");

        var spots = Scenes.SelectMany((scene, sceneIndex) => scene.Hotspots.Select(spot => (sceneIndex, spot))).ToArray();
        text.AppendLine($"#define {prefix}_HOTSPOTS {spots.Length}");
        text.AppendLine($"/* {name}_hot_rect: x, y, width, height per hotspot; {name}_hot_scene: owning scene; hot_goto / hot_take / hot_needs: index or {None} */");
        text.Append(GameAssetJson.Words(name + "_hot_rect", spots.SelectMany(pair => new[] { pair.spot.X, pair.spot.Y, pair.spot.Width, pair.spot.Height }).ToArray(), 8));
        text.Append(GameAssetJson.Bytes(name + "_hot_scene", spots.Select(pair => (byte)pair.sceneIndex).ToArray()));
        text.Append(GameAssetJson.Bytes(name + "_hot_goto", spots.Select(pair => Index(Scenes.FindIndex(scene => scene.Name == pair.spot.Goto))).ToArray()));
        text.Append(GameAssetJson.Bytes(name + "_hot_take", spots.Select(pair => Index(Items.FindIndex(item => item.Name == pair.spot.Take))).ToArray()));
        text.Append(GameAssetJson.Bytes(name + "_hot_needs", spots.Select(pair => Index(Items.FindIndex(item => item.Name == pair.spot.Needs))).ToArray()));
        text.Append(GameAssetJson.Strings(name + "_scene_names", Scenes.Select(scene => scene.Name).ToArray()));
        text.Append(GameAssetJson.Strings(name + "_scene_backgrounds", Scenes.Select(scene => scene.Background).ToArray()));
        text.Append(GameAssetJson.Strings(name + "_hot_names", spots.Select(pair => pair.spot.Name).ToArray()));
        text.Append(GameAssetJson.Strings(name + "_hot_look", spots.Select(pair => pair.spot.Look).ToArray()));
        text.Append(GameAssetJson.Strings(name + "_hot_use", spots.Select(pair => pair.spot.Use).ToArray()));
        text.Append(GameAssetJson.Strings(name + "_item_names", Items.Select(item => item.Name).ToArray()));
        text.Append(GameAssetJson.Strings(name + "_item_text", Items.Select(item => item.Description).ToArray()));
        return text.ToString();

        static byte Index(int index) => index < 0 ? (byte)None : (byte)index;
        static string Regex(string value) => new(value.Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_').ToArray());
    }

    public static SceneDocument Sample() => new()
    {
        Name = "cabin",
        Start = "porch",
        Items = [new() { Name = "key", Description = "A small brass key." }],
        Scenes =
        [
            new()
            {
                Name = "porch",
                Hotspots =
                [
                    new() { Name = "door", X = 120, Y = 40, Width = 80, Height = 120, Look = "A locked oak door.", Needs = "key", Goto = "hall" },
                    new() { Name = "mat", X = 20, Y = 150, Width = 70, Height = 30, Look = "A worn welcome mat.", Use = "You lift the mat and find a key.", Take = "key" },
                ],
            },
            new() { Name = "hall", Hotspots = [new() { Name = "exit", X = 0, Y = 40, Width = 40, Height = 120, Look = "Back outside.", Goto = "porch" }] },
        ],
    };
}
