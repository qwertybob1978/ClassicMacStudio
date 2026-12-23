using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ClassicMacIde.Core.Ai;

/// <summary>
/// The OpenAI chat-completions API, which many other services copy (Ollama, LM Studio,
/// OpenRouter and similar). The base URL is configurable; a local server may need no key.
/// </summary>
public sealed class OpenAiProvider : IStreamingAiProvider
{
    public const string DefaultBaseUrl = "https://api.openai.com/v1";

    private readonly HttpClient _http;
    private readonly string? _apiKey;
    private readonly string _model;
    private readonly string _baseUrl;

    public OpenAiProvider(HttpClient http, string? apiKey, string model, string baseUrl = DefaultBaseUrl)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        _apiKey = apiKey;
        _model = model;
        _baseUrl = baseUrl.TrimEnd('/');
    }

    public string Name => "OpenAI-compatible";

    public async Task<AiResponse> CompleteAsync(
        string systemPrompt, IReadOnlyList<AiMessage> messages,
        IReadOnlyList<AiToolDefinition> tools, CancellationToken cancellationToken)
    {
        var body = BuildRequest(systemPrompt, messages, tools);
        using var request = new HttpRequestMessage(HttpMethod.Post, _baseUrl + "/chat/completions")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        if (!string.IsNullOrWhiteSpace(_apiKey))
        {
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _apiKey);
        }

        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            string? detail = null;
            try
            {
                detail = JsonNode.Parse(text)?["error"]?["message"]?.GetValue<string>();
            }
            catch (JsonException)
            {
            }

            throw new AiProviderException($"The service returned HTTP {(int)response.StatusCode}: {detail ?? "no details"}");
        }

        return ParseResponse(text);
    }

    public async Task<AiResponse> CompleteStreamingAsync(
        string systemPrompt, IReadOnlyList<AiMessage> messages, IReadOnlyList<AiToolDefinition> tools,
        Action<string> onText, CancellationToken cancellationToken)
    {
        var body = BuildRequest(systemPrompt, messages, tools);
        body["stream"] = true;
        using var request = new HttpRequestMessage(HttpMethod.Post, _baseUrl + "/chat/completions")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        if (!string.IsNullOrWhiteSpace(_apiKey))
        {
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _apiKey);
        }

        await using var stream = await SseReader.OpenAsync(
            _http, request, (status, text) => $"The service returned HTTP {status}: {ErrorDetail(text) ?? "no details"}", cancellationToken)
            .ConfigureAwait(false);
        var accumulator = new OpenAiStreamAccumulator(onText);
        await foreach (var item in SseReader.ReadAsync(stream, cancellationToken).ConfigureAwait(false))
        {
            if (SseReader.ParseData(item.Data) is { } chunk)
            {
                accumulator.Feed(chunk);
            }
        }

        return accumulator.Build();
    }

    private static string? ErrorDetail(string text)
    {
        try
        {
            return JsonNode.Parse(text)?["error"]?["message"]?.GetValue<string>();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal JsonObject BuildRequest(
        string systemPrompt, IReadOnlyList<AiMessage> messages, IReadOnlyList<AiToolDefinition> tools)
    {
        var wire = new JsonArray { new JsonObject { ["role"] = "system", ["content"] = systemPrompt } };
        foreach (var message in messages)
        {
            if (message.Role == AiRole.User)
            {
                foreach (var result in message.Blocks.OfType<AiToolResultBlock>())
                {
                    wire.Add(new JsonObject { ["role"] = "tool", ["tool_call_id"] = result.ToolUseId, ["content"] = result.Content });
                }

                var text = message.Text;
                if (text.Length > 0)
                {
                    wire.Add(new JsonObject { ["role"] = "user", ["content"] = text });
                }
            }
            else
            {
                var assistant = new JsonObject { ["role"] = "assistant", ["content"] = message.Text };
                var calls = message.Blocks.OfType<AiToolUseBlock>().ToArray();
                if (calls.Length > 0)
                {
                    assistant["tool_calls"] = new JsonArray(calls.Select(call => (JsonNode)new JsonObject
                    {
                        ["id"] = call.Id,
                        ["type"] = "function",
                        ["function"] = new JsonObject { ["name"] = call.Name, ["arguments"] = call.Input.ToJsonString() },
                    }).ToArray());
                }

                wire.Add(assistant);
            }
        }

        var request = new JsonObject { ["model"] = _model, ["messages"] = wire };
        if (tools.Count > 0)
        {
            request["tools"] = new JsonArray(tools.Select(tool => (JsonNode)new JsonObject
            {
                ["type"] = "function",
                ["function"] = new JsonObject
                {
                    ["name"] = tool.Name,
                    ["description"] = tool.Description,
                    ["parameters"] = tool.InputSchema.DeepClone(),
                },
            }).ToArray());
        }

        return request;
    }

    internal static AiResponse ParseResponse(string json)
    {
        JsonNode? choice;
        try
        {
            choice = JsonNode.Parse(json)?["choices"]?[0];
        }
        catch (JsonException error)
        {
            throw new AiProviderException("The reply was not valid JSON: " + error.Message);
        }

        var message = choice?["message"] ?? throw new AiProviderException("The reply had no message.");
        var blocks = new List<AiBlock>();
        if (message["content"]?.GetValue<string>() is { Length: > 0 } content)
        {
            blocks.Add(new AiTextBlock(content));
        }

        foreach (var call in message["tool_calls"] as JsonArray ?? [])
        {
            var arguments = call?["function"]?["arguments"]?.GetValue<string>() ?? "{}";
            JsonObject input;
            try
            {
                input = JsonNode.Parse(string.IsNullOrWhiteSpace(arguments) ? "{}" : arguments) as JsonObject ?? [];
            }
            catch (JsonException)
            {
                input = [];
            }

            blocks.Add(new AiToolUseBlock(
                call?["id"]?.GetValue<string>() ?? Guid.NewGuid().ToString("N"),
                call?["function"]?["name"]?.GetValue<string>() ?? throw new AiProviderException("A tool call had no name."),
                input));
        }

        var stop = choice["finish_reason"]?.GetValue<string>() switch
        {
            "stop" => AiStopReason.EndTurn,
            "tool_calls" => AiStopReason.ToolUse,
            "length" => AiStopReason.MaxTokens,
            _ => blocks.OfType<AiToolUseBlock>().Any() ? AiStopReason.ToolUse : AiStopReason.Other,
        };
        return new AiResponse(new AiMessage(AiRole.Assistant, blocks), stop);
    }
}
