using System.Net;
using System.Text.Json.Nodes;
using ClassicMacIde.Core.Ai;

namespace ClassicMacIde.Core.Tests;

public sealed class AiTests
{
    private sealed class ScriptedProvider(params AiResponse[] replies) : IAiProvider
    {
        private readonly Queue<AiResponse> _replies = new(replies);

        public string Name => "scripted";

        public List<int> HistoryLengths { get; } = [];

        public Task<AiResponse> CompleteAsync(
            string systemPrompt, IReadOnlyList<AiMessage> messages,
            IReadOnlyList<AiToolDefinition> tools, CancellationToken cancellationToken)
        {
            HistoryLengths.Add(messages.Count);
            return Task.FromResult(_replies.Dequeue());
        }
    }

    private sealed class FakeHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        public string? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            RequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body) };
        }
    }

    private static AiResponse ToolCall(string tool, JsonObject input) =>
        new(new AiMessage(AiRole.Assistant, [new AiToolUseBlock("call1", tool, input)]), AiStopReason.ToolUse);

    private static AiResponse Text(string text) =>
        new(new AiMessage(AiRole.Assistant, [new AiTextBlock(text)]), AiStopReason.EndTurn);

    private static AiToolDefinition Tool(string name, bool mutates, Func<JsonObject, string> run) =>
        new(name, "d", new JsonObject { ["type"] = "object" }, run, mutates);

    [Fact]
    public async Task AgentRunsAReadOnlyToolAndFeedsTheResultBack()
    {
        var provider = new ScriptedProvider(ToolCall("read", new JsonObject { ["x"] = 1 }), Text("done"));
        var agent = new AiAgent(provider, [Tool("read", false, _ => "42")], "sys");

        var answer = await agent.SendAsync("go", null, null, CancellationToken.None);

        Assert.Equal("done", answer);
        Assert.Equal([1, 3], provider.HistoryLengths);
        var result = agent.History[2].Blocks.OfType<AiToolResultBlock>().Single();
        Assert.Equal("42", result.Content);
        Assert.False(result.IsError);
    }

    [Fact]
    public async Task MutatingToolsNeedApprovalAndDenialIsReportedToTheModel()
    {
        var ran = false;
        var tool = Tool("edit", true, _ => { ran = true; return "ok"; });
        var denied = new AiAgent(new ScriptedProvider(ToolCall("edit", []), Text("fine")), [tool], "s");

        await denied.SendAsync("go", (_, _) => Task.FromResult(false), null, CancellationToken.None);

        Assert.False(ran);
        Assert.True(denied.History[2].Blocks.OfType<AiToolResultBlock>().Single().IsError);

        var approved = new AiAgent(new ScriptedProvider(ToolCall("edit", []), Text("fine")), [tool], "s");
        await approved.SendAsync("go", (_, _) => Task.FromResult(true), null, CancellationToken.None);
        Assert.True(ran);

        ran = false;
        var noCallback = new AiAgent(new ScriptedProvider(ToolCall("edit", []), Text("fine")), [tool], "s");
        await noCallback.SendAsync("go", null, null, CancellationToken.None);
        Assert.False(ran);
    }

    [Fact]
    public async Task UnknownToolsAndToolExceptionsBecomeErrorResults()
    {
        var agent = new AiAgent(
            new ScriptedProvider(ToolCall("nope", []), ToolCall("boom", []), Text("end")),
            [Tool("boom", false, _ => throw new InvalidOperationException("bad"))], "s");

        await agent.SendAsync("go", null, null, CancellationToken.None);

        var errors = agent.History.SelectMany(message => message.Blocks.OfType<AiToolResultBlock>()).ToArray();
        Assert.All(errors, result => Assert.True(result.IsError));
        Assert.Contains("Unknown tool", errors[0].Content);
        Assert.Equal("bad", errors[1].Content);
    }

    [Fact]
    public async Task LoopIsBounded()
    {
        var replies = Enumerable.Range(0, 5).Select(_ => ToolCall("read", [])).ToArray();
        var agent = new AiAgent(new ScriptedProvider(replies), [Tool("read", false, _ => "x")], "s");

        var answer = await agent.SendAsync("go", null, null, CancellationToken.None, maxSteps: 3);

        Assert.Contains("Stopped after 3 steps", answer);
    }

    [Fact]
    public async Task AnthropicProviderBuildsTheRequestAndParsesToolCalls()
    {
        var reply = """{"content":[{"type":"text","text":"hi"},{"type":"tool_use","id":"t1","name":"read","input":{"a":1}}],"stop_reason":"tool_use"}""";
        var handler = new FakeHandler(HttpStatusCode.OK, reply);
        var provider = new AnthropicProvider(new HttpClient(handler), "key-123");

        var response = await provider.CompleteAsync(
            "system text", [AiMessage.User("hello")], [Tool("read", false, _ => "")], CancellationToken.None);

        Assert.Equal("key-123", handler.Request!.Headers.GetValues("x-api-key").Single());
        Assert.Equal("2023-06-01", handler.Request.Headers.GetValues("anthropic-version").Single());
        var body = JsonNode.Parse(handler.RequestBody!)!;
        Assert.Equal("claude-sonnet-5-5", body["model"]!.GetValue<string>());
        Assert.Equal("system text", body["system"]!.GetValue<string>());
        Assert.Equal("read", body["tools"]![0]!["name"]!.GetValue<string>());
        Assert.Equal(AiStopReason.ToolUse, response.StopReason);
        var call = response.Message.Blocks.OfType<AiToolUseBlock>().Single();
        Assert.Equal("t1", call.Id);
        Assert.Equal(1, call.Input["a"]!.GetValue<int>());
    }

    [Fact]
    public async Task AnthropicErrorsAreReadable()
    {
        var provider = new AnthropicProvider(
            new HttpClient(new FakeHandler(HttpStatusCode.Unauthorized, """{"error":{"message":"invalid x-api-key"}}""")), "k");

        var error = await Assert.ThrowsAsync<AiProviderException>(() =>
            provider.CompleteAsync("s", [AiMessage.User("x")], [], CancellationToken.None));

        Assert.Contains("check the API key", error.Message);
        Assert.Contains("invalid x-api-key", error.Message);
    }

    [Fact]
    public async Task OpenAiProviderMapsToolCallsAndToolResults()
    {
        var reply = """{"choices":[{"finish_reason":"tool_calls","message":{"content":null,"tool_calls":[{"id":"c1","type":"function","function":{"name":"read","arguments":"{\"a\":2}"}}]}}]}""";
        var handler = new FakeHandler(HttpStatusCode.OK, reply);
        var provider = new OpenAiProvider(new HttpClient(handler), "sk-1", "gpt-x", "http://localhost:1234/v1/");
        var history = new List<AiMessage>
        {
            AiMessage.User("hello"),
            new(AiRole.Assistant, [new AiToolUseBlock("c0", "read", new JsonObject())]),
            new(AiRole.User, [new AiToolResultBlock("c0", "result", false)]),
        };

        var response = await provider.CompleteAsync("sys", history, [Tool("read", false, _ => "")], CancellationToken.None);

        Assert.Equal("http://localhost:1234/v1/chat/completions", handler.Request!.RequestUri!.ToString());
        Assert.Equal("Bearer sk-1", handler.Request.Headers.Authorization!.ToString());
        var messages = JsonNode.Parse(handler.RequestBody!)!["messages"]!.AsArray();
        Assert.Equal(["system", "user", "assistant", "tool"], messages.Select(m => m!["role"]!.GetValue<string>()).ToArray());
        Assert.Equal("c0", messages[3]!["tool_call_id"]!.GetValue<string>());
        Assert.Equal(AiStopReason.ToolUse, response.StopReason);
        Assert.Equal(2, response.Message.Blocks.OfType<AiToolUseBlock>().Single().Input["a"]!.GetValue<int>());
    }

    [Fact]
    public async Task LocalOpenAiServersNeedNoKey()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, """{"choices":[{"finish_reason":"stop","message":{"content":"hello"}}]}""");
        var provider = new OpenAiProvider(new HttpClient(handler), null, "llama", "http://localhost:11434/v1");

        var response = await provider.CompleteAsync("s", [AiMessage.User("x")], [], CancellationToken.None);

        Assert.Null(handler.Request!.Headers.Authorization);
        Assert.Equal("hello", response.Message.Text);
    }
}
