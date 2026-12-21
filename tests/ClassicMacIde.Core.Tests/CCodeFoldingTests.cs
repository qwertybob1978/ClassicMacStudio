using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public sealed class CCodeFoldingTests
{
    [Fact]
    public void FindsMultiLineBracesAndNestedBlocks()
    {
        const string source = "void f(void)\n{\n  if (x)\n  {\n    y();\n  }\n}\n";

        var regions = CCodeFolding.Find(source);

        Assert.Equal(2, regions.Count);
        Assert.True(regions[0].Start < regions[1].Start && regions[1].End < regions[0].End);
    }

    [Fact]
    public void IgnoresSingleLineBracesStringsAndComments()
    {
        const string source =
            "int a[] = { 1, 2 };\n" +
            "char *s = \"{\\n\";\n" +
            "char c = '{';\n" +
            "// { not a block\n" +
            "void g(void) { }\n";

        Assert.Empty(CCodeFolding.Find(source));
    }

    [Fact]
    public void FoldsMultiLineBlockComments()
    {
        var regions = CCodeFolding.Find("/* a\n b */\nint x;\n");

        Assert.Single(regions);
        Assert.Equal("/* ... */", regions[0].Title);
    }

    [Fact]
    public void ToleratesUnbalancedInput()
    {
        Assert.Empty(CCodeFolding.Find("}}} {"));
        Assert.Empty(CCodeFolding.Find("/* never closed"));
    }
}
