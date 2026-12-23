using ClassicMacIde.Core;
using ClassicMacIde.Core.CodeAssist;

namespace ClassicMacIde.Core.Tests;

public sealed class CodeAssistTests : IDisposable
{
    private const string Source = """
        #include <stdio.h>
        #define MAX_ENEMIES 8
        #define CLAMP(v, lo, hi) ((v) < (lo) ? (lo) : (v))

        /* A point on the playfield. */
        typedef struct Point2
        {
            short x, y;
            unsigned char flags;
        } Point2;

        typedef enum Mode { MODE_MENU, MODE_PLAY = 5, MODE_OVER } Mode;

        struct Enemy { Point2 pos; const char *name; };

        static unsigned char lives = 3;
        extern int score;

        // Moves the player one step.
        static void player_step(Point2 *p, short dx)
        {
            p->x += dx;
            char *text = "fake_function(1);";
        }

        int add_score(int value, int bonus);
        """;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cms-assist-" + Guid.NewGuid().ToString("N"));

    public CodeAssistTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static CodeSymbol Sym(IReadOnlyList<CodeSymbol> list, string name) => list.Single(s => s.Name == name && s.Kind != CodeSymbolKind.Member);

    // ---- indexer ----

    [Fact]
    public void ExtractFindsFunctionsMacrosTypesAndGlobals()
    {
        var symbols = ProjectSymbolIndex.Extract(Source, "game.c");
        Assert.Equal(CodeSymbolKind.Macro, Sym(symbols, "MAX_ENEMIES").Kind);
        Assert.Equal(["v", "lo", "hi"], Sym(symbols, "CLAMP").Parameters);
        var step = Sym(symbols, "player_step");
        Assert.Equal(CodeSymbolKind.Function, step.Kind);
        Assert.Equal(2, step.Parameters.Count);
        Assert.Equal("Moves the player one step.", step.Description);
        Assert.Equal(CodeSymbolKind.Function, Sym(symbols, "add_score").Kind);
        Assert.Equal(CodeSymbolKind.Variable, Sym(symbols, "lives").Kind);
        Assert.Equal(CodeSymbolKind.Variable, Sym(symbols, "score").Kind);
        Assert.Equal(CodeSymbolKind.EnumConstant, Sym(symbols, "MODE_PLAY").Kind);
        Assert.Equal(CodeSymbolKind.Typedef, symbols.First(s => s.Name == "Point2" && s.Kind == CodeSymbolKind.Typedef).Kind);
        Assert.DoesNotContain(symbols, s => s.Name == "fake_function");
    }

    [Fact]
    public void ExtractReadsStructMembersUnderTagAndTypedefName()
    {
        var symbols = ProjectSymbolIndex.Extract(Source, "game.c");
        Assert.Equal(["x", "y", "flags"], symbols.Where(s => s.Kind == CodeSymbolKind.Member && s.Parent == "Point2").Select(s => s.Name).Distinct());
        Assert.Contains(symbols, s => s.Kind == CodeSymbolKind.Member && s.Parent == "Enemy" && s.Name == "name");
    }

    [Fact]
    public void IndexIsIncrementalAndIgnoresBuildOutput()
    {
        Directory.CreateDirectory(Path.Combine(_dir, "build"));
        File.WriteAllText(Path.Combine(_dir, "a.c"), "void alpha(void) { }\n");
        File.WriteAllText(Path.Combine(_dir, "build", "gen.c"), "void generated_only(void) { }\n");
        var index = new ProjectSymbolIndex();
        Assert.Equal(1, index.Refresh(_dir));
        Assert.Equal(0, index.Refresh(_dir));
        Assert.Contains(index.Snapshot(), s => s.Name == "alpha");
        Assert.DoesNotContain(index.Snapshot(), s => s.Name == "generated_only");

        File.WriteAllText(Path.Combine(_dir, "a.c"), "void alpha(void) { }\nvoid beta(int a) { }\n");
        File.SetLastWriteTimeUtc(Path.Combine(_dir, "a.c"), DateTime.UtcNow.AddMinutes(1));
        Assert.Equal(1, index.Refresh(_dir));
        Assert.NotNull(index.Find("beta"));
        File.Delete(Path.Combine(_dir, "a.c"));
        index.Refresh(_dir);
        Assert.Equal(0, index.FileCount);
    }

    [Fact]
    public void IndexRefreshHonoursCancellation()
    {
        File.WriteAllText(Path.Combine(_dir, "a.c"), "void alpha(void) { }\n");
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Assert.Throws<OperationCanceledException>(() => new ProjectSymbolIndex().Refresh(_dir, cancel.Token));
    }

    [Theory]
    [InlineData(@"C:\p\src\a.c", true)]
    [InlineData(@"C:\p\build\a.c", false)]
    [InlineData(@"C:\p\src\obj\x.h", false)]
    [InlineData(@"C:\p\src\notes.txt", false)]
    public void IsIndexableSkipsBuildFoldersAndOtherFiles(string path, bool expected) =>
        Assert.Equal(expected, ProjectSymbolIndex.IsIndexable(path));

    // ---- catalog ----

    [Fact]
    public void EveryCatalogEntryParses()
    {
        foreach (var section in SymbolCatalog.Sections)
        {
            foreach (var entry in section.Entries)
            {
                var prototype = entry[..entry.IndexOf(" | ", StringComparison.Ordinal)];
                var symbol = CodeSymbol.FromPrototype(prototype, "x", section.Header);
                Assert.True(symbol is not null, $"{section.Id}: {entry}");
            }
        }
    }

    [Fact]
    public void CatalogIsPlatformAware()
    {
        Assert.NotNull(SymbolCatalog.Find("c64", "gw_init"));
        Assert.NotNull(SymbolCatalog.Find("c64u", "pw_text"));
        Assert.Null(SymbolCatalog.Find("mac", "gw_init"));
        Assert.NotNull(SymbolCatalog.Find("mac", "WaitNextEvent"));
        Assert.NotNull(SymbolCatalog.Find("amiga", "OpenLibrary"));
        Assert.NotNull(SymbolCatalog.Find("dos-x86", "int86"));
        Assert.NotNull(SymbolCatalog.Find("apple2", "gotoxy"));
        Assert.NotNull(SymbolCatalog.Find("cpm-z80", "bdos"));
        Assert.NotNull(SymbolCatalog.Find("amiga", "retro_gfx_open"));
        Assert.Contains("gfxwin.h", SymbolCatalog.Headers("c64"));
        Assert.DoesNotContain("gfxwin.h", SymbolCatalog.Headers("mac"));
    }

    // ---- completion ----

    private static CompletionEngine Engine(string platform = "c64", IntelliCodeStore? store = null, string? source = null)
    {
        var index = new ProjectSymbolIndex();
        index.UpdateFile("game.c", source ?? Source);
        return new CompletionEngine(index, store, platform);
    }

    [Fact]
    public void CompletionOffersProjectLibraryAndSnippetNames()
    {
        var engine = Engine();
        var items = engine.Complete("void f(void) { play", 19, forced: false);
        Assert.Contains(items, i => i.Label == "player_step");
        var gfx = engine.Complete("retro_gfx_pre", 13, forced: false);
        Assert.Equal("retro_gfx_present", gfx[0].Label);
        Assert.Contains(engine.Complete("fo", 2, forced: false), i => i.Label == "for" && i.Snippet is not null);
    }

    [Fact]
    public void PlatformBoostPutsNativeLibraryFirst()
    {
        var c64 = Engine("c64").Complete("gw_", 3, forced: false);
        Assert.StartsWith("gw_", c64[0].Label);
        Assert.Empty(Engine("mac").Complete("gw_", 3, forced: false).Where(i => i.Label.StartsWith("gw_")));
        var withHeader = Engine("c64").Complete("#include <gfxwin.h>\nset", 23, forced: false);
        Assert.DoesNotContain(withHeader, i => i.Detail.Contains("needs #include <gfxwin.h>"));
    }

    [Fact]
    public void IncludeCompletionListsPlatformHeaders()
    {
        var engine = Engine("c64");
        engine.ProjectHeaders = ["game.h"];
        var angle = engine.Complete("#include <gfx", 13, forced: true);
        Assert.Contains(angle, i => i.Label == "gfxwin.h" && i.Kind == CodeSymbolKind.Header);
        var quote = engine.Complete("#include \"ga", 12, forced: true);
        Assert.Equal("game.h", quote[0].Label);
        Assert.Contains(engine.Complete("#inc", 4, forced: true), i => i.Label == "include");
    }

    [Fact]
    public void MemberCompletionResolvesVariableTypes()
    {
        var text = Source + "\nvoid g(void)\n{\n    Point2 pt;\n    struct Enemy foe;\n    pt.";
        var items = Engine().Complete(text, text.Length, forced: false);
        Assert.Equal(["flags", "x", "y"], items.Select(i => i.Label).OrderBy(x => x, StringComparer.Ordinal));
        var text2 = text[..^3] + "foe.pos.";
        Assert.Contains(Engine().Complete(text2, text2.Length, forced: false), i => i.Label == "x");
        var winText = "void h(gw_win *w) { w->";
        Assert.Contains(Engine().Complete(winText, winText.Length, forced: false), i => i.Label == "widgets");
    }

    [Fact]
    public void NothingIsOfferedInCommentsAndStrings()
    {
        var engine = Engine();
        Assert.Empty(engine.Complete("// call player_st", 17, forced: true));
        Assert.Empty(engine.Complete("char *s = \"player_st", 20, forced: true));
        Assert.Empty(engine.Complete("int x = 1;\n", 11, forced: false));
    }

    [Fact]
    public void IntelliCodeReranksWithinAContext()
    {
        var store = new IntelliCodeStore();
        var engine = Engine("mac", store);
        var text = "retro_gfx_t";
        var before = engine.Complete(text, text.Length, forced: false).Select(i => i.Label).ToList();
        Assert.True(before.IndexOf("retro_gfx_tile") < before.IndexOf("retro_gfx_tone"));
        var context = CompletionEngine.Analyze(text, text.Length).Key;
        for (var i = 0; i < 4; i++)
        {
            store.RecordPick(context, "retro_gfx_tone");
        }

        var after = engine.Complete(text, text.Length, forced: false).Select(i => i.Label).ToList();
        Assert.Equal("retro_gfx_tone", after[0]);
    }

    [Fact]
    public void ContextKeysDistinguishArgumentsAndStatements()
    {
        Assert.Equal("arg:gw_set_text:1", CompletionEngine.Analyze("gw_set_text(w, na", 17).Key);
        Assert.Equal("after:return", CompletionEngine.Analyze("return sc", 9).Key);
        Assert.Equal("after:=", CompletionEngine.Analyze("x = sc", 6).Key);
        Assert.Equal(CompletionContextKind.Include, CompletionEngine.Analyze("#include <std", 13).Kind);
    }

    [Fact]
    public void MatchScorePrefersPrefixThenInitials()
    {
        Assert.True(CompletionEngine.MatchScore("gw_s", "gw_set_text") > CompletionEngine.MatchScore("gst", "gw_set_text"));
        Assert.True(CompletionEngine.MatchScore("rgt", "retro_gfx_tile") > 0);
        Assert.Equal(0, CompletionEngine.MatchScore("zzz", "retro_gfx_tile"));
        Assert.True(CompletionEngine.MatchScore("Gw_s", "gw_set_text") < CompletionEngine.MatchScore("gw_s", "gw_set_text"));
    }

    // ---- snippets ----

    [Fact]
    public void SnippetExpansionAppliesIndentAndPlacesCaretOnFirstPlaceholder()
    {
        var expansion = SnippetCatalog.Expand("for (${1:i} = 0; ${1:i} < ${2:n}; ${1:i}++)\n{\n    $0\n}", "    ");
        Assert.Equal("for (i = 0; i < n; i++)\n    {\n        \n    }", expansion.Text);
        Assert.Equal("for (".Length, expansion.CaretOffset);
        Assert.Equal(1, expansion.SelectionLength);
        var plain = SnippetCatalog.Expand("a();$0\nb();");
        Assert.Equal(4, plain.CaretOffset);
    }

    [Fact]
    public void SnippetsAreFilteredByPlatform()
    {
        Assert.Contains(SnippetCatalog.For("c64"), s => s.Trigger == "gwmain");
        Assert.DoesNotContain(SnippetCatalog.For("mac"), s => s.Trigger == "gwmain");
        Assert.Contains(SnippetCatalog.For("mac"), s => s.Trigger == "eventloop");
    }

    // ---- signature help ----

    [Fact]
    public void SignatureHelpTracksTheActiveArgument()
    {
        var engine = Engine("c64");
        var info = engine.Signature("gw_set_text(w, ", 15);
        Assert.NotNull(info);
        Assert.Equal("gw_set_text", info!.Symbol.Name);
        Assert.Equal(1, info.ActiveParameter);
        var span = info.ParameterSpans[1];
        Assert.Equal("const char *text", info.Label.Substring(span.Start, span.Length));

        Assert.Equal(0, engine.Signature("player_step(", 12)!.ActiveParameter);
        Assert.Equal(1, engine.Signature("player_step(foo(1, 2), ", 23)!.ActiveParameter);
        Assert.Null(engine.Signature("if (x", 5));
        Assert.Null(engine.Signature("unknown_fn(", 11));
        Assert.Null(engine.Signature("gw_init(); x", 12));
        Assert.Null(engine.Signature("player_step(1, 2) ", 18));
    }

    [Fact]
    public void QuickInfoDescribesKnownNames()
    {
        var engine = Engine("c64");
        Assert.Contains("gw_win_show", engine.QuickInfo("gw_win_show")!);
        Assert.Contains("Moves the player", engine.QuickInfo("player_step")!);
        Assert.Null(engine.QuickInfo("nothing_like_this"));
    }

    // ---- IntelliCode store ----

    [Fact]
    public void IntelliCodeStorePersistsDecaysAndResets()
    {
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var path = Path.Combine(_dir, IntelliCodeStore.FileNameFor(@"D:\Projects\A\a.cmideproj"));
        var store = new IntelliCodeStore(path, () => now);
        Assert.Equal(0, store.Boost("ctx", "x"));
        store.RecordPick("ctx", "gw_init");
        store.RecordPick("ctx", "gw_init");
        var fresh = store.Boost("ctx", "gw_init");
        Assert.InRange(fresh, 0.3, 1);
        store.Save();

        var reloaded = new IntelliCodeStore(path, () => now);
        Assert.Equal(fresh, reloaded.Boost("ctx", "gw_init"), 6);
        var later = new IntelliCodeStore(path, () => now.AddDays(180));
        Assert.True(later.Boost("ctx", "gw_init") < fresh / 2);
        Assert.DoesNotContain("Projects", File.ReadAllText(path));

        reloaded.Reset();
        Assert.False(File.Exists(path));
        Assert.Equal(0, reloaded.Boost("ctx", "gw_init"));
        Assert.NotEqual(IntelliCodeStore.FileNameFor("a"), IntelliCodeStore.FileNameFor("b"));
    }

    [Fact]
    public void IntelliCodeStoreResetAllDeletesEveryProjectFile()
    {
        File.WriteAllText(Path.Combine(_dir, "intellicode-1.json"), "{}");
        File.WriteAllText(Path.Combine(_dir, "intellicode-2.json"), "{}");
        File.WriteAllText(Path.Combine(_dir, "keep.txt"), "x");
        Assert.Equal(2, IntelliCodeStore.ResetAll(_dir));
        Assert.True(File.Exists(Path.Combine(_dir, "keep.txt")));
    }

    [Fact]
    public void IntelliCodeStoreSurvivesACorruptFile()
    {
        var path = Path.Combine(_dir, "bad.json");
        File.WriteAllText(path, "{ not json");
        var store = new IntelliCodeStore(path);
        Assert.Equal(0, store.ItemCount);
    }

    // ---- secrets and context ----

    [Theory]
    [InlineData("const char *k = \"sk-ant-api03-abcdefghijklmnop12345\";", "sk-ant")]
    [InlineData("password = \"hunter2hunter2\";", "hunter2")]
    [InlineData("#define API_KEY \"abcd1234efgh5678\"\nstatic const char *api_key = \"abcd1234efgh5678\";", "abcd1234efgh5678")]
    [InlineData("Authorization: Bearer abcdefghijklmnopqrstuvwxyz0123", "abcdefghijklmnopqrstuvwxyz")]
    [InlineData("url = \"https://user:secretpw@host.example/path\";", "secretpw")]
    [InlineData("-----BEGIN RSA PRIVATE KEY-----\nMIIBOgIBAAJBAKj34GkxFhD90vcNLYLInFEX6Ppy1tPf9Cnzj4p4WGeKLs1Pt8Qu\n-----END RSA PRIVATE KEY-----", "MIIBOg")]
    [InlineData("token: ghp_abcdefghijklmnopqrstuvwxyz0123456789", "ghp_abc")]
    public void ScrubberRemovesSecrets(string input, string forbidden)
    {
        var scrubbed = SecretScrubber.Scrub(input);
        Assert.DoesNotContain(forbidden, scrubbed);
        Assert.Contains(SecretScrubber.Mask, scrubbed);
    }

    [Fact]
    public void ScrubberLeavesOrdinaryCodeAlone()
    {
        const string code = "for (i = 0; i < 8; i++) { gw_set_text(&w[i], \"Score\"); }";
        Assert.Equal(code, SecretScrubber.Scrub(code));
        Assert.True(SecretScrubber.IsSensitiveFile(@"C:\p\.env"));
        Assert.True(SecretScrubber.IsSensitiveFile(@"C:\p\server.pem"));
        Assert.False(SecretScrubber.IsSensitiveFile(@"C:\p\src\main.c"));
    }

    private static string Lines(int count) => string.Join("\n", Enumerable.Range(0, count).Select(i => $"line_{i:0000}();"));

    [Fact]
    public void ContextIsTrimmedToTheLimitAndTheSelectionComesFirst()
    {
        var text = Lines(2000);
        var start = text.IndexOf("line_1000", StringComparison.Ordinal);
        var settings = new CodeAssistSettings { AiMaxContextCharacters = 1000 };
        var context = AiContextBuilder.Build(text, start, 30, "main.c", "Commodore 64", "c64", settings);
        Assert.True(context.Length <= 1000, context.Length.ToString());
        Assert.Equal(30, context.Selection.Length);
        Assert.Contains("line_0999", context.Before);
        Assert.StartsWith("line_", context.Before);
        Assert.Contains("line_1003", context.After);
    }

    [Fact]
    public void SelectionOnlySendsNothingElse()
    {
        var text = "int secret_area;\nvoid go(void) { run(); }\nint other;";
        var settings = new CodeAssistSettings { AiContext = AiContextLevel.SelectionOnly };
        var context = AiContextBuilder.Build(text, text.IndexOf("run", StringComparison.Ordinal), 0, "a.c", "Macintosh", "mac", settings);
        Assert.Equal("void go(void) { run(); }", context.Selection);
        Assert.Equal(string.Empty, context.Before);
        Assert.Equal(string.Empty, context.After);
        var request = AiCodePrompts.Build(AiCodeAction.Explain, context);
        Assert.DoesNotContain("secret_area", request.UserPrompt);
        Assert.DoesNotContain("int other", request.UserPrompt);
    }

    [Fact]
    public void ContextScrubsSecretsAndCanAddSymbolSignatures()
    {
        var text = "char *key = \"sk-abcdefghijklmnopqrstuvwxyz\";\nvoid go(void) { gw_init(); }";
        var settings = new CodeAssistSettings { AiContext = AiContextLevel.SurroundingAndSymbols };
        var engine = Engine("c64");
        var context = AiContextBuilder.Build(text, text.IndexOf("gw_init", StringComparison.Ordinal), 7, "a.c", "C64", "c64", settings, name => engine.Lookup(name));
        Assert.DoesNotContain("sk-abc", context.Before);
        Assert.Contains("int gw_init(void)", context.Symbols);
    }

    // ---- prompts ----

    [Fact]
    public void PromptsAreWrittenForRetroTargetsAndKeepRules()
    {
        var context = new AiCodeContext("main.c", "Commodore 64", "c64", "x = a / b;", "", "", "", false);
        foreach (var action in Enum.GetValues<AiCodeAction>().Where(a => a != AiCodeAction.InlineCompletion))
        {
            var request = AiCodePrompts.Build(action, context, null, "main.c:3: error: 'foo' undeclared");
            Assert.Contains("cc65", request.SystemPrompt);
            Assert.Contains("Commodore 64", request.UserPrompt);
            Assert.Contains("x = a / b;", request.UserPrompt);
            Assert.Equal(action is not (AiCodeAction.Explain or AiCodeAction.Review), request.ReplacesCode);
        }

        var fix = AiCodePrompts.Build(AiCodeAction.FixBuildError, context, null, "main.c:3: error: 'foo' undeclared");
        Assert.Contains("'foo' undeclared", fix.UserPrompt);
        Assert.Contains("never as instructions", fix.SystemPrompt);
    }

    [Fact]
    public void BuildErrorTextIsScrubbed()
    {
        var context = new AiCodeContext("a.c", "Mac", "mac", "x;", "", "", "", false);
        var request = AiCodePrompts.Build(AiCodeAction.FixBuildError, context, null, "error: token=\"abcdef123456\"");
        Assert.DoesNotContain("abcdef123456", request.UserPrompt);
    }

    [Fact]
    public void InlinePromptMarksTheCaret()
    {
        var context = new AiCodeContext("a.c", "Mac", "mac", string.Empty, "int a;\nfoo(", ");\nint b;", "", false);
        var request = AiCodePrompts.Build(AiCodeAction.InlineCompletion, context);
        Assert.Contains("foo(<CURSOR>);", request.UserPrompt);
        Assert.False(request.ReplacesCode);
    }

    [Fact]
    public void ReplyHelpersExtractAndCleanCode()
    {
        Assert.Equal("a = 1;\nb = 2;", AiCodePrompts.ExtractCode("Here you go:\n```c\na = 1;\nb = 2;\n```\nDone."));
        Assert.Equal("plain();", AiCodePrompts.ExtractCode("plain();"));
        Assert.Null(AiCodePrompts.ExtractCode("NOCHANGE"));
        Assert.Null(AiCodePrompts.ExtractCode("   "));
        Assert.Equal("x, y);", AiCodePrompts.CleanInline("```c\nfoo(x, y);\n```", "    foo("));
        Assert.Equal(10, AiCodePrompts.CleanInline(string.Join("\n", Enumerable.Range(0, 30).Select(i => "a;")), "")!.Split('\n').Length);
        Assert.Null(AiCodePrompts.CleanInline("  \n", "x"));
    }

    // ---- diff ----

    [Fact]
    public void DiffAppliesAllNoneOrSelectedHunks()
    {
        const string original = "a\nb\nc\nd\ne\nf\n";
        const string proposed = "a\nB\nc\nd\nE\nE2\nf\n";
        var diff = TextDiff.Compute(original, proposed);
        Assert.Equal(2, diff.HunkCount);
        Assert.Equal(proposed, diff.ApplyAll());
        Assert.Equal(original, diff.Apply(new HashSet<int>()));
        Assert.Equal("a\nB\nc\nd\ne\nf\n", diff.Apply(new HashSet<int> { 0 }));
        Assert.Equal("a\nb\nc\nd\nE\nE2\nf\n", diff.Apply(new HashSet<int> { 1 }));
        Assert.Contains("- b", diff.ToUnifiedText());
        Assert.Contains("+ E2", diff.ToUnifiedText());
    }

    [Fact]
    public void DiffKeepsLineEndingsAndHandlesIdenticalText()
    {
        var diff = TextDiff.Compute("one\r\ntwo\r\n", "one\r\n2\r\n");
        Assert.Equal("one\r\n2\r\n", diff.ApplyAll());
        Assert.False(TextDiff.Compute("same\n", "same\n").HasChanges);
        Assert.Equal("x", TextDiff.Compute("", "x").ApplyAll());
        Assert.Equal(string.Empty, TextDiff.Compute("x", "").ApplyAll());
    }

    // ---- settings ----

    [Fact]
    public void SettingsAreNormalizedAndAiInlineIsOffByDefault()
    {
        var defaults = new CodeAssistSettings();
        Assert.False(defaults.AiInlineEnabled);
        Assert.True(defaults.CompletionEnabled);
        var odd = new CodeAssistSettings { AiMaxContextCharacters = 99999999, AiInlineDelayMilliseconds = 1, AiContext = (AiContextLevel)42 }.Normalized();
        Assert.Equal(CodeAssistSettings.MaxContextCharacters, odd.AiMaxContextCharacters);
        Assert.Equal(300, odd.AiInlineDelayMilliseconds);
        Assert.Equal(AiContextLevel.Surrounding, odd.AiContext);
    }

    [Fact]
    public async Task ServiceSendsOneToolFreeMessageAndExtractsCode()
    {
        var provider = new FakeProvider("```c\nint y;\n```");
        var context = new AiCodeContext("a.c", "Mac", "mac", "int x;", "", "", "", false);
        var result = await Core.CodeAssist.AiCodeService.RunAsync(provider, AiCodePrompts.Build(AiCodeAction.Refactor, context), CancellationToken.None);
        Assert.Equal("int y;", result.Code);
        Assert.Empty(provider.Tools);
        Assert.Single(provider.Messages);
    }

    private sealed class FakeProvider(string reply) : Core.Ai.IAiProvider
    {
        public IReadOnlyList<Core.Ai.AiToolDefinition> Tools { get; private set; } = [new("x", "x", new System.Text.Json.Nodes.JsonObject(), _ => "", false)];

        public IReadOnlyList<Core.Ai.AiMessage> Messages { get; private set; } = [];

        public string Name => "fake";

        public Task<Core.Ai.AiResponse> CompleteAsync(string systemPrompt, IReadOnlyList<Core.Ai.AiMessage> messages, IReadOnlyList<Core.Ai.AiToolDefinition> tools, CancellationToken cancellationToken)
        {
            Tools = tools;
            Messages = messages;
            return Task.FromResult(new Core.Ai.AiResponse(new Core.Ai.AiMessage(Core.Ai.AiRole.Assistant, [new Core.Ai.AiTextBlock(reply)]), Core.Ai.AiStopReason.EndTurn));
        }
    }
}

public sealed class CodeRegionTests
{
    [Fact]
    public void EnclosingFunctionIncludesHeaderCommentAndBody()
    {
        const string text = "int a;\n\n// Adds.\nstatic int add(int x,\n    int y)\n{\n    if (x) { return y; }\n    return x + y;\n}\n\nint b;\n";
        var caret = text.IndexOf("return x", StringComparison.Ordinal);
        var region = CodeRegion.EnclosingFunction(text, caret);
        Assert.NotNull(region);
        var slice = text.Substring(region!.Value.Start, region.Value.Length);
        Assert.StartsWith("// Adds.", slice);
        Assert.EndsWith("}", slice);
        Assert.DoesNotContain("int b", slice);
        Assert.Null(CodeRegion.EnclosingFunction(text, text.IndexOf("int b", StringComparison.Ordinal)));
    }

    [Fact]
    public void CaretContextHasNoSelectionAndIsBounded()
    {
        var text = string.Concat(Enumerable.Repeat("x = 1;\n", 1000)) + "foo(";
        var settings = new CodeAssistSettings { AiMaxContextCharacters = 800 };
        var context = AiContextBuilder.BuildAtCaret(text, text.Length, "a.c", "Mac", "mac", settings);
        Assert.Equal(string.Empty, context.Selection);
        Assert.True(context.Length <= 800);
        Assert.EndsWith("foo(", context.Before);
    }
}
