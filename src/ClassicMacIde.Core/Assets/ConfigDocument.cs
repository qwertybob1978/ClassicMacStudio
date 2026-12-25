
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClassicMacIde.Core.Assets;

public sealed class ConfigPlayers
{
    public int Min { get; set; } = 1;
    public int Max { get; set; } = 2;
    public string Mode { get; set; } = "shared";
}

public sealed class ConfigAction
{
    public string Id { get; set; } = "up";
}

public sealed class ConfigBinding
{
    public int Player { get; set; } = 1;
    public string Device { get; set; } = "keyboard";
    public string Action { get; set; } = "up";
    public string? Key { get; set; }
    public int? Button { get; set; }
}

public sealed class ConfigSetting
{
    public string Id { get; set; } = "difficulty";
    public string Label { get; set; } = "Difficulty";
    public string Type { get; set; } = "choice";
    public List<string> Values { get; set; } = ["Easy", "Normal", "Hard"];
    public int Min { get; set; }
    public int Max { get; set; } = 9;
    public ConfigValue Default { get; set; } = 1;
    [JsonIgnore]
    public int DefaultNumber
    {
        get => Default.Value;
        set => Default = Type == "bool" ? new ConfigValue(value, true) : value;
    }
    [JsonIgnore]
    public string Choices
    {
        get => string.Join(" | ", Values);
        set => Values = value.Split('|', StringSplitOptions.TrimEntries).ToList();
    }
}

[JsonConverter(typeof(ConfigValueConverter))]
public readonly record struct ConfigValue(int Value, bool IsBoolean)
{
    public static implicit operator ConfigValue(int value) => new(value, false);
    public static implicit operator ConfigValue(bool value) => new(value ? 1 : 0, true);
}

public sealed class ConfigValueConverter : JsonConverter<ConfigValue>
{
    public override ConfigValue Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.True => true,
            JsonTokenType.False => false,
            JsonTokenType.Number when reader.TryGetInt32(out var value) => value,
            _ => throw new JsonException("A setting default must be an integer or a boolean."),
        };

    public override void Write(Utf8JsonWriter writer, ConfigValue value, JsonSerializerOptions options)
    {
        if (value.IsBoolean && value.Value is 0 or 1) writer.WriteBooleanValue(value.Value != 0);
        else writer.WriteNumberValue(value.Value);
    }
}

public sealed class ConfigSerial
{
    public bool Enabled { get; set; }
    public int Port { get; set; } = 1;
    public int Baud { get; set; } = 9600;
}

public sealed class ConfigDocument
{
    public const int CurrentVersion = 1;
    public const string FileExtension = ".cmcfg";
    public static IReadOnlyList<string> Devices { get; } = ["keyboard", "joystick1", "joystick2", "mouse", "paddle"];
    public static IReadOnlyList<string> Modes { get; } = ["shared", "split", "turns", "link"];
    public static IReadOnlyList<int> BaudRates { get; } = [300, 1200, 2400, 9600, 19200, 38400];
    private static readonly string[] SpecialKeys = ["UP", "DOWN", "LEFT", "RIGHT", .. Enumerable.Range(1, 10).Select(i => "F" + i)];

    public int Version { get; set; } = CurrentVersion;
    public string Name { get; set; } = "options";
    public ConfigPlayers Players { get; set; } = new();
    public List<ConfigAction> Actions { get; set; } = [];
    public List<ConfigBinding> Bindings { get; set; } = [];
    public List<ConfigSetting> Settings { get; set; } = [];
    public ConfigSerial Serial { get; set; } = new();

    public string ToJson() => JsonSerializer.Serialize(this, GameAssetJson.CamelCaseOptions);
    public static ConfigDocument FromJson(string json)
    {
        var config = GameAssetJson.Read<ConfigDocument>(json, "config", d => d.Version, CurrentVersion);
        if (config.Name is null || config.Players is null || config.Serial is null || config.Actions is null ||
            config.Actions.Any(a => a?.Id is null) || config.Bindings is null ||
            config.Bindings.Any(b => b?.Device is null || b.Action is null) || config.Settings is null ||
            config.Settings.Any(s => s?.Id is null || s.Label is null || s.Values is null || s.Values.Any(v => v is null)))
            throw new InvalidDataException("A config needs its name, player and serial settings, actions, bindings and options tables.");
        return config;
    }
    public static ConfigDocument Load(string path) => FromJson(File.ReadAllText(path));
    public void Save(string path) => File.WriteAllText(path, ToJson());

    public static int KeyCode(string? key)
    {
        key = key?.ToUpperInvariant();
        if (key is { Length: 1 } && char.IsAsciiLetterOrDigit(key[0])) return key[0];
        if (key == "SPACE") return 32;
        if (key == "ENTER") return 13;
        if (key == "ESC") return 27;
        var index = Array.IndexOf(SpecialKeys, key);
        return index < 0 ? 0 : 272 + index;
    }

    public static bool SupportsDevice(string platformId, string device) => device switch
    {
        "keyboard" => EditorAssetExport.IsSupported(platformId),
        "joystick1" or "joystick2" => Platforms.PlatformFamily.Base(platformId) is "dos-x86" or "amiga" or "c64" or "c128" or "msx" or "atari8" or "zx-spectrum" or "atari-st" or "nes" or "sms" or "gamegear" or "lynx" or "megadrive",
        "mouse" => platformId is "dos-x86" or "amiga",
        "paddle" => platformId == "apple2",
        _ => false,
    };

    public static bool SupportsSplit(string platformId) => platformId is "mac" or "dos-x86" or "amiga";

    // The guest serial component in this IDE currently targets the Macintosh Modem and Printer ports.
    public static int MaxBaud(string platformId) => platformId == "mac" ? 38400 : 0;

    public int StaticBytes() =>
        Math.Max(1, Bindings.Count) * 6 + Math.Max(1, Settings.Count) * 20 + Settings.Sum(s =>
            s.Label.Length + 1 + (s.Type == "choice" ? s.Values.Sum(v => v.Length + 1 + 4) : 0)) + 48;

    public IReadOnlyDictionary<int, string> Conflicts()
    {
        var result = new Dictionary<int, string>();
        foreach (var group in Bindings.Select((binding, index) => (binding, index))
            .Where(item => item.binding.Device == "keyboard" && KeyCode(item.binding.Key) != 0)
            .GroupBy(item => KeyCode(item.binding.Key)))
        {
            if (group.Select(item => (item.binding.Player, item.binding.Action)).Distinct().Count() < 2) continue;
            var description = $"{group.First().binding.Key}: " + string.Join(", ", group.Select(item => $"player {item.binding.Player}/{item.binding.Action}"));
            foreach (var item in group) result[item.index] = description;
        }
        return result;
    }

    public IReadOnlyList<string> Validate(string? platformId = null)
    {
        var errors = new List<string>();
        if (!GameAssetJson.IsIdentifier(Name)) errors.Add("The config name must be a C identifier.");
        if (Players.Min is < 1 or > 4 || Players.Max is < 1 or > 4 || Players.Min > Players.Max)
            errors.Add("Use 1 to 4 players, with maximum at least minimum.");
        if (!Modes.Contains(Players.Mode)) errors.Add("Choose shared, split, turns or link.");
        if (Players.Mode == "split" && platformId is not null && !SupportsSplit(platformId)) errors.Add("Split screen is unavailable on this target.");
        if (Players.Mode == "link" && !Serial.Enabled) errors.Add("Link mode requires an enabled serial port.");
        if (!BaudRates.Contains(Serial.Baud)) errors.Add("Use a supported serial baud rate.");
        if (Serial.Port is < 1 or > 2) errors.Add("Serial port must be 1 (Modem) or 2 (Printer).");
        if (Serial.Enabled && platformId is not null && Serial.Baud > MaxBaud(platformId))
            errors.Add(MaxBaud(platformId) == 0 ? "Serial link is unavailable on this target." : "The baud rate exceeds the target limit.");
        if (Actions.Count is < 1 or > 16) errors.Add("Use 1 to 16 actions.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < Actions.Count; i++)
            if (!GameAssetJson.IsIdentifier(Actions[i].Id) || !ids.Add(Actions[i].Id))
                errors.Add($"Action {i + 1}: use a unique C identifier.");
        var conflicts = Conflicts();
        var bindings = new HashSet<(int Player, string Device, string Action, int Code)>();
        for (var i = 0; i < Bindings.Count; i++)
        {
            var b = Bindings[i];
            var label = $"Binding {i + 1}";
            if (b.Player < 1 || b.Player > Math.Min(4, Players.Max)) errors.Add($"{label}: player is out of range.");
            if (!ids.Contains(b.Action)) errors.Add($"{label}: action '{b.Action}' does not exist.");
            if (!Devices.Contains(b.Device)) errors.Add($"{label}: unknown input device '{b.Device}'.");
            else if (platformId is not null && !SupportsDevice(platformId, b.Device))
                errors.Add($"{label}: {b.Device} is unavailable on {platformId}.");
            var code = b.Device == "keyboard" ? KeyCode(b.Key) : b.Button ?? 0;
            if (b.Device == "keyboard")
            {
                if (code == 0 || b.Button is not null) errors.Add($"{label}: choose a supported keyboard key.");
                if (conflicts.TryGetValue(i, out var conflict)) errors.Add($"{label}: key conflict, {conflict}.");
            }
            else if (b.Key is not null || !ValidButton(b.Device, code))
                errors.Add($"{label}: choose a supported button or direction for {b.Device}.");
            if (!bindings.Add((b.Player, b.Device, b.Action, code))) errors.Add($"{label}: this binding already exists.");
        }

        for (var player = 1; player <= Math.Min(4, Players.Max); player++)
        foreach (var action in ids)
            if (!bindings.Any(b => b.Player == player && b.Action == action && b.Code != 0))
                errors.Add($"Player {player}: action '{action}' needs a binding.");

        if (Settings.Count > 32) errors.Add("Use at most 32 settings.");
        ids.Clear();
        for (var i = 0; i < Settings.Count; i++)
        {
            var setting = Settings[i];
            var label = $"Setting {i + 1}";
            if (!GameAssetJson.IsIdentifier(setting.Id) || !ids.Add(setting.Id)) errors.Add($"{label}: use a unique C identifier.");
            if (string.IsNullOrWhiteSpace(setting.Label) || setting.Label.Length > 24) errors.Add($"{label}: label must have 1 to 24 characters.");
            var value = setting.Default.Value;
            switch (setting.Type)
            {
                case "choice":
                    if (setting.Values.Count is < 2 or > 8 || setting.Values.Any(string.IsNullOrWhiteSpace))
                        errors.Add($"{label}: use 2 to 8 nonempty choices.");
                    if (setting.Default.IsBoolean || value < 0 || value >= setting.Values.Count) errors.Add($"{label}: default must be a valid choice index.");
                    break;
                case "number":
                    if (setting.Min < 0 || setting.Max > 65535 || setting.Min > setting.Max || setting.Default.IsBoolean || value < setting.Min || value > setting.Max)
                        errors.Add($"{label}: use a minimum, maximum and default within 0 to 65535, with default in range.");
                    break;
                case "bool":
                    if (!setting.Default.IsBoolean || value is < 0 or > 1) errors.Add($"{label}: default must be true or false.");
                    break;
                default: errors.Add($"{label}: choose choice, number or bool."); break;
            }
        }
        EditorAssetExport.CheckBudget(errors, StaticBytes(), platformId);
        return errors;
    }

    public static bool ValidButton(string device, int button) => device switch
    {
        "joystick1" or "joystick2" => button is 1 or 2 or >= 5 and <= 8,
        "mouse" => button is >= 1 and <= 3,
        "paddle" => button is 1 or 2 or >= 5 and <= 8,
        _ => false,
    };

    public IReadOnlyList<string> PortabilityWarnings(string selectedTarget) =>
        Bindings.Select(b => b.Device).Where(d => d != "keyboard").Distinct(StringComparer.Ordinal)
            .Select(d => (Device: d, Targets: new[] { "mac", "dos-x86", "amiga", "c64", "apple2", "cpm-z80", "atari-st", "msx", "archimedes" }
                .Where(p => p != selectedTarget && !SupportsDevice(p, d)).ToArray()))
            .Where(item => item.Targets.Length > 0)
            .Select(item => $"{item.Device} is unavailable on {string.Join(", ", item.Targets)}.").ToArray();

    public static ConfigDocument Sample(string platformId = "mac")
    {
        var config = new ConfigDocument
        {
            Actions = [new() { Id = "up" }, new() { Id = "down" }, new() { Id = "fire" }],
            Settings =
            [
                new() { Id = "speed", Label = "Speed", Values = ["Slow", "Normal", "Fast"] },
                new() { Id = "points", Label = "Points to win", Type = "number", Min = 1, Max = 9, Default = 5 },
                new() { Id = "two_players", Label = "Two players", Type = "bool", Default = false },
            ],
        };
        config.Bindings = config.Preset("WASD + arrows");
        if (SupportsDevice(platformId, "joystick2")) config.Bindings.AddRange(config.Preset("Joystick only"));
        return config;
    }

    public List<ConfigBinding> Preset(string preset)
    {
        var result = new List<ConfigBinding>();
        string[][] keyboard = [["W", "S", "A", "D", "SPACE"], ["UP", "DOWN", "LEFT", "RIGHT", "ENTER"],
            ["I", "K", "J", "L", "U"], ["8", "5", "4", "6", "0"]];
        string[] actions = ["up", "down", "left", "right", "fire"];
        for (var player = 1; player <= Math.Min(Players.Max, 4); player++)
        for (var i = 0; i < actions.Length; i++)
        {
            if (!Actions.Any(a => a.Id == actions[i])) continue;
            if (preset == "Joystick only")
            {
                if (player <= 2) result.Add(new() { Player = player, Action = actions[i], Device = "joystick" + player, Button = i == 4 ? 1 : i + 5 });
            }
            else result.Add(new() { Player = player, Action = actions[i], Key = keyboard[player - 1][i] });
        }
        return result;
    }
}
