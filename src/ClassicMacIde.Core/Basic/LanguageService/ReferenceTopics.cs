using ClassicMacIde.Core.Help;

namespace ClassicMacIde.Core.Basic;

/// <summary>
/// The Reference Manual's entries. Every level-3 heading is one entry and names its keywords, separated by commas.
/// </summary>
public static class ReferenceTopics
{
    public const string SourceId = "retrobasic-reference";
    private const string Resource = "ClassicMacIde.Basic.Reference.md";

    private static readonly Lazy<string> Text = new(() =>
    {
        using var stream = typeof(ReferenceTopics).Assembly.GetManifestResourceStream(Resource)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    });

    private static readonly Lazy<IReadOnlyDictionary<string, string>> Entries = new(() =>
    {
        var index = HelpIndex.Build([new HelpSource(SourceId, "RetroBASIC reference", "docs/retrobasic-reference.md", "Manuals", Markdown)]);
        var entries = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var topic in index.Topics.Where(topic => topic.Depth == 2))
        {
            foreach (var word in topic.Title.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                entries.TryAdd(word, topic.Id);
            }
        }

        return entries;
    });

    public static string Markdown => Text.Value;

    /// <summary>The words that have an entry.</summary>
    public static IEnumerable<string> Words => Entries.Value.Keys;

    /// <summary>The help topic of a keyword, function or directive; null when the word has no entry.</summary>
    public static string? Find(string word) => Entries.Value.GetValueOrDefault(word);
}
