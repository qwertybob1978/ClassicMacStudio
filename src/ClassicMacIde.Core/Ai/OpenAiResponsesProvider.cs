using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ClassicMacIde.Core.Ai;

/// <summary>The OpenAI Responses API (the Codex and GPT models). Replies stream when the caller asks for the text as it arrives.</summary>
public sealed class OpenAiResponsesProvider : IStreamingAiProvider
{
    public const string DefaultModel = "gpt-5.5";
    public const string DefaultBaseUrl = "https://api.openai.com/v1";

    private readonly HttpClient _http;
    private readonly string? _apiKey;
    private readonly string _model;
    private readonly string _baseUrl;

    public OpenAiResponsesProvider(HttpClient http, string? apiKey, string model = DefaultModel, string baseUrl = DefaultBaseUrl)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        _apiKey = apiKey;
        _model = model;
        _baseUrl = baseUrl.TrimEnd('/');
    }

    public string Name => "OpenAI";

    public async Task<AiResponse> CompleteAsync(
        string systemPrompt, IReadOnlyList<AiMessage> messages,
        IReadOnlyList<AiToolDefinition> tools, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(BuildRequest(systemPrompt, messages, tools, stream: false));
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
        using var request = CreateRequest(BuildRequest(systemPrompt, messages, tools, stream: true));
        await using var stream = await SseReader.OpenAsync(_http, request, DescribeError, cancellationToken).ConfigureAwait(false);
        var accumulator = new OpenAiResponsesStreamAccumulator(onText);
        await foreach (var item in SseReader.ReadAsync(stream, cancellationToken).ConfigureAwait(false))
        {
            if (SseReader.ParseData(item.Data) is { } evt)
            {
                accumulator.Feed(evt);
            }
        }

        return accumulator.Build();
    }

    private HttpRequestMessage CreateRequest(JsonObject body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, _baseUrl + "/responses")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        if (!string.IsNullOrWhiteSpace(_apiKey))
        {
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _apiKey);
        }

        return request;
    }

    internal JsonObject BuildRequest(
        string systemPrompt, IReadOnlyList<AiMessage> messages, IReadOnlyList<AiToolDefinition> tools, bool stream)
    {
        var input = new JsonArray();
        foreach (var message in messages)
        {
            if (message.Role == AiRole.User)
            {
                foreach (var result in message.Blocks.OfType<AiToolResultBlock>())
                {
                    input.Add(new JsonObject { ["type"] = "function_call_output", ["call_id"] = result.ToolUseId, ["output"] = result.Content });
                }

                if (message.Text.Length > 0)
                {
                    input.Add(new JsonObject { ["role"] = "user", ["content"] = message.Text });
                }
            }
            else
            {
                if (message.Text.Length > 0)
                {
                    input.Add(new JsonObject { ["role"] = "assistant", ["content"] = message.Text });
                }

                foreach (var call in message.Blocks.OfType<AiToolUseBlock>())
                {
                    input.Add(new JsonObject
                    {
                        ["type"] = "function_call", ["call_id"] = call.Id, ["name"] = call.Name,
                        ["arguments"] = call.Input.ToJsonString(),
                    });
                }
            }
        }

        var request = new JsonObject
        {
            ["model"] = _model,
            ["instructions"] = systemPrompt,
            ["input"] = input,
            ["store"] = false,
            ["stream"] = stream,
        };
        if (tools.Count > 0)
        {
            request["tools"] = new JsonArray(tools.Select(tool => (JsonNode)new JsonObject
            {
                ["type"] = "function",
                ["name"] = tool.Name,
                ["description"] = tool.Description,
                ["parameters"] = tool.InputSchema.DeepClone(),
            }).ToArray());
        }

        return request;
    }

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
        var text = new StringBuilder();
        foreach (var item in root["output"] as JsonArray ?? [])
        {
            switch (item?["type"]?.GetValue<string>())
            {
                case "message":
                    foreach (var part in item["content"] as JsonArray ?? [])
                    {
                        if (part?["type"]?.GetValue<string>() == "output_text")
                        {
                            text.Append(part["text"]?.GetValue<string>());
                        }
                    }

                    break;
                case "function_call":
                    blocks.Add(new AiToolUseBlock(
                        item["call_id"]?.GetValue<string>() ?? throw new AiProviderException("A tool call had no id."),
                        item["name"]?.GetValue<string>() ?? throw new AiProviderException("A tool call had no name."),
                        AnthropicStreamAccumulator.ParseArguments(item["arguments"]?.GetValue<string>() ?? string.Empty)));
                    break;
            }
        }

        if (text.Length > 0)
        {
            blocks.Insert(0, new AiTextBlock(text.ToString()));
        }

        var calls = blocks.OfType<AiToolUseBlock>().Any();
        var stop = calls ? AiStopReason.ToolUse
            : root["status"]?.GetValue<string>() == "incomplete" ? AiStopReason.MaxTokens : AiStopReason.EndTurn;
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
        return $"OpenAI returned HTTP {status}{hint}: {detail ?? "no details"}";
    }
}
