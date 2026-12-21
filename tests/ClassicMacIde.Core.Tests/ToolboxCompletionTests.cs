using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public sealed class ToolboxCompletionTests : IDisposable
{
    private const string HeaderSample = """
        enum { _ParamText = 0xA98B };
        pascal void ParamText(ConstStringPtr p0, ConstStringPtr p1, ConstStringPtr p2, ConstStringPtr p3) M68K_INLINE(0xA98B);
        pascal void GetDialogItem(DialogPtr dp, INTEGER itemno, INTEGER *itype, Handle *item, Rect *r) M68K_INLINE(0xA98D);
        extern pascal OSErr SndPlay(SndChannelPtr chan, SndListHandle sndHdl, Boolean async);
        void *NewPtr(Size byteCount);
        #define FOO(x) (x)
        typedef pascal void (*ModalFilterProcPtr)(DialogPtr d);
        if (x) { }
        """;

    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), "cms-tbx-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void ParsesDeclarationsSignaturesAndTrapNumbers()
    {
        var index = ToolboxIndexParser.Parse(HeaderSample);

        var param = Assert.Single(index, f => f.Name == "ParamText");
        Assert.Equal("0xA98B", param.Trap);
        Assert.StartsWith("pascal void ParamText(ConstStringPtr p0", param.Signature);
        Assert.Contains(index, f => f.Name == "GetDialogItem" && f.Trap == "0xA98D");
        Assert.Contains(index, f => f.Name == "SndPlay" && f.Trap is null);
        Assert.Contains(index, f => f.Name == "NewPtr");
        Assert.DoesNotContain(index, f => f.Name is "FOO" or "if" or "ModalFilterProcPtr");
    }

    [Fact]
    public void IndexRoundTripsThroughTheCacheFile()
    {
        var path = Path.Combine(_dir, "index.json");
        var index = ToolboxIndexParser.Parse(HeaderSample);

        ToolboxIndexParser.Save(path, index);
        var loaded = ToolboxIndexParser.Load(path);

        Assert.Equal(index, loaded);
        Assert.Null(ToolboxIndexParser.Load(Path.Combine(_dir, "missing.json")));
    }

    [Fact]
    public void PrefixAndWordAreFoundAtTheCaret()
    {
        const string text = "x = ParamTex";
        Assert.Equal("ParamTex", CodeCompletionProvider.PrefixAt(text, text.Length));
        Assert.Equal("Param", CodeCompletionProvider.PrefixAt("ParamText(", 5));
        Assert.Equal("ParamText", CodeCompletionProvider.WordAt("ParamText(", 5));
        Assert.Equal(string.Empty, CodeCompletionProvider.PrefixAt("a + ", 4));
    }

    [Fact]
    public void SuggestionsAreOrderedGeneratedThenFileThenToolboxThenKeywords()
    {
        var generated = CodeCompletionProvider.ParseGeneratedHeader(
            "short MacStudioSetControlStatusTextText(DialogPtr dialog, const unsigned char *text);\n" +
            "#define MACSTUDIO_ID_CONTROLSTATUSTEXT \"StatusText\"\n");
        var toolbox = ToolboxIndexParser.Parse(HeaderSample);
        const string text = "int paramCount;\nParam";

        var items = CodeCompletionProvider.Suggest(text, text.Length, generated, toolbox);

        Assert.Equal(["paramCount", "ParamText"], items.Select(i => i.Text));
        Assert.Equal(CompletionKind.Identifier, items[0].Kind);
        Assert.Contains("[trap 0xA98B]", items[1].Description);

        var macStudio = CodeCompletionProvider.Suggest("MacStudioSet", 12, generated, toolbox);
        Assert.Equal("MacStudioSetControlStatusTextText", Assert.Single(macStudio).Text);
        Assert.Equal(CompletionKind.Generated, macStudio[0].Kind);
    }

    [Fact]
    public void ShortPrefixesAndTheWordUnderTheCaretYieldNothing()
    {
        Assert.Empty(CodeCompletionProvider.Suggest("P", 1, [], []));
        Assert.DoesNotContain(
            CodeCompletionProvider.Suggest("Param", 5, [], ToolboxIndexParser.Parse(HeaderSample)),
            s => s.Text == "Param");
    }

    [Fact]
    public void KeywordsAreSuggested()
    {
        var items = CodeCompletionProvider.Suggest("unsi", 4, [], []);

        Assert.Equal("unsigned", Assert.Single(items).Text);
    }

    [RetroFact]
    public async Task ParsesTheRealRetro68Headers()
    {
        var path = Path.Combine(_dir, "real-index.json");

        var index = await ToolboxIndexParser.LoadOrBuildAsync(path);

        Assert.True(index.Count > 800, $"only {index.Count} functions found");
        var paramText = Assert.Single(index, f => f.Name == "ParamText");
        Assert.Equal("0xA98B", paramText.Trap);
        Assert.Contains("ConstStringPtr", paramText.Signature);
        Assert.Contains(index, f => f.Name == "WaitNextEvent");
        Assert.Contains(index, f => f.Name == "NewHandle");
        Assert.True(File.Exists(path));
        Assert.Equal(index.Count, ToolboxIndexParser.Load(path)!.Count);
    }
}
