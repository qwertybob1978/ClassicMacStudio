using System.Text.Json;
using System.Text.RegularExpressions;

namespace ClassicMacIde.Core;

/// <summary>
/// A named set of color tokens for the IDE chrome, editor and panes. The shell
/// maps each token to a brush resource, so a theme never names a control.
/// Platform-specific surfaces (for example the classic Mac window preview)
/// keep their own look and ignore the theme.
/// </summary>
public sealed record IdeTheme
{
    /// <summary>Every token a theme must define, in a stable order.</summary>
    public static readonly IReadOnlyList<string> RequiredTokens =
    [
        "Window",        // main background of panes and windows
        "WindowText",    // primary text
        "Surface",       // raised panel / toolbar background
        "SurfaceBorder", // panel and ribbon-group borders
        "MutedText",     // hint text, captions
        "Accent",        // selection and focus
        "AccentText",    // text on the accent color
        "Hover",         // hovered ribbon/menu item
        "Pressed",       // pressed ribbon item
        "Danger",        // error text and markers
        "EditorBackground",
        "EditorText",
        "EditorLineNumbers",
        "DesignerBackdrop", // the area around the design surface
    ];

    private static readonly Regex ColorPattern =
        new("^#([0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$", RegexOptions.Compiled);

    public IdeTheme(string id, string name, bool isDark, IReadOnlyDictionary<string, string> colors)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(colors);
        foreach (var token in RequiredTokens)
        {
            if (!colors.TryGetValue(token, out var value) || !ColorPattern.IsMatch(value))
            {
                throw new ArgumentException(
                    $"Theme '{id}' needs a #RRGGBB or #AARRGGBB color for token '{token}'.",
                    nameof(colors));
            }
        }

        Id = id;
        Name = name;
        IsDark = isDark;
        Colors = new Dictionary<string, string>(colors, StringComparer.Ordinal);
    }

    public string Id { get; }

    public string Name { get; }

    /// <summary>True when the theme has a dark window background (drives editor highlighting).</summary>
    public bool IsDark { get; }

    public IReadOnlyDictionary<string, string> Colors { get; }

    public static IdeTheme Light { get; } = new(
        "light", "Light", false, new Dictionary<string, string>
        {
            ["Window"] = "#FFFFFF",
            ["WindowText"] = "#1B1B1B",
            ["Surface"] = "#F2F4F7",
            ["SurfaceBorder"] = "#C8D0DB",
            ["MutedText"] = "#555555",
            ["Accent"] = "#2F6DB5",
            ["AccentText"] = "#FFFFFF",
            ["Hover"] = "#E8EFF8",
            ["Pressed"] = "#D5E2F2",
            ["Danger"] = "#B3261E",
            ["EditorBackground"] = "#FFFFFF",
            ["EditorText"] = "#1B1B1B",
            ["EditorLineNumbers"] = "#8A8A8A",
            ["DesignerBackdrop"] = "#303030",
        });

    public static IdeTheme Dark { get; } = new(
        "dark", "Dark", true, new Dictionary<string, string>
        {
            ["Window"] = "#1F2227",
            ["WindowText"] = "#E3E6EB",
            ["Surface"] = "#2A2E35",
            ["SurfaceBorder"] = "#444B56",
            ["MutedText"] = "#9AA3AF",
            ["Accent"] = "#4C8DDB",
            ["AccentText"] = "#FFFFFF",
            ["Hover"] = "#343B46",
            ["Pressed"] = "#3F4958",
            ["Danger"] = "#FF8A80",
            ["EditorBackground"] = "#181A1F",
            ["EditorText"] = "#D7DAE0",
            ["EditorLineNumbers"] = "#6B7280",
            ["DesignerBackdrop"] = "#111316",
        });

    /// <summary>Parses a custom theme file: <c>{ "id", "name", "dark", "colors": { token: "#RRGGBB" } }</c>.</summary>
    public static IdeTheme FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        ThemeFile? file;
        try
        {
            file = JsonSerializer.Deserialize<ThemeFile>(
                json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"The theme file is not valid JSON: {error.Message}", error);
        }

        if (file is null || string.IsNullOrWhiteSpace(file.Id) || string.IsNullOrWhiteSpace(file.Name))
        {
            throw new InvalidDataException("A theme file needs an id and a name.");
        }

        // A custom theme starts from the matching built-in so it may override
        // only some tokens.
        var baseTheme = file.Dark ? Dark : Light;
        var colors = new Dictionary<string, string>(baseTheme.Colors, StringComparer.Ordinal);
        foreach (var (token, value) in file.Colors ?? new Dictionary<string, string>())
        {
            if (!RequiredTokens.Contains(token))
            {
                throw new InvalidDataException($"Theme '{file.Id}' uses unknown token '{token}'.");
            }

            colors[token] = value;
        }

        try
        {
            return new IdeTheme(file.Id, file.Name, file.Dark, colors);
        }
        catch (ArgumentException error)
        {
            throw new InvalidDataException(error.Message, error);
        }
    }

    public string ToJson() => JsonSerializer.Serialize(
        new ThemeFile { Id = Id, Name = Name, Dark = IsDark, Colors = new Dictionary<string, string>(Colors) },
        new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase });

    private sealed class ThemeFile
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        public bool Dark { get; set; }

        public Dictionary<string, string>? Colors { get; set; }
    }
}

/// <summary>Finds built-in themes and custom ones in a themes folder.</summary>
public static class IdeThemeCatalog
{
    public static IReadOnlyList<IdeTheme> BuiltIn { get; } = [IdeTheme.Light, IdeTheme.Dark];

    /// <summary>Default folder for custom <c>*.theme.json</c> files.</summary>
    public static string DefaultFolder()
    {
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        LegacyFolderMigration.CopyIfNew(
            Path.Combine(roaming, LegacyFolderMigration.OldName, "themes"), Path.Combine(roaming, "ClassicStudio", "themes"));
        return Path.Combine(roaming, "ClassicStudio", "themes");
    }

    /// <summary>
    /// Returns built-in themes followed by valid custom themes. A broken file
    /// is skipped and reported through <paramref name="problems"/>.
    /// </summary>
    public static IReadOnlyList<IdeTheme> LoadAll(string? folder, ICollection<string>? problems = null)
    {
        var themes = new List<IdeTheme>(BuiltIn);
        if (folder is null || !Directory.Exists(folder))
        {
            return themes;
        }

        foreach (var path in Directory.EnumerateFiles(folder, "*.theme.json").Order(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var theme = IdeTheme.FromJson(File.ReadAllText(path));
                if (themes.Any(existing => existing.Id == theme.Id))
                {
                    problems?.Add($"{Path.GetFileName(path)}: theme id '{theme.Id}' is already used.");
                    continue;
                }

                themes.Add(theme);
            }
            catch (Exception error) when (error is InvalidDataException or IOException)
            {
                problems?.Add($"{Path.GetFileName(path)}: {error.Message}");
            }
        }

        return themes;
    }

    /// <summary>Finds a theme by id, falling back to Light.</summary>
    public static IdeTheme Find(IEnumerable<IdeTheme> themes, string? id) =>
        themes.FirstOrDefault(theme => string.Equals(theme.Id, id, StringComparison.OrdinalIgnoreCase))
        ?? IdeTheme.Light;
}
