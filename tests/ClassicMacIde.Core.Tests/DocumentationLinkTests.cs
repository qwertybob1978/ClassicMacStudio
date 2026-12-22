using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace ClassicMacIde.Core.Tests;

/// <summary>
/// Every relative link and image reference in README.md, docs/**/*.md and tutorial/**/*.md must resolve to a file or
/// folder of the repository, and a #fragment on a Markdown target must match one of its headings.
/// </summary>
public sealed class DocumentationLinkTests
{
    private static readonly Regex LinkPattern = new(@"!?\[(?:[^\]\[]|\[[^\]]*\])*\]\(\s*(<[^>]+>|[^)\s]+)(?:\s+""[^""]*"")?\s*\)", RegexOptions.Compiled);
    private static readonly Regex HeadingPattern = new(@"^\s{0,3}#{1,6}\s+(.*?)\s*#*\s*$", RegexOptions.Compiled);

    private static string? FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName;
    }

    private static IEnumerable<string> DocumentFiles(string root)
    {
        yield return Path.Combine(root, "README.md");
        foreach (var folder in new[] { "docs", "tutorial" })
        {
            var path = Path.Combine(root, folder);
            if (!Directory.Exists(path))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(path, "*.md", SearchOption.AllDirectories))
            {
                // Tool folders that a build may create inside a sample are not documentation.
                if (file.Contains(Path.DirectorySeparatorChar + ".build" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                {
                    continue;
                }

                yield return file;
            }
        }
    }

    /// <summary>Markdown lines outside fenced code blocks, with inline code spans blanked out.</summary>
    private static IEnumerable<string> ProseLines(string path)
    {
        var inFence = false;
        foreach (var line in File.ReadLines(path))
        {
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal) ||
                line.TrimStart().StartsWith("~~~", StringComparison.Ordinal))
            {
                inFence = !inFence;
                continue;
            }

            if (!inFence)
            {
                yield return Regex.Replace(line, "`[^`]*`", "``");
            }
        }
    }

    /// <summary>GitHub's heading anchor: lower case, punctuation removed, spaces to hyphens.</summary>
    internal static string Slug(string heading)
    {
        var text = Regex.Replace(heading, @"!?\[([^\]]*)\]\([^)]*\)", "$1").Replace("`", "").Replace("*", "");
        var builder = new StringBuilder();
        foreach (var character in text.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(character) || character == '-' || character == '_')
            {
                builder.Append(character);
            }
            else if (character == ' ')
            {
                builder.Append('-');
            }
        }

        return builder.ToString();
    }

    private static HashSet<string> Anchors(string markdownPath)
    {
        var anchors = new HashSet<string>(StringComparer.Ordinal);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var line in ProseLines(markdownPath))
        {
            var match = HeadingPattern.Match(line);
            if (!match.Success)
            {
                continue;
            }

            var slug = Slug(match.Groups[1].Value);
            if (counts.TryGetValue(slug, out var seen))
            {
                counts[slug] = seen + 1;
                anchors.Add(slug + "-" + (seen + 1));
            }
            else
            {
                counts[slug] = 0;
                anchors.Add(slug);
            }
        }

        return anchors;
    }

    [Fact]
    public void RelativeLinksAndImagesInTheDocumentationResolve()
    {
        var root = FindRepositoryRoot();
        if (root is null || !File.Exists(Path.Combine(root, "README.md")))
        {
            return; // not running from a repository checkout
        }

        var problems = new List<string>();
        var checkedLinks = 0;
        foreach (var file in DocumentFiles(root))
        {
            var relativeFile = Path.GetRelativePath(root, file);
            foreach (var line in ProseLines(file))
            {
                foreach (Match match in LinkPattern.Matches(line))
                {
                    var target = match.Groups[1].Value.Trim('<', '>');
                    if (target.Length == 0 ||
                        Regex.IsMatch(target, @"^[a-zA-Z][a-zA-Z0-9+.-]*:") ||
                        target.StartsWith("//", StringComparison.Ordinal))
                    {
                        continue; // http(s), mailto and other absolute URLs are not checked
                    }

                    checkedLinks++;
                    var fragment = "";
                    var hash = target.IndexOf('#');
                    if (hash >= 0)
                    {
                        fragment = target[(hash + 1)..];
                        target = target[..hash];
                    }

                    var path = target.Length == 0
                        ? file
                        : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, Uri.UnescapeDataString(target)));
                    if (!File.Exists(path) && !Directory.Exists(path))
                    {
                        problems.Add($"{relativeFile}: '{match.Groups[1].Value}' does not exist");
                        continue;
                    }

                    if (fragment.Length > 0 && File.Exists(path) &&
                        path.EndsWith(".md", StringComparison.OrdinalIgnoreCase) &&
                        !Anchors(path).Contains(Uri.UnescapeDataString(fragment).ToLowerInvariant()))
                    {
                        problems.Add($"{relativeFile}: '{match.Groups[1].Value}' has no matching heading");
                    }
                }
            }
        }

        Assert.True(checkedLinks > 50, "Expected to check the documentation links, found " + checkedLinks);
        Assert.True(problems.Count == 0, "Broken documentation links:" + Environment.NewLine + string.Join(Environment.NewLine, problems));
    }

    [Theory]
    [InlineData("6. Tool directories (Tools > Options)", "6-tool-directories-tools--options")]
    [InlineData("Graphical form (gfxwin) on the C64 and C128", "graphical-form-gfxwin-on-the-c64-and-c128")]
    [InlineData("The `docking` workspace", "the-docking-workspace")]
    public void HeadingSlugsFollowTheGitHubRule(string heading, string expected) =>
        Assert.Equal(expected, Slug(heading));
}
