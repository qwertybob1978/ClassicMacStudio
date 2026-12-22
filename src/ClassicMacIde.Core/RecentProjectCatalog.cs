namespace ClassicMacIde.Core;

/// <summary>One row of the start wizard's recent-project list.</summary>
public sealed record RecentProjectEntry(
    string Path,
    string Name,
    string? PlatformId,
    DateTimeOffset? LastOpened,
    bool Exists);

/// <summary>
/// Turns the stored most-recently-used paths (see <see cref="ClassicMacIdeSettings.RecentProjects"/>, at most
/// 20, newest first, de-duplicated) into the rows the start wizard shows. Missing files stay in the list with
/// <see cref="RecentProjectEntry.Exists"/> false so the user sees why they cannot open them.
/// </summary>
public static class RecentProjectCatalog
{
    /// <summary>Builds the rows, newest first. <paramref name="fileExists"/> and <paramref name="readPlatform"/> exist for tests.</summary>
    public static IReadOnlyList<RecentProjectEntry> Entries(
        ClassicMacIdeSettings settings,
        Func<string, bool>? fileExists = null,
        Func<string, string?>? readPlatform = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        fileExists ??= File.Exists;
        readPlatform ??= PeekPlatform;
        var rows = new List<RecentProjectEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in settings.RecentProjects)
        {
            if (string.IsNullOrWhiteSpace(path) || !seen.Add(path))
            {
                continue;
            }

            var exists = fileExists(path);
            DateTimeOffset? opened = settings.RecentProjectOpened.TryGetValue(path, out var when) ? when : null;
            rows.Add(new RecentProjectEntry(
                path,
                System.IO.Path.GetFileNameWithoutExtension(path),
                exists ? readPlatform(path) : null,
                opened,
                exists));
            if (rows.Count == ClassicMacIdeSettings.MaxRecentProjects)
            {
                break;
            }
        }

        return rows;
    }

    /// <summary>Returns the settings without every recent project whose file no longer exists.</summary>
    public static ClassicMacIdeSettings PruneMissing(ClassicMacIdeSettings settings, Func<string, bool>? fileExists = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        fileExists ??= File.Exists;
        var result = settings;
        foreach (var path in settings.RecentProjects.Where(path => !fileExists(path)))
        {
            result = result.WithoutRecentProject(path);
        }

        return result;
    }

    private static string? PeekPlatform(string path)
    {
        try
        {
            return ClassicMacProjectSerializer.PeekPlatformId(File.ReadAllText(path));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException)
        {
            return null;
        }
    }
}
