using System.Text;
using System.Text.RegularExpressions;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.Core.Help;

/// <summary>One manual that feeds the help: its id, title, file name, group in the contents tree and Markdown text.</summary>
public sealed record HelpSource(string Id, string Title, string FileName, string Group, string Markdown);

/// <summary>A topic of the help: a heading of a manual with the text up to the next heading.</summary>
public sealed record HelpTopic(
    string Id,
    string Title,
    string? ParentId,
    int Depth,
    string SourceId,
    IReadOnlyList<MarkdownBlock> Blocks,
    string PlainText,
    string Markdown = "");

/// <summary>What a link inside a topic leads to.</summary>
public enum HelpLinkKind
{
    Topic,
    External,
    Image,
    RepositoryFile,
    Broken,
}

public sealed record HelpLink(HelpLinkKind Kind, string? TopicId, string Target);

/// <summary>
/// The contents of the IDE help, built from the manuals' headings (no manual text is duplicated). A level-1 heading
/// is the manual's root topic, level-2 and level-3 headings become child topics and deeper headings stay inside their
/// topic. Topic ids are <c>source-id/heading-slug</c>.
/// </summary>
public sealed class HelpIndex
{
    private readonly Dictionary<string, HelpTopic> _byId = new(StringComparer.Ordinal);
    private readonly List<HelpTopic> _topics = [];
    private readonly Dictionary<string, string> _anchors = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HelpSource> _sourcesByFile = new(StringComparer.OrdinalIgnoreCase);

    private HelpIndex(IReadOnlyList<HelpSource> sources)
    {
        Sources = sources;
    }

    public IReadOnlyList<HelpSource> Sources { get; }

    public IReadOnlyList<HelpTopic> Topics => _topics;

    public HelpTopic? Find(string id) => _byId.GetValueOrDefault(id);

    public IEnumerable<HelpTopic> ChildrenOf(string? parentId) => _topics.Where(topic => topic.ParentId == parentId);

    public static HelpIndex Build(IEnumerable<HelpSource> sources)
    {
        var list = sources.ToList();
        var index = new HelpIndex(list);
        foreach (var source in list)
        {
            index._sourcesByFile[source.FileName] = source;
        }

        foreach (var source in list)
        {
            index.AddSource(source);
        }

        return index;
    }

    /// <summary>The topic that explains an editor or pane (an <see cref="EditorIds"/> or <see cref="DockIds"/> value).</summary>
    public HelpTopic? TopicForEditor(string editorId) =>
        EditorTopics.TryGetValue(editorId, out var id) ? Find(id) : null;

    /// <summary>Editor and pane ids with the topic that documents them (F1 context help).</summary>
    public static IReadOnlyDictionary<string, string> EditorTopics { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [EditorIds.Designer] = "user-manual/widget-designer",
        [EditorIds.Flow] = "user-manual/flow-editor",
        [EditorIds.Sprites] = "user-manual/sprites",
        [EditorIds.Tiles] = "user-manual/tiles",
        [EditorIds.Palette] = "user-manual/palette",
        [EditorIds.Data] = "user-manual/data",
        [EditorIds.Animation] = "user-manual/animation",
        [EditorIds.Entities] = "user-manual/entities",
        [EditorIds.Sound] = "user-manual/sound",
        [EditorIds.Hex] = "user-manual/map-strategy",
        [EditorIds.Rules] = "user-manual/rules",
        [EditorIds.Scene] = "user-manual/scenes",
        [EditorIds.Level] = "user-manual/editing-a-level",
        [EditorIds.Tech] = "user-manual/editing-a-tech-tree",
        [EditorIds.Unit] = "user-manual/assembling-a-unit",
        [EditorIds.Terrain] = "user-manual/editing-a-landscape",
        [EditorIds.Split] = "user-manual/split-screen-c64-and-c128",
        [EditorIds.Manual] = "user-manual/dual-screen-c128d-and-c128dcr",
        [DockIds.LevelTiles] = "user-manual/editing-a-level",
        [DockIds.LevelInspector] = "user-manual/editing-a-level",
        [EditorIds.Track] = "user-manual/track",
        [EditorIds.Charset] = "user-manual/charset",
        [EditorIds.Mesh] = "user-manual/mesh",
        [EditorIds.Generator] = "user-manual/generator",
        [EditorIds.Config] = "user-manual/config",
        [DockIds.MeshInspector] = "user-manual/mesh",
        [DockIds.MeshParts] = "user-manual/mesh",
        [DockIds.GeneratorInspector] = "user-manual/generator",
        [DockIds.GeneratorSteps] = "user-manual/generator",
        [DockIds.ConfigInspector] = "user-manual/config",
        [EditorIds.Tests] = "user-manual/game-tests-tests-pane",
        [DockIds.Code] = "user-manual/code-editor",
        [DockIds.Project] = "user-manual/project-pane",
        [DockIds.Components] = "user-manual/components-pane",
        [DockIds.Inspector] = "user-manual/inspector",
        [DockIds.Output] = "user-manual/output-pane",
    };

    /// <summary>Topics whose title or text contains every word of <paramref name="query"/>, best match first.</summary>
    public IReadOnlyList<HelpTopic> Search(string query)
    {
        var words = query.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length == 0)
        {
            return [];
        }

        return _topics
            .Select(topic => (topic, score: Score(topic, words)))
            .Where(pair => pair.score > 0)
            .OrderByDescending(pair => pair.score)
            .ThenBy(pair => pair.topic.Title, StringComparer.OrdinalIgnoreCase)
            .Select(pair => pair.topic)
            .ToList();
    }

    private static int Score(HelpTopic topic, string[] words)
    {
        var score = 0;
        foreach (var word in words)
        {
            var inTitle = topic.Title.Contains(word, StringComparison.OrdinalIgnoreCase);
            var inText = CountOccurrences(topic.PlainText, word);
            if (!inTitle && inText == 0)
            {
                return 0;
            }

            score += (inTitle ? 20 : 0) + Math.Min(inText, 10);
        }

        return score;
    }

    private static int CountOccurrences(string text, string word)
    {
        var count = 0;
        var position = 0;
        while ((position = text.IndexOf(word, position, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            count++;
            position += word.Length;
        }

        return count;
    }

    /// <summary>Resolves a link found in a topic of <paramref name="fromSourceId"/>.</summary>
    public HelpLink ResolveLink(string href, string fromSourceId)
    {
        if (href.StartsWith("topic:", StringComparison.Ordinal))
        {
            var id = href["topic:".Length..];
            return _byId.ContainsKey(id) ? new HelpLink(HelpLinkKind.Topic, id, href) : new HelpLink(HelpLinkKind.Broken, null, href);
        }

        if (href.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || href.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
        {
            return new HelpLink(HelpLinkKind.External, null, href);
        }

        var hash = href.IndexOf('#', StringComparison.Ordinal);
        var path = hash >= 0 ? href[..hash] : href;
        var anchor = hash >= 0 ? href[(hash + 1)..] : string.Empty;
        if (Regex.IsMatch(path, @"\.(png|jpg|jpeg|gif|svg)$", RegexOptions.IgnoreCase))
        {
            return new HelpLink(HelpLinkKind.Image, null, href);
        }

        string sourceId;
        if (path.Length == 0)
        {
            sourceId = fromSourceId;
        }
        else if (_sourcesByFile.TryGetValue(Path.GetFileName(path), out var source) && path.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            sourceId = source.Id;
        }
        else if (path.Contains('/', StringComparison.Ordinal) || !path.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            // A file of the repository that the help does not carry (licences, sample projects, other folders).
            return new HelpLink(HelpLinkKind.RepositoryFile, null, href);
        }
        else
        {
            return new HelpLink(HelpLinkKind.Broken, null, href);
        }

        if (anchor.Length == 0)
        {
            return new HelpLink(HelpLinkKind.Topic, sourceId, href);
        }

        return _anchors.TryGetValue(sourceId + "#" + anchor, out var topicId)
            ? new HelpLink(HelpLinkKind.Topic, topicId, href)
            : new HelpLink(HelpLinkKind.Broken, null, href);
    }

    /// <summary>Every link of every topic that does not resolve (empty when the help is consistent).</summary>
    public IReadOnlyList<string> BrokenLinks()
    {
        var broken = new List<string>();
        foreach (var topic in _topics)
        {
            foreach (var block in topic.Blocks)
            {
                var texts = block.Kind == BlockKind.Table ? block.Rows!.SelectMany(row => row).ToList() : [block.Text];
                foreach (var text in texts)
                {
                    foreach (var inline in MarkdownDocument.ParseInlines(text).Where(i => i.Kind == InlineKind.Link))
                    {
                        if (ResolveLink(inline.Href!, topic.SourceId).Kind == HelpLinkKind.Broken)
                        {
                            broken.Add($"{topic.Id}: {inline.Href}");
                        }
                    }
                }
            }
        }

        return broken;
    }

    public static string Slug(string heading, bool keepNumber = false)
    {
        var text = keepNumber ? heading : Regex.Replace(heading, @"^\d+\.\s+", string.Empty);
        text = Regex.Replace(text, @"[`*_]", string.Empty);
        var builder = new StringBuilder();
        foreach (var ch in text.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch))
            {
                builder.Append(ch);
            }
            else if (builder.Length > 0 && builder[^1] != '-')
            {
                builder.Append('-');
            }
        }

        return builder.ToString().Trim('-');
    }

    private static string Title(string heading) => Regex.Replace(heading, @"^\d+\.\s+", string.Empty).Replace("`", string.Empty, StringComparison.Ordinal);

    private void AddSource(HelpSource source)
    {
        var blocks = MarkdownDocument.Parse(source.Markdown);
        var root = new Builder(source.Id, source.Title, null, 0);
        var builders = new List<Builder> { root };
        var level2 = root;
        var current = root;
        var slugs = new HashSet<string>(StringComparer.Ordinal);
        foreach (var block in blocks)
        {
            if (block.Kind == BlockKind.Heading && block.Level == 1)
            {
                if (ReferenceEquals(current, root) && root.Blocks.Count == 0 && builders.Count == 1)
                {
                    _anchors[source.Id + "#" + Slug(block.Text)] = root.Id;
                    continue;
                }
            }

            if (block.Kind == BlockKind.Heading && block.Level is 2 or 3)
            {
                var slug = Slug(block.Text);
                var unique = slug;
                for (var n = 2; !slugs.Add(unique); n++)
                {
                    unique = slug + "-" + n;
                }

                var parent = block.Level == 2 ? root : level2;
                var topic = new Builder(source.Id + "/" + unique, Title(block.Text), parent.Id, block.Level - 1);
                builders.Add(topic);
                if (block.Level == 2)
                {
                    level2 = topic;
                }

                current = topic;
                _anchors[source.Id + "#" + slug] = topic.Id;
                _anchors[source.Id + "#" + Slug(block.Text, keepNumber: true)] = topic.Id;
                continue;
            }

            if (block.Kind == BlockKind.Heading)
            {
                _anchors.TryAdd(source.Id + "#" + Slug(block.Text), current.Id);
                _anchors.TryAdd(source.Id + "#" + Slug(block.Text, keepNumber: true), current.Id);
            }

            current.Blocks.Add(block);
        }

        // The raw Markdown of each topic (for the HTML viewer); empty when the line scan disagrees with the block parser.
        var sections = SliceSections(source.Markdown);
        var sectioned = sections.Count == builders.Count;
        for (var index = 0; index < builders.Count; index++)
        {
            var builder = builders[index];
            var text = string.Join('\n', builder.Blocks.Select(MarkdownDocument.PlainText));
            var topic = new HelpTopic(builder.Id, builder.Title, builder.ParentId, builder.Depth, source.Id, builder.Blocks, text,
                sectioned ? sections[index] : string.Empty);
            _topics.Add(topic);
            _byId[topic.Id] = topic;
        }
    }

    /// <summary>
    /// Splits a document at its level 2 and 3 headings (outside code fences) the way <see cref="AddSource"/> builds topics:
    /// section 0 is the text before the first such heading (without the first level 1 title), then one section per heading.
    /// </summary>
    internal static List<string> SliceSections(string markdown)
    {
        var sections = new List<System.Text.StringBuilder> { new() };
        var fence = false;
        var titleSkipped = false;
        foreach (var line in markdown.Replace("\r\n", "\n").Split('\n'))
        {
            var trimmed = line.TrimStart();
            if (trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal))
            {
                fence = !fence;
            }

            if (!fence)
            {
                var match = Regex.Match(line, @"^(#{1,6})\s+\S");
                if (match.Success)
                {
                    var level = match.Groups[1].Length;
                    if (level == 1 && !titleSkipped && sections.Count == 1 && sections[0].ToString().Trim().Length == 0)
                    {
                        titleSkipped = true;
                        continue;
                    }

                    if (level is 2 or 3)
                    {
                        sections.Add(new System.Text.StringBuilder());
                    }
                }
            }

            sections[^1].Append(line).Append('\n');
        }

        return sections.Select(section => section.ToString()).ToList();
    }

    private sealed class Builder(string id, string title, string? parentId, int depth)
    {
        public string Id { get; } = id;
        public string Title { get; } = title;
        public string? ParentId { get; } = parentId;
        public int Depth { get; } = depth;
        public List<MarkdownBlock> Blocks { get; } = [];
    }
}

/// <summary>Which files feed the help and how they appear in the contents tree.</summary>
public static class HelpLibrary
{
    /// <summary>The fixed manuals (relative to the repository root) with id, title and tree group.</summary>
    public static IReadOnlyList<(string Path, string Id, string Title, string Group)> FixedSources { get; } =
    [
        ("docs/userManual.md", "user-manual", "User manual", "Manuals"),
        ("docs/developerManual.md", "developer-manual", "Developer manual", "Manuals"),
        ("docs/classic-c-language.md", "c-language", "C language reference (Retro68)", "Language references"),
        ("docs/toolchain-and-emulators.md", "toolchains", "Toolchains and emulators", "Manuals"),
        ("docs/getting-started.md", "getting-started", "Getting started", "Manuals"),
        ("docs/installing-tools.md", "installing-tools", "Installing tools", "Manuals"),
        ("docs/retrobasic-reference.md", "retrobasic-reference", "RetroBASIC reference", "Manuals"),
        ("docs/floppy-hardware.md", "floppy-hardware", "Floppy hardware", "Manuals"),
        ("docs/sound-tutorial.md", "sound-tutorial", "Sound tutorial: eight SIDs", "Manuals"),
        ("tutorial/guides/amiga-mod-tracker.md", "tutorial-amiga-mod-tracker", "Amiga MOD tracker tutorial", "Tutorials"),
        ("docs/platforms-and-examples.md", "platforms-and-examples", "Platforms, examples and tests", "Manuals"),
        ("docs/serial-and-transfer.md", "serial-and-transfer", "Serial and transfer components", "Manuals"),
        ("docs/development.md", "development", "Development and validation", "Manuals"),
        ("docs/spreadsheet-formulas.md", "spreadsheet-formulas", "Spreadsheet formula language", "Manuals"),
        ("docs/dos-multitasking.md", "dos-multitasking", "MS-DOS Panels design and limits", "Manuals"),
        ("docs/amiga-panels.md", "amiga-panels", "Panels on the Amiga (design)", "Manuals"),
        ("docs/high-resolution-matrix.md", "high-resolution-matrix", "High-resolution editions", "Manuals"),
        ("docs/compatibility-matrix.md", "compatibility", "Compatibility matrix", "Manuals"),
        ("docs/serial-agent-deployment.md", "serial-agent-deployment", "Serial agent deployment", "Manuals"),
        ("docs/serial-agent-manual.md", "serial-agent-manual", "Serial agent connection manual", "Manuals"),
        ("docs/serial-agent-protocol.md", "serial-agent-protocol", "Serial agent protocol", "Manuals"),
        ("docs/retrolink-plan.md", "retrolink-plan", "RetroLink (serial transfer and debugging)", "Manuals"),
        ("docs/platforms/macintosh.md", "platform-macintosh", "Macintosh", "Platforms"),
        ("docs/platforms/dos-pc.md", "platform-dos-pc", "MS-DOS / PC", "Platforms"),
        ("docs/platforms/amiga.md", "platform-amiga", "Amiga", "Platforms"),
        ("docs/platforms/commodore-64.md", "platform-commodore-64", "Commodore 64 / 128 and CP/M", "Platforms"),
        ("docs/platforms/apple-ii.md", "platform-apple-ii", "Apple II", "Platforms"),
        ("docs/platforms/atari-8bit.md", "platform-atari-8bit", "Atari 8-bit", "Platforms"),
        ("docs/platforms/zx-spectrum.md", "platform-zx-spectrum", "ZX Spectrum", "Platforms"),
        ("docs/platforms/vic-20.md", "platform-vic-20", "Commodore VIC-20", "Platforms"),
        ("docs/platforms/atari-st.md", "platform-atari-st", "Atari ST and STE", "Platforms"),
        ("docs/platforms/archimedes.md", "platform-acorn", "Acorn Archimedes and Risc PC", "Platforms"),
        ("docs/platforms/msx.md", "platform-msx", "MSX1 / MSX2", "Platforms"),
        ("docs/platforms/megadrive.md", "platform-megadrive", "Sega Mega Drive", "Platforms"),
        ("docs/platforms/nes.md", "platform-nes", "Nintendo NES", "Platforms"),
        ("docs/platforms/sega.md", "platform-sega", "Sega Master System and Game Gear", "Platforms"),
        ("docs/platforms/gameboy.md", "platform-gameboy", "Nintendo Game Boy", "Platforms"),
        ("docs/platforms/commodore-pet.md", "platform-commodore-pet", "Commodore PET", "Platforms"),
        ("docs/platforms/commodore-plus4.md", "platform-commodore-plus4", "Commodore Plus/4 and C16", "Platforms"),
        ("docs/platforms/oric.md", "platform-oric", "Oric Atmos and Telestrat", "Platforms"),
        ("docs/platforms/bbc-micro.md", "platform-bbc-micro", "BBC Micro and Master 128", "Platforms"),
        ("docs/platforms/exidy-sorcerer.md", "platform-exidy-sorcerer", "Exidy Sorcerer", "Platforms"),
        ("docs/platforms/amstrad-cpc.md", "platform-amstrad-cpc", "Amstrad CPC", "Platforms"),
        ("docs/platforms/trs-80.md", "platform-trs80", "TRS-80 Model 4 and 4P", "Platforms"),
        ("docs/platforms/osborne-1.md", "platform-osborne-1", "Osborne 1", "Platforms"),
        ("README.md", "overview", "About ClassicStudio", "Overview"),
    ];

    /// <summary>Builds the sources from <paramref name="read"/>, which returns the text of a repository-relative path or null.</summary>
    public static IReadOnlyList<HelpSource> Load(IEnumerable<string> gameManualPaths, Func<string, string?> read)
    {
        var sources = new List<HelpSource>();
        foreach (var (path, id, title, group) in FixedSources)
        {
            if (read(path) is { } text)
            {
                sources.Add(new HelpSource(id, title, Path.GetFileName(path), group, text));
            }
        }

        foreach (var path in gameManualPaths.Order(StringComparer.OrdinalIgnoreCase))
        {
            if (read(path) is not { } text)
            {
                continue;
            }

            var title = MarkdownDocument.Parse(text).FirstOrDefault(block => block is { Kind: BlockKind.Heading, Level: 1 })?.Text
                ?? Path.GetFileNameWithoutExtension(path);
            sources.Add(new HelpSource("game-" + HelpIndex.Slug(Path.GetFileNameWithoutExtension(path)), title, Path.GetFileName(path), "Game manuals", text));
        }

        return sources;
    }

    /// <summary>Loads the help from a repository checkout (used by tests and tools).</summary>
    public static HelpIndex FromRepository(string root)
    {
        var games = Directory.Exists(Path.Combine(root, "docs", "games"))
            ? Directory.EnumerateFiles(Path.Combine(root, "docs", "games"), "*.md", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
            : [];
        return HelpIndex.Build(Load(games, path =>
        {
            var full = Path.Combine(root, path);
            return File.Exists(full) ? File.ReadAllText(full) : null;
        }));
    }
}
