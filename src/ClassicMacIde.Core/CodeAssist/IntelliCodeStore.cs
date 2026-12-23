using System.Text.Json;

namespace ClassicMacIde.Core.CodeAssist;

/// <summary>
/// Local usage statistics that re-rank completion: how often you chose an item in a given context (for example "second
/// argument of gw_set_text" or "after return"). The data holds item names and counters only, never source text, stays in
/// one file under the user data folder (one per project), is never sent anywhere, and can be reset.
/// </summary>
public sealed class IntelliCodeStore
{
    /// <summary>The context key that collects every pick regardless of context.</summary>
    public const string GlobalContext = "*";

    private const int MaxContexts = 600;
    private const int MaxItemsPerContext = 60;
    private static readonly TimeSpan HalfLife = TimeSpan.FromDays(45);

    private readonly object _gate = new();
    private readonly Func<DateTime> _now;
    private Dictionary<string, Dictionary<string, Entry>> _data = new(StringComparer.Ordinal);

    public sealed record Entry(double Count, long LastTicks);

    private sealed record FileModel(int Version, Dictionary<string, Dictionary<string, Entry>> Contexts);

    public IntelliCodeStore(string? path = null, Func<DateTime>? clock = null)
    {
        Path = path;
        _now = clock ?? (() => DateTime.UtcNow);
        Load();
    }

    /// <summary>The file this store is kept in, or null for a store that lives in memory only.</summary>
    public string? Path { get; }

    /// <summary>Total number of recorded picks (after decay compaction); 0 for an empty store.</summary>
    public int ItemCount
    {
        get { lock (_gate) { return _data.Values.Sum(items => items.Count); } }
    }

    /// <summary>The per-project file name for a project path: stable, and does not reveal the path.</summary>
    public static string FileNameFor(string projectPath)
    {
        var normalized = projectPath.Trim().ToLowerInvariant();
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(normalized)))[..16];
        return $"intellicode-{hash}.json";
    }

    /// <summary>Remembers that <paramref name="item"/> was chosen in <paramref name="context"/> (and globally).</summary>
    public void RecordPick(string context, string item)
    {
        if (string.IsNullOrEmpty(item))
        {
            return;
        }

        lock (_gate)
        {
            Bump(context, item);
            if (context != GlobalContext)
            {
                Bump(GlobalContext, item);
            }

            Prune();
        }
    }

    private void Bump(string context, string item)
    {
        if (!_data.TryGetValue(context, out var items))
        {
            items = new Dictionary<string, Entry>(StringComparer.Ordinal);
            _data[context] = items;
        }

        var now = _now().Ticks;
        items[item] = items.TryGetValue(item, out var old)
            ? new Entry(Decayed(old, now) + 1, now)
            : new Entry(1, now);
    }

    private double Decayed(Entry entry, long nowTicks)
    {
        var age = TimeSpan.FromTicks(Math.Max(0, nowTicks - entry.LastTicks));
        return entry.Count * Math.Pow(0.5, age / HalfLife);
    }

    private void Prune()
    {
        foreach (var items in _data.Values.Where(items => items.Count > MaxItemsPerContext))
        {
            var now = _now().Ticks;
            foreach (var drop in items.OrderBy(pair => Decayed(pair.Value, now)).Take(items.Count - MaxItemsPerContext).Select(pair => pair.Key).ToArray())
            {
                items.Remove(drop);
            }
        }

        if (_data.Count > MaxContexts)
        {
            foreach (var drop in _data.OrderBy(pair => pair.Value.Values.Max(entry => entry.LastTicks)).Take(_data.Count - MaxContexts).Select(pair => pair.Key).ToArray())
            {
                _data.Remove(drop);
            }
        }
    }

    /// <summary>
    /// A ranking boost between 0 and 1 for an item: its decayed pick count in the context, plus a smaller share of its
    /// global count. 0 for an item that was never chosen.
    /// </summary>
    public double Boost(string context, string item)
    {
        lock (_gate)
        {
            var now = _now().Ticks;
            var local = _data.TryGetValue(context, out var items) && items.TryGetValue(item, out var entry) ? Decayed(entry, now) : 0;
            var global = context != GlobalContext && _data.TryGetValue(GlobalContext, out var all) && all.TryGetValue(item, out var overall)
                ? Decayed(overall, now)
                : 0;
            var score = local + 0.25 * global;
            return score <= 0 ? 0 : Math.Min(1, Math.Log(1 + score) / Math.Log(9));
        }
    }

    /// <summary>Forgets everything and deletes the file.</summary>
    public void Reset()
    {
        lock (_gate) { _data = new Dictionary<string, Dictionary<string, Entry>>(StringComparer.Ordinal); }
        if (Path is not null)
        {
            try
            {
                File.Delete(Path);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // The in-memory data is already gone; a locked file is overwritten at the next save.
            }
        }
    }

    /// <summary>Deletes every IntelliCode file in a folder (the "Reset" button of Tools &gt; Options). Returns how many were removed.</summary>
    public static int ResetAll(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return 0;
        }

        var removed = 0;
        foreach (var file in Directory.GetFiles(directory, "intellicode-*.json"))
        {
            try
            {
                File.Delete(file);
                removed++;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // Skip a locked file.
            }
        }

        return removed;
    }

    /// <summary>Writes the statistics to disk (no-op for an in-memory store).</summary>
    public void Save()
    {
        if (Path is null)
        {
            return;
        }

        string json;
        lock (_gate)
        {
            json = JsonSerializer.Serialize(new FileModel(1, _data));
        }

        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            File.WriteAllText(Path, json);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Statistics are a convenience; losing a save is harmless.
        }
    }

    private void Load()
    {
        if (Path is null || !File.Exists(Path))
        {
            return;
        }

        try
        {
            var model = JsonSerializer.Deserialize<FileModel>(File.ReadAllText(Path));
            if (model?.Contexts is not null)
            {
                _data = new Dictionary<string, Dictionary<string, Entry>>(model.Contexts, StringComparer.Ordinal);
            }
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException)
        {
            _data = new Dictionary<string, Dictionary<string, Entry>>(StringComparer.Ordinal);
        }
    }
}

/// <summary>Where the per-user code assistance data (IntelliCode statistics) lives.</summary>
public static class CodeAssistPaths
{
    /// <summary>The folder of the IntelliCode files: <c>code-assist</c> next to the settings file.</summary>
    public static string DataDirectory() =>
        System.IO.Path.Combine(System.IO.Path.GetDirectoryName(ClassicMacIdeSettingsStore.DefaultPath())!, "code-assist");
}
