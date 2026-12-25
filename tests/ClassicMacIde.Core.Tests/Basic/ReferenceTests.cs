using System.Text.RegularExpressions;
using ClassicMacIde.Core.Basic;

namespace ClassicMacIde.Core.Tests.Basic;

/// <summary>The Reference Manual has an entry for every word of the language, and its examples work.</summary>
public sealed partial class ReferenceTests
{
    [GeneratedRegex(@"```basic\n(.*?)```", RegexOptions.Singleline)]
    private static partial Regex Example();

    private static readonly string[] Planned = ["CASE", "ENUM", "LONG", "SELECT", "SINGLE", "TYPE"];

    [Fact]
    public void EveryKeywordFunctionAndDirectiveHasAnEntry()
    {
        var words = Parser.Reserved.Except(Planned, StringComparer.OrdinalIgnoreCase)
            .Concat(Builtins.All.Select(item => item.Name))
            .Concat(["#INCLUDE", "#IF", "#ELSEIF", "#ELSE", "#END IF"]);

        var missing = words.Where(word => ReferenceTopics.Find(word) is null).Order(StringComparer.Ordinal).ToArray();

        Assert.True(missing.Length == 0, "No reference entry: " + string.Join(", ", missing));
    }

    public static IEnumerable<object[]> Examples() =>
        Example().Matches(ReferenceTopics.Markdown.Replace("\r", "")).Select((match, index) => new object[] { index, match.Groups[1].Value });

    [Theory]
    [MemberData(nameof(Examples))]
    public void ExamplesAreValidPrograms(int number, string program)
    {
        var analysis = BasicTestTools.Analyze(program);

        Assert.True(analysis.Program is not null && analysis.Diagnostics.Count == 0, $"Example {number}:\n{string.Join("\n", analysis.Diagnostics)}");
    }

    [BasicFact(BasicHost.Gcc)]
    public void ExamplesCompileAndRun()
    {
        var failures = new List<string>();
        foreach (var row in Examples())
        {
            var directory = BasicTestTools.NewProject((string)row[1]);
            using var cleanup = BasicTestTools.Cleanup(directory);
            var run = BasicTestTools.Run(BasicHost.Gcc, directory, "1\n2\n3\n4\nq\n");
            // 0: ran to its end. 3: still waiting for keys when the script ended.
            if (run.ExitCode is not (0 or 3)) failures.Add($"Example {row[0]} ended with {run.ExitCode}:\n{run.Output}");
        }

        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }
}
