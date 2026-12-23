using ClassicMacIde.Core.Help;
using ClassicMacIde.Core.Platforms;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class HelpIndexTests
{
    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "docs", "userManual.md")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    private static readonly Lazy<HelpIndex> Repository = new(() => HelpLibrary.FromRepository(RepositoryRoot()));

    [Fact]
    public void TheIndexIsBuiltFromTheManualsHeadings()
    {
        var index = Repository.Value;
        Assert.Contains(index.Sources, source => source.Id == "user-manual");
        Assert.Contains(index.Sources, source => source.Id == "developer-manual");
        Assert.Contains(index.Sources, source => source.Id == "c-language");
        Assert.Contains(index.Sources, source => source.Group == "Game manuals");
        Assert.True(index.Topics.Count > 60);
        Assert.All(index.Topics, topic => Assert.NotNull(index.Find(topic.Id)));
        Assert.Equal(index.Topics.Count, index.Topics.Select(t => t.Id).Distinct().Count());
        Assert.All(index.Topics.Where(t => t.ParentId is not null), t => Assert.NotNull(index.Find(t.ParentId!)));
    }

    [Fact]
    public void EveryTopicLinkResolves()
    {
        Assert.Empty(Repository.Value.BrokenLinks());
    }

    [Fact]
    public void TopicsKeepTheirRawMarkdownForTheHtmlViewer()
    {
        var topics = Repository.Value.Topics;
        // The raw text is what the WebView2 viewer renders (HTML, Mermaid); an empty text falls back to the plain viewer.
        var withoutMarkdown = topics.Where(topic => topic.Markdown.Length == 0 && topic.Blocks.Count > 0).Select(t => t.Id).ToArray();
        Assert.True(withoutMarkdown.Length <= topics.Count / 20, "Too many topics lost their raw Markdown: " + string.Join(", ", withoutMarkdown.Take(10)));
        Assert.Contains(topics, topic => System.Text.RegularExpressions.Regex.IsMatch(topic.Markdown, "(?m)^```mermaid"));
    }

    [Fact]
    public void SectionsSplitAtLevelTwoAndThreeHeadingsOutsideFences()
    {
        var sections = HelpIndex.SliceSections("# Title\nintro\n## One\ntext\n```\n## not a heading\n```\n### Two\nmore\n");
        Assert.Equal(3, sections.Count);
        Assert.Contains("intro", sections[0]);
        Assert.DoesNotContain("# Title", sections[0]);
        Assert.Contains("## not a heading", sections[1]);
        Assert.StartsWith("### Two", sections[2]);
    }

    [Fact]
    public void EveryEditorAndPaneHasAHelpTopic()
    {
        var index = Repository.Value;
        foreach (var id in EditorIds.All)
        {
            Assert.True(index.TopicForEditor(id) is not null, $"No help topic for editor '{id}'.");
        }

        foreach (var id in new[] { DockIds.Code, DockIds.Project, DockIds.Components, DockIds.Inspector, DockIds.Output })
        {
            Assert.True(index.TopicForEditor(id) is not null, $"No help topic for pane '{id}'.");
        }
    }

    [Fact]
    public void TheHelpCoversPlatformsProjectKindsAndTools()
    {
        var index = Repository.Value;
        foreach (var word in new[] { "Macintosh", "MS-DOS", "Amiga", "Commodore 64", "Apple II", "CP/M", "petwin", "Window > Layout", "MIDI", "Tools > Options", "Theme" })
        {
            Assert.NotEmpty(index.Search(word));
        }
    }

    [Fact]
    public void SearchRequiresEveryWordAndRanksTitlesFirst()
    {
        var index = HelpIndex.Build([new HelpSource("a", "Book", "a.md", "G", "# Book\n\n## Sprites\n\nDraw pixels.\n\n## Other\n\nSprites are mentioned here with pixels.\n")]);
        var hits = index.Search("sprites pixels");
        Assert.Equal("a/sprites", hits[0].Id);
        Assert.Equal(2, hits.Count);
        Assert.Empty(index.Search("sprites zebra"));
    }

    [Fact]
    public void LinksAreClassified()
    {
        var index = HelpIndex.Build(
        [
            new HelpSource("a", "A", "a.md", "G", "# A\n\n## One\n\ntext\n\n### Deep thing\n\nx\n"),
            new HelpSource("b", "B", "b.md", "G", "# B\n"),
        ]);
        Assert.Equal(HelpLinkKind.Topic, index.ResolveLink("b.md", "a").Kind);
        Assert.Equal("a/deep-thing", index.ResolveLink("#deep-thing", "a").TopicId);
        Assert.Equal("a/one", index.ResolveLink("../docs/a.md#one", "b").TopicId);
        Assert.Equal(HelpLinkKind.Broken, index.ResolveLink("#nothing", "a").Kind);
        Assert.Equal(HelpLinkKind.Broken, index.ResolveLink("missing.md", "a").Kind);
        Assert.Equal(HelpLinkKind.External, index.ResolveLink("https://example.org", "a").Kind);
        Assert.Equal(HelpLinkKind.RepositoryFile, index.ResolveLink("../LICENSES/x.txt", "a").Kind);
        Assert.Equal(HelpLinkKind.Image, index.ResolveLink("images/x.png", "a").Kind);
    }

    [Fact]
    public void TheMarkdownReaderHandlesBlocksAndInlines()
    {
        var blocks = MarkdownDocument.Parse("# T\n\nA **bold** and `code` and [link](x.md)\nsecond line\n\n- one\n  - nested\n1. first\n\n```\n# not a heading\n```\n\n| a | b |\n|---|---|\n| 1 | 2 |\n");
        Assert.Equal(BlockKind.Heading, blocks[0].Kind);
        Assert.Equal(BlockKind.Paragraph, blocks[1].Kind);
        Assert.Contains("second line", blocks[1].Text);
        Assert.Equal(1, blocks[3].Level);
        Assert.True(blocks[4].Ordered);
        Assert.Equal("# not a heading", blocks[5].Text);
        Assert.Equal(2, blocks[6].Rows!.Count);
        var kinds = blocks[1].Inlines.Select(i => i.Kind).ToList();
        Assert.Contains(InlineKind.Bold, kinds);
        Assert.Contains(InlineKind.Code, kinds);
        Assert.Contains(InlineKind.Link, kinds);
    }
}
