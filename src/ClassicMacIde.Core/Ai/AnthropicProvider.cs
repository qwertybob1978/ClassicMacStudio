using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ClassicMacIde.Core.Ai;

/// <summary>The Anthropic Messages API.</summary>
public sealed class AnthropicProvider : IStreamingAiProvider
{
    public const string DefaultModel = "claude-sonnet-5-5";
    public const string DefaultEndpoint = "https://api.anthropic.com/v1/messages";

    private readonly HttpClient _http;
    private readonly string _apiKey;
    private readonly string _model;
    private readonly string _endpoint;
    private readonly int _maxTokens;

    public AnthropicProvider(
        HttpClient http, string apiKey, string model = DefaultModel,
        string endpoint = DefaultEndpoint, int maxTokens = 4096)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
        _apiKey = apiKey;
        _model = model;
        _endpoint = endpoint;
        _maxTokens = maxTokens;
    }

    public string Name => "Anthropic";

    public async Task<AiResponse> CompleteAsync(
        string systemPrompt, IReadOnlyList<AiMessage> messages,
        IReadOnlyList<AiToolDefinition> tools, CancellationToken cancellationToken)
    {
        var body = BuildRequest(systemPrompt, messages, tools);
        using var request = new HttpRequestMessage(HttpMethod.Post, _endpoint)
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("x-api-key", _apiKey);
        request.Headers.Add("anthropic-version", "2023-06-01");
        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new AiProviderException(DescribeError((int)response.StatusCode, text));
        }

        return ParseResponse(text);
    }

    public async Task<AiResponse> CompleteStreamingAsync(
        string systemPrompt, IReadOnlyList<AiMessage> messages, IReadOnlyList<AiToolDefinition> tools,
        Action<string> onText, CancellationToken cancellationToken)
    {
        var body = BuildRequest(systemPrompt, messages, tools);
        body["stream"] = true;
        using var request = new HttpRequestMessage(HttpMethod.Post, _endpoint)
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("x-api-key", _apiKey);
        request.Headers.Add("anthropic-version", "2023-06-01");
        await using var stream = await SseReader.OpenAsync(_http, request, DescribeError, cancellationToken).ConfigureAwait(false);
        var accumulator = new AnthropicStreamAccumulator(onText);
        await foreach (var item in SseReader.ReadAsync(stream, cancellationToken).ConfigureAwait(false))
        {
            if (SseReader.ParseData(item.Data) is { } evt)
            {
                accumulator.Feed(evt);
            }
        }

        return accumulator.Build();
    }

    internal JsonObject BuildRequest(
        string systemPrompt, IReadOnlyList<AiMessage> messages, IReadOnlyList<AiToolDefinition> tools)
    {
        var request = new JsonObject
        {
            ["model"] = _model,
            ["max_tokens"] = _maxTokens,
            ["system"] = systemPrompt,
            ["messages"] = new JsonArray(messages.Select(ToJson).ToArray()),
        };
        if (tools.Count > 0)
        {
            request["tools"] = new JsonArray(tools.Select(tool => (JsonNode)new JsonObject
            {
                ["name"] = tool.Name,
                ["description"] = tool.Description,
                ["input_schema"] = tool.InputSchema.DeepClone(),
            }).ToArray());
        }

        return request;
    }

    private static JsonNode ToJson(AiMessage message) => new JsonObject
    {
        ["role"] = message.Role == AiRole.User ? "user" : "assistant",
        ["content"] = new JsonArray(message.Blocks.Select(block => block switch
        {
            AiTextBlock text => (JsonNode)new JsonObject { ["type"] = "text", ["text"] = text.Text },
            AiToolUseBlock use => new JsonObject
            {
                ["type"] = "tool_use", ["id"] = use.Id, ["name"] = use.Name, ["input"] = use.Input.DeepClone(),
            },
            AiToolResultBlock result => new JsonObject
            {
                ["type"] = "tool_result", ["tool_use_id"] = result.ToolUseId,
                ["content"] = result.Content, ["is_error"] = result.IsError,
            },
            _ => throw new InvalidOperationException("Unknown block."),
        }).ToArray()),
    };

    internal static AiResponse ParseResponse(string json)
    {
        JsonObject root;
        try
        {
            root = JsonNode.Parse(json) as JsonObject ?? throw new AiProviderException("The reply was not a JSON object.");
        }
        catch (JsonException error)
        {
            throw new AiProviderException("The reply was not valid JSON: " + error.Message);
        }

        var blocks = new List<AiBlock>();
        foreach (var item in root["content"] as JsonArray ?? [])
        {
            switch (item?["type"]?.GetValue<string>())
            {
                case "text":
                    blocks.Add(new AiTextBlock(item["text"]?.GetValue<string>() ?? string.Empty));
                    break;
                case "tool_use":
                    blocks.Add(new AiToolUseBlock(
                        item["id"]?.GetValue<string>() ?? throw new AiProviderException("A tool call had no id."),
                        item["name"]?.GetValue<string>() ?? throw new AiProviderException("A tool call had no name."),
                        item["input"] as JsonObject ?? []));
                    break;
            }
        }

        var stop = root["stop_reason"]?.GetValue<string>() switch
        {
            "end_turn" or "stop_sequence" => AiStopReason.EndTurn,
            "tool_use" => AiStopReason.ToolUse,
            "max_tokens" => AiStopReason.MaxTokens,
            _ => AiStopReason.Other,
        };
        return new AiResponse(new AiMessage(AiRole.Assistant, blocks), stop);
    }

    internal static string DescribeError(int status, string body)
    {
        string? detail = null;
        try
        {
            detail = JsonNode.Parse(body)?["error"]?["message"]?.GetValue<string>();
        }
        catch (JsonException)
        {
        }

        var hint = status switch
        {
            401 => " (check the API key)",
            429 => " (rate limited; try again shortly)",
            >= 500 => " (the service is having trouble)",
            _ => string.Empty,
        };
        return $"Anthropic returned HTTP {status}{hint}: {detail ?? "no details"}";
    }
}
