using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public class MacAdvisorTests
{
    private static IReadOnlyList<AdviceItem> Run(string source) => MacAdvisor.Analyze("t.c", source);

    [Fact]
    public void CStringLiteralPassedToNamedPascalSetterIsFlagged()
    {
        var items = Run("void f(MainForm form)\n{\n    MacStudioSetControlStatusTextText(form, \"Ready\");\n}\n");

        var item = Assert.Single(items);
        Assert.Equal("PASCAL001", item.RuleId);
        Assert.Equal(3, item.Line);
        Assert.Equal(AdviceSeverity.Warning, item.Severity);
    }

    [Fact]
    public void GenericSetterChecksTheThirdArgument()
    {
        Assert.Single(Run("MacStudioSetControlText(form, \"Status\", \"Ready\");"));
        Assert.Empty(Run("MacStudioSetControlText(form, \"Status\", \"\\pReady\");"));
    }

    [Fact]
    public void PascalLiteralsAndVariablesAreNotFlagged()
    {
        Assert.Empty(Run("MacStudioSetControlStatusTextText(form, \"\\pReady\");"));
        Assert.Empty(Run("MacStudioSetControlStatusTextText(form, text);"));
        Assert.Empty(Run("MacStudioSetControlStatusTextText(form, buildMessage(a, \"x\"));"));
    }

    [Fact]
    public void CommentsAreIgnored()
    {
        Assert.Empty(Run("// MacStudioSetControlText(form, \"a\", \"b\");\n/* printf(\"x\"); */\n"));
    }

    [Fact]
    public void EndlessLoopWithoutYieldIsFlaggedButYieldingOrExitingLoopsAreNot()
    {
        Assert.Equal("LOOP001", Assert.Single(Run("void f(void){ while (1) { x++; } }")).RuleId);
        Assert.Equal("LOOP001", Assert.Single(Run("void f(void){ for (;;) { x++; } }")).RuleId);
        Assert.Empty(Run("void f(void){ while (1) { WaitNextEvent(everyEvent, &e, 1, 0); } }"));
        Assert.Empty(Run("void f(void){ for (;;) { if (done) break; } }"));
        Assert.Empty(Run("void f(void){ while (1) { if (x) return; } }"));
    }

    [Fact]
    public void ConsoleCallsAreNotesButSprintfIsFine()
    {
        var items = Run("void f(void){ printf(\"hi\"); sprintf(buf, \"%d\", n); puts(\"x\"); }");

        Assert.Equal(["IO001", "IO001"], items.Select(i => i.RuleId));
        Assert.All(items, i => Assert.Equal(AdviceSeverity.Note, i.Severity));
    }

    [Fact]
    public void OverlongPascalLiteralIsFlagged()
    {
        var literal = new string('a', 256);

        Assert.Equal("PSTR001", Assert.Single(Run($"static const unsigned char s[] = \"\\p{literal}\";")).RuleId);
        Assert.Empty(Run($"static const unsigned char s[] = \"\\p{new string('a', 255)}\";"));
    }

    [Fact]
    public void LineNumbersSurviveCommentStripping()
    {
        var items = Run("/* a\n b\n c */\nvoid f(void){\n  puts(\"x\");\n}\n");

        Assert.Equal(5, Assert.Single(items).Line);
    }

    [Fact]
    public void ShippedSampleSourcesProduceNoWarnings()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "ClassicMacIde.slnx")))
        {
            root = root.Parent!;
        }

        var files = Directory
            .GetFiles(Path.Combine(root.FullName, "tutorial", "samples"), "*.c", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(
                Path.Combine(root.FullName, "feasibility", "samples", "retroterm"), "*.c", SearchOption.AllDirectories))
            .Where(f => !f.EndsWith("hello_mac.c", StringComparison.Ordinal))
            .ToArray();
        Assert.NotEmpty(files);

        var warnings = files
            .SelectMany(file => MacAdvisor.Analyze(file, File.ReadAllText(file)))
            .Where(item => item.Severity == AdviceSeverity.Warning)
            .ToArray();

        Assert.True(
            warnings.Length == 0,
            string.Join(Environment.NewLine, warnings.Select(w => $"{w.File}:{w.Line} {w.RuleId} {w.Message}")));
    }
}
