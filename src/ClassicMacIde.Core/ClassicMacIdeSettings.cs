using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClassicMacIde.Core;

/// <summary>
/// Per-user IDE settings stored outside any project. Every property has a
/// safe default so an old, partial or hand-edited file still loads.
/// </summary>
public sealed record ClassicMacIdeSettings
{
    public const int CurrentVersion = 1;
    public const int MaxRecentProjects = 20;

    public int Version { get; init; } = CurrentVersion;

    /// <summary>Most recently used project paths, newest first.</summary>
    public IReadOnlyList<string> RecentProjects { get; init; } = [];

    /// <summary>When each recent project was last opened (UTC), by full path; see <see cref="RecentProjectCatalog"/>.</summary>
    public IReadOnlyDictionary<string, DateTimeOffset> RecentProjectOpened { get; init; } =
        new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether the start wizard (open recent / create new) is shown when the IDE starts without a project.</summary>
    public bool ShowStartWizard { get; init; } = true;

    /// <summary>The folder the New Project wizard last created a project in.</summary>
    public string? LastProjectLocation { get; init; }

    /// <summary>Selected emulator name (<see cref="MacEmulator"/>).</summary>
    public string Emulator { get; init; } = nameof(MacEmulator.MiniVmac);

    /// <summary>Which emulator Build &amp; Run uses for DOS projects: <c>dosbox-x</c> or <c>pcem</c>.</summary>
    public string DosEmulator { get; init; } = "dosbox-x";

    public string? BasiliskSerialA { get; init; }

    public string? BasiliskSerialB { get; init; }

    /// <summary>Selected IDE theme id (see <see cref="IdeThemeCatalog"/>).</summary>
    public string Theme { get; init; } = "light";

    /// <summary>AI assistant provider: <c>anthropic</c> or <c>openai</c> (any OpenAI-compatible service).</summary>
    public string AiProvider { get; init; } = "anthropic";

    /// <summary>Model name sent to the provider; empty means the provider default.</summary>
    public string AiModel { get; init; } = string.Empty;

    /// <summary>Base URL for the OpenAI-compatible provider (for example a local server).</summary>
    public string AiBaseUrl { get; init; } = "https://api.openai.com/v1";

    /// <summary>Per provider id (see <c>AiProviderCatalog</c>): the model and base URL last used with it, so switching providers keeps each setup.</summary>
    public IReadOnlyDictionary<string, AiConnectionSetting> AiConnections { get; init; } =
        new Dictionary<string, AiConnectionSetting>();

    /// <summary>Ids of the selected assistant personality levels (see <c>AiPersonalityCatalog</c>).</summary>
    public IReadOnlyList<string> AiPersonalities { get; init; } = ["helpful", "descriptive", "retro"];

    /// <summary>Whether the animated assistant pet Codifractic is shown in the Assistant pane.</summary>
    public bool AiShowPet { get; init; }

    /// <summary>Code completion, IntelliCode and the AI code helpers of the C editor (Tools &gt; Options &gt; Code assistance).</summary>
    public CodeAssist.CodeAssistSettings CodeAssist { get; init; } = new();

    public Platforms.Toolchains.FloppyHardwareSettings FloppyHardware { get; init; } = new();

    /// <summary>Whether the assistant may read and edit the open project (every edit still needs approval).</summary>
    public bool AiProjectTools { get; init; } = true;

    /// <summary>
    /// The address feedback and crash reports are mailed to. Empty by default: with no address the feedback form and the crash
    /// dialog only offer copying or saving the report. Set it in Tools &gt; Options or here.
    /// </summary>
    public string FeedbackEmail { get; init; } = string.Empty;

    /// <summary>Address (name or IP) of the Commodore 64 Ultimate the "Run on hardware" command deploys to. The network password is not here: it is in the credential store.</summary>
    public string UltimateAddress { get; init; } = string.Empty;

    /// <summary>Board model of the device (<c>u64</c> or <c>elite2</c>): decides what a speed index means.</summary>
    public string UltimateBoard { get; init; } = "u64";

    /// <summary>The CPU speed index (0 to 15) to request on the device before running.</summary>
    public int UltimateSpeedIndex { get; init; } = 10;

    /// <summary>Whether the requested speed index is sent to the device before a program is started.</summary>
    public bool UltimateApplySpeed { get; init; }

    /// <summary>Optional path on the device (USB stick or /flash) for the file-route fallback of run_prg.</summary>
    public string UltimateDeviceFile { get; init; } = string.Empty;

    public bool ToolboxPaneVisible { get; init; } = true;

    public bool InspectorPaneVisible { get; init; } = true;

    public bool BuildOutputVisible { get; init; }

    public bool SnapToGrid { get; init; } = true;

    public int GridSpacing { get; init; } = 8;

    /// <summary>Designer zoom: <c>Fit</c> or a percentage such as <c>150%</c>.</summary>
    public string Zoom { get; init; } = "Fit";

    public bool RulersVisible { get; init; } = true;

    /// <summary>Name of the audio output the Sound tab previews through; empty means the system default.</summary>
    public string SoundOutputDevice { get; init; } = string.Empty;

    /// <summary>Window placement, or null to use the default size.</summary>
    public WindowPlacement? Window { get; init; }

    /// <summary>
    /// Optional tool path overrides by tool name (for example
    /// <c>retro68</c>, <c>minivmac</c>, <c>basilisk</c>, <c>rom</c>).
    /// Stored for later use by the toolchain locator; build scripts do not
    /// read them yet.
    /// </summary>
    public IReadOnlyDictionary<string, string> ToolPaths { get; init; } =
        new Dictionary<string, string>();

    /// <summary>Returns settings with <paramref name="path"/> moved to the front of the recent list.</summary>
    public ClassicMacIdeSettings WithRecentProject(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var full = Path.GetFullPath(path);
        var recent = RecentProjects
            .Where(existing => !string.Equals(
                existing, full, StringComparison.OrdinalIgnoreCase))
            .Prepend(full)
            .Take(MaxRecentProjects)
            .ToArray();
        var opened = new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);
        foreach (var kept in recent)
        {
            if (string.Equals(kept, full, StringComparison.OrdinalIgnoreCase))
            {
                opened[kept] = DateTimeOffset.UtcNow;
            }
            else if (RecentProjectOpened.TryGetValue(kept, out var when))
            {
                opened[kept] = when;
            }
        }

        return this with { RecentProjects = recent, RecentProjectOpened = opened };
    }

    /// <summary>Returns settings without <paramref name="path"/> in the recent list.</summary>
    public ClassicMacIdeSettings WithoutRecentProject(string path) =>
        this with
        {
            RecentProjects = RecentProjects
                .Where(existing => !string.Equals(
                    existing, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
                .ToArray(),
        };
}

public sealed record WindowPlacement(
    double Left,
    double Top,
    double Width,
    double Height,
    bool Maximized);

/// <summary>Reads and writes <see cref="ClassicMacIdeSettings"/> as JSON.</summary>
public sealed class ClassicMacIdeSettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public ClassicMacIdeSettingsStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Path = path;
    }

    public string Path { get; }

    /// <summary>Environment variable that redirects the per-user data directory.</summary>
    public const string DataDirectoryVariable = "CLASSICSTUDIO_DATA_DIR";

    /// <summary>
    /// The default per-user location: <c>%LOCALAPPDATA%\ClassicStudio</c>,
    /// or the directory named by <see cref="DataDirectoryVariable"/>.
    /// </summary>
    public static string DefaultPath()
    {
        var overrideDirectory =
            Environment.GetEnvironmentVariable(DataDirectoryVariable);
        var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(overrideDirectory))
        {
            LegacyFolderMigration.CopyIfNew(
                System.IO.Path.Combine(localData, LegacyFolderMigration.OldName),
                System.IO.Path.Combine(localData, "ClassicStudio"));
        }

        var directory = string.IsNullOrWhiteSpace(overrideDirectory)
            ? System.IO.Path.Combine(localData, "ClassicStudio")
            : overrideDirectory;
        return System.IO.Path.Combine(directory, "settings.json");
    }

    /// <summary>
    /// Loads settings. A missing, unreadable or corrupt file yields defaults
    /// (the corrupt file is kept as <c>.bad</c> so nothing is silently lost).
    /// </summary>
    public ClassicMacIdeSettings Load()
    {
        if (!File.Exists(Path))
        {
            return new ClassicMacIdeSettings();
        }

        try
        {
            var settings = JsonSerializer.Deserialize<ClassicMacIdeSettings>(
                File.ReadAllText(Path), Options);
            return Normalize(settings ?? new ClassicMacIdeSettings());
        }
        catch (Exception error) when (
            error is JsonException or IOException or UnauthorizedAccessException)
        {
            TryPreserveCorruptFile();
            return new ClassicMacIdeSettings();
        }
    }

    /// <summary>Saves atomically: write a temp file, then replace.</summary>
    public void Save(ClassicMacIdeSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var directory = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path))!;
        Directory.CreateDirectory(directory);
        var temp = Path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(Normalize(settings), Options));
        File.Move(temp, Path, overwrite: true);
    }

    private static ClassicMacIdeSettings Normalize(ClassicMacIdeSettings settings)
    {
        var emulator = Enum.TryParse<MacEmulator>(settings.Emulator, out var parsed)
            ? parsed.ToString()
            : nameof(MacEmulator.MiniVmac);
        var window = settings.Window is { } w &&
            double.IsFinite(w.Left) && double.IsFinite(w.Top) &&
            double.IsFinite(w.Width) && double.IsFinite(w.Height) &&
            w.Width >= 300 && w.Height >= 200
                ? w
                : null;
        return settings with
        {
            Version = ClassicMacIdeSettings.CurrentVersion,
            Emulator = emulator,
            GridSpacing = Math.Clamp(settings.GridSpacing, 2, 64),
            UltimateAddress = (settings.UltimateAddress ?? string.Empty).Trim(),
            UltimateBoard = settings.UltimateBoard == "elite2" ? "elite2" : "u64",
            UltimateSpeedIndex = Math.Clamp(settings.UltimateSpeedIndex, 0, 15),
            UltimateDeviceFile = (settings.UltimateDeviceFile ?? string.Empty).Trim(),
            Zoom = IsKnownZoom(settings.Zoom) ? settings.Zoom : "Fit",
            Window = window,
            RecentProjects = (settings.RecentProjects ?? [])
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(ClassicMacIdeSettings.MaxRecentProjects)
                .ToArray(),
            RecentProjectOpened = new Dictionary<string, DateTimeOffset>(
                settings.RecentProjectOpened ?? new Dictionary<string, DateTimeOffset>(),
                StringComparer.OrdinalIgnoreCase),
            ToolPaths = settings.ToolPaths ?? new Dictionary<string, string>(),
            AiProvider = Ai.AiProviderCatalog.Normalize(settings.AiProvider),
            AiConnections = settings.AiConnections ?? new Dictionary<string, AiConnectionSetting>(),
            AiPersonalities = Ai.AiPersonalityCatalog.Resolve(settings.AiPersonalities).Select(item => item.Id).ToArray(),
            FeedbackEmail = (settings.FeedbackEmail ?? string.Empty).Trim(),
            CodeAssist = (settings.CodeAssist ?? new CodeAssist.CodeAssistSettings()).Normalized(),
            FloppyHardware = (settings.FloppyHardware ?? new Platforms.Toolchains.FloppyHardwareSettings()).Normalized(),
        };
    }

    private static bool IsKnownZoom(string? zoom) =>
        zoom == "Fit" ||
        DesignerZoom.Levels.Any(level => DesignerZoom.Format(level) == zoom);

    private void TryPreserveCorruptFile()
    {
        try
        {
            File.Move(Path, Path + ".bad", overwrite: true);
        }
        catch (Exception error) when (
            error is IOException or UnauthorizedAccessException)
        {
            // Keep going with defaults; the original file is left in place.
        }
    }
}

/// <summary>The model and endpoint remembered for one assistant provider. No secrets: keys are in the credential store.</summary>
public sealed record AiConnectionSetting(string Model = "", string BaseUrl = "");
