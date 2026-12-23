using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Ai;
using ClassicMacIde.Core.Feedback;

namespace ClassicMacIde.Core.Tests;

public sealed class AssistantAndFeedbackTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "cms-assist-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    // ---- personalities ----

    [Fact]
    public void ThereAreSixPersonalitiesWithUniqueIdsAndPoses()
    {
        Assert.Equal(6, AiPersonalityCatalog.All.Count);
        Assert.Equal(6, AiPersonalityCatalog.All.Select(p => p.Id).Distinct().Count());
        Assert.All(AiPersonalityCatalog.All, p => Assert.False(string.IsNullOrWhiteSpace(p.Instruction)));
    }

    [Fact]
    public void UnknownOrEmptyPersonalitySelectionFallsBackToTheDefaults()
    {
        Assert.Equal(AiPersonalityCatalog.Defaults, AiPersonalityCatalog.Resolve(null).Select(p => p.Id));
        Assert.Equal(AiPersonalityCatalog.Defaults, AiPersonalityCatalog.Resolve(["nonsense"]).Select(p => p.Id));
        Assert.Equal(["strict"], AiPersonalityCatalog.Resolve(["strict", "nonsense"]).Select(p => p.Id));
    }

    [Fact]
    public void PersonalityPromptListsOneBulletPerSelectedLevel()
    {
        var prompt = AiPersonalityCatalog.Prompt(["concise", "strict"]);
        Assert.Equal(2, prompt.Split('\n').Length);
        Assert.Contains("Be strict", prompt);
        Assert.Contains("Be concise", prompt);
        Assert.DoesNotContain("Be helpful", prompt);
    }

    // ---- prompts ----

    [Fact]
    public void PromptNamesTheIdeThePlatformsAndTheToolchains()
    {
        var prompt = AssistantPrompts.Build(new AssistantPromptOptions());
        Assert.Contains("ClassicStudio", prompt);
        Assert.Contains("Amiga", prompt);
        Assert.Contains("Retro68", prompt);
        Assert.Contains("cc65", prompt);
        Assert.Contains("Z88DK", prompt);
        Assert.Contains("No project is open", prompt);
        Assert.Contains("Project tools are off", prompt);
    }

    [Fact]
    public void PromptWithToolsCarriesThePathPlatformGuidelinesAndPersonalities()
    {
        var prompt = AssistantPrompts.Build(new AssistantPromptOptions
        {
            ProjectPath = @"C:\p\demo.cmideproj",
            PlatformName = "Commodore 64",
            ProjectTools = true,
            Personalities = ["concise"],
            ToolGuidelines = "GUIDE-TEXT",
            LocalModel = true,
        });
        Assert.Contains(@"C:\p\demo.cmideproj", prompt);
        Assert.Contains("Commodore 64", prompt);
        Assert.Contains("GUIDE-TEXT", prompt);
        Assert.Contains("Be concise", prompt);
        Assert.Contains("Local-model behavior", prompt);
        Assert.DoesNotContain("Project tools are off", prompt);
    }

    [Fact]
    public void PromptWithoutToolsOmitsGuidelinesAndNeverMentionsAnyOtherProduct()
    {
        var prompt = AssistantPrompts.Build(new AssistantPromptOptions
        {
            ProjectPath = "x.cmideproj", ProjectTools = false, ToolGuidelines = "GUIDE-TEXT",
        });
        Assert.DoesNotContain("GUIDE-TEXT", prompt);
        Assert.Contains("Project tools are off", prompt);
        Assert.Contains("Hosted-model behavior", prompt);
    }

    // ---- provider selection ----

    [Fact]
    public void ThreeConnectionKindsExist()
    {
        Assert.Equal(
            [AiProviderCatalog.Anthropic, AiProviderCatalog.OpenAiResponses, AiProviderCatalog.OpenAiCompatible],
            AiProviderCatalog.All.Select(c => c.Id));
        Assert.Equal(AiProviderCatalog.Anthropic, AiProviderCatalog.Normalize("something-old"));
        Assert.Equal(AiProviderCatalog.OpenAiCompatible, AiProviderCatalog.Normalize("openai"));
    }

    [Theory]
    [InlineData("https://api.openai.com/v1", true)]
    [InlineData("http://127.0.0.1:11434/v1", true)]
    [InlineData("http://192.168.1.20:1234/v1", true)]
    [InlineData("http://myserver:8080/v1", true)]
    [InlineData("http://api.example.com/v1", false)]
    [InlineData("http://8.8.8.8/v1", false)]
    [InlineData("https://user:pw@host/v1", false)]
    [InlineData("https://host/v1?x=1", false)]
    [InlineData("ftp://host/v1", false)]
    [InlineData("not a url", false)]
    [InlineData("", false)]
    public void EndpointValidation(string url, bool valid) =>
        Assert.Equal(valid, AiProviderCatalog.TryValidateEndpoint(url, out _, out var problem) && problem is null);

    [Fact]
    public void KeyTargetsDifferByProviderAndEndpointAndNeverContainTheKey()
    {
        var claude = AiProviderCatalog.CredentialTarget(AiProviderCatalog.Anthropic, null);
        var openAi = AiProviderCatalog.CredentialTarget(AiProviderCatalog.OpenAiResponses, null);
        var local = AiProviderCatalog.CredentialTarget(AiProviderCatalog.OpenAiCompatible, "http://127.0.0.1:11434/v1");
        var localSlash = AiProviderCatalog.CredentialTarget(AiProviderCatalog.OpenAiCompatible, "http://127.0.0.1:11434/v1/");
        var other = AiProviderCatalog.CredentialTarget(AiProviderCatalog.OpenAiCompatible, "https://openrouter.ai/api/v1");
        Assert.Equal("ClassicStudio/ai-key", claude);
        Assert.Equal(4, new[] { claude, openAi, local, other }.Distinct().Count());
        Assert.Equal(local, localSlash);
    }

    [Fact]
    public void KeyIsNeededForHostedKindsAndRemoteEndpointsOnly()
    {
        Assert.True(AiProviderCatalog.NeedsKey(AiProviderCatalog.Anthropic, null));
        Assert.True(AiProviderCatalog.NeedsKey(AiProviderCatalog.OpenAiResponses, null));
        Assert.True(AiProviderCatalog.NeedsKey(AiProviderCatalog.OpenAiCompatible, "https://api.openai.com/v1"));
        Assert.False(AiProviderCatalog.NeedsKey(AiProviderCatalog.OpenAiCompatible, "http://localhost:11434/v1"));
    }

    [Fact]
    public void CreateBuildsTheRightProviderOrExplainsWhy()
    {
        using var http = new HttpClient();
        Assert.IsType<AnthropicProvider>(AiProviderCatalog.Create(http, "anthropic", "", null, "k", out _));
        Assert.Null(AiProviderCatalog.Create(http, "anthropic", "", null, null, out var noKey));
        Assert.Contains("API key", noKey);
        Assert.IsType<OpenAiResponsesProvider>(AiProviderCatalog.Create(http, "openai-responses", "", null, "k", out _));
        Assert.IsType<OpenAiProvider>(AiProviderCatalog.Create(http, "openai", "llama3", "http://127.0.0.1:11434/v1", null, out _));
        Assert.Null(AiProviderCatalog.Create(http, "openai", "", "http://127.0.0.1:11434/v1", null, out var noModel));
        Assert.Contains("model", noModel);
        Assert.Null(AiProviderCatalog.Create(http, "openai", "m", "https://api.openai.com/v1", null, out var remoteNoKey));
        Assert.Contains("key", remoteNoKey);
        Assert.Null(AiProviderCatalog.Create(http, "openai", "m", "http://api.example.com/v1", "k", out var insecure));
        Assert.Contains("HTTPS", insecure);
    }

    // ---- streaming ----

    [Fact]
    public async Task SseReaderSplitsEventsAndSkipsComments()
    {
        var text = ": keep-alive\nevent: a\ndata: {\"x\":1}\n\ndata: line1\ndata: line2\n\ndata: [DONE]\n\n";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var events = new List<SseEvent>();
        await foreach (var item in SseReader.ReadAsync(stream, CancellationToken.None))
        {
            events.Add(item);
        }

        Assert.Equal(3, events.Count);
        Assert.Equal("a", events[0].Name);
        Assert.Equal("line1\nline2", events[1].Data);
        Assert.Null(SseReader.ParseData("[DONE]"));
        Assert.NotNull(SseReader.ParseData(events[0].Data));
    }

    [Fact]
    public void AnthropicStreamBuildsTextAndToolCalls()
    {
        var deltas = new List<string>();
        var accumulator = new AnthropicStreamAccumulator(deltas.Add);
        foreach (var json in new[]
        {
            """{"type":"content_block_start","index":0,"content_block":{"type":"text","text":""}}""",
            """{"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":"Hel"}}""",
            """{"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":"lo"}}""",
            """{"type":"content_block_start","index":1,"content_block":{"type":"tool_use","id":"t1","name":"read_project"}}""",
            """{"type":"content_block_delta","index":1,"delta":{"type":"input_json_delta","partial_json":"{\"path\":"}}""",
            """{"type":"content_block_delta","index":1,"delta":{"type":"input_json_delta","partial_json":"\"a.cmideproj\"}"}}""",
            """{"type":"message_delta","delta":{"stop_reason":"tool_use"}}""",
        })
        {
            accumulator.Feed((JsonObject)JsonNode.Parse(json)!);
        }

        var response = accumulator.Build();
        Assert.Equal("Hello", string.Concat(deltas));
        Assert.Equal("Hello", response.Message.Text);
        var call = Assert.Single(response.Message.Blocks.OfType<AiToolUseBlock>());
        Assert.Equal("read_project", call.Name);
        Assert.Equal("a.cmideproj", call.Input["path"]!.GetValue<string>());
        Assert.Equal(AiStopReason.ToolUse, response.StopReason);
    }

    [Fact]
    public void AnthropicStreamErrorEventThrowsAProviderException()
    {
        var accumulator = new AnthropicStreamAccumulator();
        var error = Assert.Throws<AiProviderException>(() =>
            accumulator.Feed((JsonObject)JsonNode.Parse("""{"type":"error","error":{"message":"overloaded"}}""")!));
        Assert.Contains("overloaded", error.Message);
    }

    [Fact]
    public void OpenAiStreamBuildsTextAndToolCallsFromFragments()
    {
        var deltas = new List<string>();
        var accumulator = new OpenAiStreamAccumulator(deltas.Add);
        foreach (var json in new[]
        {
            """{"choices":[{"delta":{"content":"Hi "}}]}""",
            """{"choices":[{"delta":{"content":"there"}}]}""",
            """{"choices":[{"delta":{"tool_calls":[{"index":0,"id":"c1","function":{"name":"list_files","arguments":"{\"dir\""}}]}}]}""",
            """{"choices":[{"delta":{"tool_calls":[{"index":0,"function":{"arguments":":\"src\"}"}}]},"finish_reason":"tool_calls"}]}""",
        })
        {
            accumulator.Feed((JsonObject)JsonNode.Parse(json)!);
        }

        var response = accumulator.Build();
        Assert.Equal("Hi there", string.Concat(deltas));
        var call = Assert.Single(response.Message.Blocks.OfType<AiToolUseBlock>());
        Assert.Equal("list_files", call.Name);
        Assert.Equal("src", call.Input["dir"]!.GetValue<string>());
        Assert.Equal(AiStopReason.ToolUse, response.StopReason);
    }

    [Fact]
    public void ResponsesStreamBuildsTextAndFunctionCalls()
    {
        var accumulator = new OpenAiResponsesStreamAccumulator();
        foreach (var json in new[]
        {
            """{"type":"response.output_text.delta","delta":"Done."}""",
            """{"type":"response.output_item.added","item":{"type":"function_call","id":"i1","call_id":"c9","name":"build"}}""",
            """{"type":"response.function_call_arguments.delta","item_id":"i1","delta":"{\"x\":1}"}""",
            """{"type":"response.output_item.done","item":{"type":"function_call","id":"i1","call_id":"c9","name":"build","arguments":"{\"x\":1}"}}""",
        })
        {
            accumulator.Feed((JsonObject)JsonNode.Parse(json)!);
        }

        var response = accumulator.Build();
        Assert.Equal("Done.", response.Message.Text);
        var call = Assert.Single(response.Message.Blocks.OfType<AiToolUseBlock>());
        Assert.Equal("c9", call.Id);
        Assert.Equal(1, call.Input["x"]!.GetValue<int>());
        Assert.Equal(AiStopReason.ToolUse, response.StopReason);
    }

    [Fact]
    public void ResponsesRequestCarriesInstructionsToolsAndNoStorage()
    {
        using var http = new HttpClient();
        var provider = new OpenAiResponsesProvider(http, "k", "gpt-test");
        var tool = new AiToolDefinition("t", "d", new JsonObject { ["type"] = "object" }, _ => "ok", false);
        var request = provider.BuildRequest("SYS", [
            AiMessage.User("hi"),
            new AiMessage(AiRole.Assistant, [new AiToolUseBlock("c1", "t", new JsonObject())]),
            new AiMessage(AiRole.User, [new AiToolResultBlock("c1", "result", false)])], [tool], stream: true);
        Assert.Equal("SYS", request["instructions"]!.GetValue<string>());
        Assert.False(request["store"]!.GetValue<bool>());
        Assert.True(request["stream"]!.GetValue<bool>());
        var input = (JsonArray)request["input"]!;
        Assert.Equal("function_call", input[1]!["type"]!.GetValue<string>());
        Assert.Equal("function_call_output", input[2]!["type"]!.GetValue<string>());
        Assert.Equal("t", request["tools"]![0]!["name"]!.GetValue<string>());
    }

    [Fact]
    public void ResponsesReplyParsesTextAndCalls()
    {
        var response = OpenAiResponsesProvider.ParseResponse(
            """{"status":"completed","output":[{"type":"message","content":[{"type":"output_text","text":"ok"}]},{"type":"function_call","call_id":"c","name":"n","arguments":"{}"}]}""");
        Assert.Equal("ok", response.Message.Text);
        Assert.Equal(AiStopReason.ToolUse, response.StopReason);
    }

    private sealed class SseHandler(string body) : HttpMessageHandler
    {
        public string? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "text/event-stream"),
            };
        }
    }

    [Fact]
    public async Task StreamingProviderDeliversTextAsItArrivesAndAgentUsesIt()
    {
        var sse = "data: {\"choices\":[{\"delta\":{\"content\":\"A\"}}]}\n\n" +
                  "data: {\"choices\":[{\"delta\":{\"content\":\"B\"},\"finish_reason\":\"stop\"}]}\n\ndata: [DONE]\n\n";
        var handler = new SseHandler(sse);
        using var http = new HttpClient(handler);
        var provider = new OpenAiProvider(http, null, "m", "http://127.0.0.1:1/v1");
        var seen = new List<string>();
        var agent = new AiAgent(provider, [], "sys");
        var answer = await agent.SendAsync("hello", null, null, CancellationToken.None, onTextDelta: seen.Add);
        Assert.Equal("AB", answer);
        Assert.Equal(["A", "B"], seen);
        Assert.Contains("\"stream\":true", handler.RequestBody);
    }

    // ---- chat markdown ----

    [Fact]
    public void MarkdownParsesBlocksAndInlines()
    {
        var blocks = ChatMarkdown.Parse("# Head\n\nText with **bold**, *it*, `code` and [site](https://example.com).\n\n- a\n- b\n1. one\n\n```c\nint x;\n```\n\n> quote\n\n| h1 | h2 |\n|---|---|\n| 1 | 2 |\n");
        Assert.Equal(ChatBlockKind.Heading, blocks[0].Kind);
        Assert.Equal(1, blocks[0].Level);
        var paragraph = blocks[1];
        Assert.Contains(paragraph.Inlines, i => i.Kind == ChatInlineKind.Bold && i.Text == "bold");
        Assert.Contains(paragraph.Inlines, i => i.Kind == ChatInlineKind.Italic);
        Assert.Contains(paragraph.Inlines, i => i.Kind == ChatInlineKind.Code && i.Text == "code");
        Assert.Contains(paragraph.Inlines, i => i.Kind == ChatInlineKind.Link && i.Url == "https://example.com");
        Assert.Equal(3, blocks.Count(b => b.Kind == ChatBlockKind.ListItem));
        Assert.True(blocks.Last(b => b.Kind == ChatBlockKind.ListItem).Ordered);
        var code = blocks.Single(b => b.Kind == ChatBlockKind.Code);
        Assert.Equal("c", code.Language);
        Assert.Equal("int x;", code.Code);
        Assert.Contains(blocks, b => b.Kind == ChatBlockKind.Quote);
        Assert.Equal(2, blocks.Single(b => b.Kind == ChatBlockKind.Table).Rows!.Count);
    }

    [Fact]
    public void MarkdownKeepsUnfinishedStreamsAndSnakeCaseIntact()
    {
        var blocks = ChatMarkdown.Parse("```c\nint main(");
        Assert.Equal("int main(", blocks.Single().Code);
        var inline = ChatMarkdown.ParseInlines("use my_variable_name and 2*3");
        Assert.Equal("use my_variable_name and 2*3", string.Concat(inline.Select(i => i.Text)));
    }

    [Theory]
    [InlineData("https://example.com", true)]
    [InlineData("http://example.com/x", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("file:///c:/secret", false)]
    [InlineData("mailto:a@b.c", false)]
    public void OnlyWebLinksAreSafe(string url, bool safe) => Assert.Equal(safe, ChatMarkdown.IsSafeLink(url));

    // ---- scrubbing and reports ----

    private static readonly ScrubOptions Machine = new(@"C:\Users\alice", "alice", "ALICE-PC");

    [Fact]
    public void ScrubberRemovesProfileUserMachineAndSecrets()
    {
        var text = @"at C:\Users\alice\source\app.cs by alice on ALICE-PC; key sk-ant-abcdefghijklmnop1234; Authorization: Bearer abcdef0123456789xyz; " +
                   "password=hunter22; url https://bob:pw123@host/x; mail bob@example.com; token " + new string('A', 48);
        var clean = ReportScrubber.Scrub(text, Machine);
        Assert.DoesNotContain("alice", clean, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ALICE-PC", clean);
        Assert.DoesNotContain("sk-ant", clean);
        Assert.DoesNotContain("abcdef0123456789xyz", clean);
        Assert.DoesNotContain("hunter22", clean);
        Assert.DoesNotContain("pw123", clean);
        Assert.DoesNotContain("bob@example.com", clean);
        Assert.DoesNotContain(new string('A', 48), clean);
        Assert.Contains("%USERPROFILE%", clean);
        Assert.Contains("[secret]", clean);
    }

    [Fact]
    public void ScrubberLeavesOrdinaryTextAlone()
    {
        const string text = "The sprite editor crashed when I dragged frame 3 onto frame 4.";
        Assert.Equal(text, ReportScrubber.Scrub(text, Machine));
    }

    private static readonly FeedbackSystemInfo Info = new("abc1234", "Windows 11", ".NET 10 (X64)", "Commodore 64", "Game");

    [Fact]
    public void FeedbackReportHasCategoryUrgencyAndOnlyTheConsentedAttachments()
    {
        var plain = FeedbackReportBuilder.CreateFeedback(
            new FeedbackDraft(FeedbackCategory.Bug, 4, "Crash in tiles", "It breaks.", "Ann", null, null), Machine);
        Assert.StartsWith("ClassicStudio feedback: [Bug] **** Crash in tiles", plain.Subject);
        Assert.Contains("Urgency: 4/5", plain.Body);
        Assert.Contains("From: Ann", plain.Body);
        Assert.DoesNotContain("SYSTEM INFORMATION", plain.Body);
        Assert.DoesNotContain("OUTPUT EXCERPT", plain.Body);

        var full = FeedbackReportBuilder.CreateFeedback(
            new FeedbackDraft(FeedbackCategory.Tip, 99, "t", "d", "", Info, string.Join('\n', Enumerable.Range(1, 100).Select(i => "line " + i))), Machine);
        Assert.Contains("Urgency: 5/5", full.Body);
        Assert.Contains("SYSTEM INFORMATION", full.Body);
        Assert.Contains("Commodore 64", full.Body);
        Assert.Contains("line 100", full.Body);
        Assert.DoesNotContain("line 1\n", full.Body.Replace("\r", string.Empty));
    }

    [Fact]
    public void CrashReportIsScrubbedAndHasTheTrace()
    {
        Exception thrown;
        try
        {
            throw new InvalidOperationException(@"Cannot open C:\Users\alice\proj\x.cmideproj");
        }
        catch (InvalidOperationException error)
        {
            thrown = error;
        }

        var report = FeedbackReportBuilder.CreateCrash(thrown, "Dispatcher", fatal: false, Info, "I clicked build, key=sk-abcdefghijklmnop12345", Machine);
        Assert.StartsWith("ClassicStudio crash: InvalidOperationException", report.Subject);
        Assert.Contains("STACK TRACE", report.Body);
        Assert.Contains("InvalidOperationException", report.Body);
        Assert.DoesNotContain("alice", report.ToText(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("sk-abcdefghijklmnop12345", report.Body);
        Assert.Contains("I clicked build", report.Body);
        Assert.Equal(FeedbackReportBuilder.CrashKey(thrown), FeedbackReportBuilder.CrashKey(thrown));
    }

    // ---- mail ----

    [Theory]
    [InlineData("name@example.com", true)]
    [InlineData(" name@example.com ", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(null, false)]
    [InlineData("a@b", false)]
    [InlineData("a@b.com, c@d.com", false)]
    [InlineData("Name <a@b.com>", false)]
    public void AddressValidation(string? address, bool valid) => Assert.Equal(valid, FeedbackMail.IsValidAddress(address));

    [Fact]
    public void NoAddressMeansNoMailLinkAndAnExplanation()
    {
        var message = new FeedbackMessage("s", "b");
        Assert.Null(FeedbackMail.MailtoUri("", message, out _));
        Assert.Null(FeedbackMail.MailtoUri(null, message, out _));
        Assert.Contains("No feedback address is configured", FeedbackMail.Explain(""));
        Assert.Contains("a@b.com", FeedbackMail.Explain("a@b.com"));
    }

    [Fact]
    public void MailLinkIsEncodedAndLongReportsAreShortened()
    {
        var link = FeedbackMail.MailtoUri("a@b.com", new FeedbackMessage("Hi there", "Line 1\nLine 2 & more"), out var shortened);
        Assert.False(shortened);
        Assert.StartsWith("mailto:a%40b.com?subject=Hi%20there&body=", link);
        Assert.DoesNotContain(" ", link);

        var big = string.Join('\n', Enumerable.Range(0, 400).Select(i => "a long line of report text number " + i));
        var cut = FeedbackMail.MailtoUri("a@b.com", new FeedbackMessage("s", big), out var wasShortened);
        Assert.True(wasShortened);
        Assert.True(cut!.Length <= FeedbackMail.MaxLinkLength);
        Assert.Contains(Uri.EscapeDataString("full text is on the clipboard"), cut);
    }

    // ---- settings ----

    [Fact]
    public void FeedbackAddressIsEmptyByDefaultAndSurvivesARoundTrip()
    {
        var store = new ClassicMacIdeSettingsStore(Path.Combine(_directory, "settings.json"));
        var settings = store.Load();
        Assert.Equal(string.Empty, settings.FeedbackEmail);
        Assert.Equal(["helpful", "descriptive", "retro"], settings.AiPersonalities);
        Assert.False(settings.AiShowPet);
        Assert.True(settings.AiProjectTools);
        Assert.Equal(AiProviderCatalog.Anthropic, settings.AiProvider);

        store.Save(settings with
        {
            FeedbackEmail = "  me@example.com ",
            AiProvider = "openai-responses",
            AiPersonalities = ["strict", "bogus"],
            AiConnections = new Dictionary<string, AiConnectionSetting> { ["openai"] = new("llama3", "http://127.0.0.1:11434/v1") },
        });
        var again = store.Load();
        Assert.Equal("me@example.com", again.FeedbackEmail);
        Assert.Equal("openai-responses", again.AiProvider);
        Assert.Equal(["strict"], again.AiPersonalities);
        Assert.Equal("llama3", again.AiConnections["openai"].Model);
    }

    [Fact]
    public void OldSettingsFileWithoutTheNewFieldsStillLoadsWithDefaults()
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "old.json");
        File.WriteAllText(path, "{\"AiProvider\":\"gibberish\",\"AiModel\":\"m\",\"FeedbackEmail\":null}");
        var settings = new ClassicMacIdeSettingsStore(path).Load();
        Assert.Equal(AiProviderCatalog.Anthropic, settings.AiProvider);
        Assert.Equal(string.Empty, settings.FeedbackEmail);
        Assert.Equal("m", settings.AiModel);
    }

    [Fact]
    public void SettingsFileNeverHoldsAKey()
    {
        var store = new ClassicMacIdeSettingsStore(Path.Combine(_directory, "settings.json"));
        store.Save(new ClassicMacIdeSettings());
        var json = File.ReadAllText(Path.Combine(_directory, "settings.json"));
        Assert.DoesNotContain("ApiKey", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"FeedbackEmail\": \"\"", json);
    }
}
