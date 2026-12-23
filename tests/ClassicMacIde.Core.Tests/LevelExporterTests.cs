using ClassicMacIde.Core.Assets;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class LevelExporterTests
{
    [Fact]
    public void StringRowsRoundTripWithEscapesAndTheLevelMarker()
    {
        const string c = """
            /* const char *ignored[] = {"ignore"}; */
            static const char *const maze[2] = {"# .", "A\\\""};
            """;
        var level = LevelExporters.Import(c, "maze", name: "cellar");
        var header = LevelExporters.ToC(level, "mac").Header;
        Assert.Contains("/* cms-level: cellar */", header);
        Assert.Contains("static const char *const maze[CELLAR_LEVEL_HEIGHT]", header);
        Assert.Contains("\"# .\",", header);
        Assert.Equal("cellar", LevelExporters.Import(header, "maze").Name);
        Assert.Equal(LevelExporters.FindArrays(c).Single().Values, LevelExporters.FindArrays(header).Single().Values);
    }

    [Theory]
    [InlineData("static const unsigned char map[] = {0, 0xff, 010, 2};", 2)]
    [InlineData("const unsigned char map[2][2] = {{0,255},{8,2}};", null)]
    public void ByteArraysRoundTripWithHexOctalAndRows(string source, int? width)
    {
        var level = LevelExporters.Import(source, "map", width);
        Assert.Equal(2, level.Width);
        var header = LevelExporters.ToC(level, "c64").Header;
        Assert.Equal(new byte[] { 0, 255, 8, 2 }, LevelExporters.FindArrays(header).Single().Values);
        Assert.Equal(level.Cells, LevelExporters.Import(header, "map").Cells);
    }

    [Theory]
    [InlineData(LevelEncoding.StringRows)]
    [InlineData(LevelEncoding.Bytes)]
    public void ExportIsStrictC89(LevelEncoding format)
    {
        if (ClassicMacIde.Core.Testing.HostGameTestDriver.FindGcc() is null &&
            Environment.GetEnvironmentVariable("CMS_REQUIRE_GCC") != "1") return;
        var doc = LevelDocument.Sample();
        doc.Encoding = format;
        var pair = LevelExporters.ToC(doc, "mac");
        var cell = format == LevelEncoding.StringRows ? "level_rows[0][0]" : "level_rows[0]";
        var output = EditorC89.Run(new Dictionary<string, string>
        {
            ["level_level.h"] = pair.Header,
            ["main.c"] = "#include <stdio.h>\n#include \"level_level.h\"\n" +
                $"int main(void) {{ printf(\"%d\\n\", (int){cell}); return 0; }}\n",
        }, "");
        Assert.Equal(["32"], output);
    }

    [Fact]
    public void ImportRejectsInconsistentRowsAndMissingMapping()
    {
        Assert.Empty(LevelExporters.FindArrays("""const char *r[] = {"ab", "c"};"""));
        Assert.Throws<InvalidDataException>(() => LevelExporters.Import("const unsigned char r[] = {1,2,3};", "r", 2));
        Assert.Throws<InvalidDataException>(() =>
            LevelExporters.Import("const unsigned char r[] = {1,2};", "r", 2, mapping: [new("one", 1)]));
    }
}
