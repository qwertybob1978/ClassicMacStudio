using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ClassicMacIde.Core.Ai;

/// <summary>A provider that can hand over the answer text while it is being generated.</summary>
public interface IStreamingAiProvider : IAiProvider
{
    /// <summary>Like <see cref="IAiProvider.CompleteAsync"/>, calling <paramref name="onText"/> for every piece of answer text as it arrives.</summary>
    Task<AiResponse> CompleteStreamingAsync(
        string systemPrompt,
        IReadOnlyList<AiMessage> messages,
        IReadOnlyList<AiToolDefinition> tools,
        Action<string> onText,
        CancellationToken cancellationToken);
}

/// <summary>One server-sent event: the optional event name and the joined data lines.</summary>
public readonly record struct SseEvent(string? Name, string Data);

/// <summary>Reads a server-sent-events stream (the wire format of streamed model answers).</summary>
public static class SseReader
{
    public static async IAsyncEnumerable<SseEvent> ReadAsync(
        Stream stream, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8);
        string? name = null;
        var data = new StringBuilder();
        while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            if (line.Length == 0)
            {
                if (data.Length > 0)
                {
                    yield return new SseEvent(name, data.ToString());
                }

                name = null;
                data.Clear();
                continue;
            }

            if (line[0] == ':')
            {
                continue; // comment / keep-alive
            }

            var colon = line.IndexOf(':');
            var field = colon < 0 ? line : line[..colon];
            var value = colon < 0 ? string.Empty : line[(colon + 1)..].TrimStart(' ');
            if (field == "event")
            {
                name = value;
            }
            else if (field == "data")
            {
                if (data.Length > 0)
                {
                    data.Append('\n');
                }

                data.Append(value);
            }
        }

        if (data.Length > 0)
        {
            yield return new SseEvent(name, data.ToString());
        }
    }

    /// <summary>Parses the data of an event; null for the end marker and for non-JSON keep-alives.</summary>
    public static JsonObject? ParseData(string data)
    {
        if (data == "[DONE]")
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(data) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Sends a request and returns the open stream; throws <see cref="AiProviderException"/> with <paramref name="describe"/> on an HTTP error.</summary>
    internal static async Task<Stream> OpenAsync(
        HttpClient http, HttpRequestMessage request, Func<int, string, string> describe, CancellationToken cancellationToken)
    {
        var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            try
            {
                var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                throw new AiProviderException(describe((int)response.StatusCode, text));
            }
            finally
            {
                response.Dispose();
            }
        }

        return new ResponseStream(response, await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false));
    }

    private sealed class ResponseStream(HttpResponseMessage response, Stream inner) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => inner.ReadAsync(buffer, cancellationToken);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
                response.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}

/// <summary>Collects a streamed Anthropic Messages answer into the same <see cref="AiResponse"/> a non-streamed call returns.</summary>
public sealed class AnthropicStreamAccumulator(Action<string>? onText = null)
{
    private sealed class Block
    {
        public string Type = "text";
        public string Id = string.Empty;
        public string Name = string.Empty;
        public readonly StringBuilder Text = new();
    }

    private readonly SortedDictionary<int, Block> _blocks = [];
    private string? _stop;

    public void Feed(JsonObject evt)
    {
        switch (evt["type"]?.GetValue<string>())
        {
            case "content_block_start":
                var start = evt["content_block"];
                _blocks[Index(evt)] = new Block
                {
                    Type = start?["type"]?.GetValue<string>() ?? "text",
                    Id = start?["id"]?.GetValue<string>() ?? string.Empty,
                    Name = start?["name"]?.GetValue<string>() ?? string.Empty,
                };
                break;
            case "content_block_delta":
                if (!_blocks.TryGetValue(Index(evt), out var block))
                {
                    _blocks[Index(evt)] = block = new Block();
                }

                var delta = evt["delta"];
                if (delta?["text"]?.GetValue<string>() is { Length: > 0 } text && block.Type == "text")
                {
                    block.Text.Append(text);
                    onText?.Invoke(text);
                }
                else if (delta?["partial_json"]?.GetValue<string>() is { } json)
                {
                    block.Text.Append(json);
                }

                break;
            case "message_delta":
                _stop = evt["delta"]?["stop_reason"]?.GetValue<string>() ?? _stop;
                break;
            case "error":
                throw new AiProviderException("Anthropic reported an error: " + (evt["error"]?["message"]?.GetValue<string>() ?? "unknown"));
        }
    }

    private static int Index(JsonObject evt) => evt["index"]?.GetValue<int>() ?? 0;

    public AiResponse Build()
    {
        var blocks = new List<AiBlock>();
        foreach (var block in _blocks.Values)
        {
            if (block.Type == "text")
            {
                if (block.Text.Length > 0)
                {
                    blocks.Add(new AiTextBlock(block.Text.ToString()));
                }
            }
            else if (block.Type == "tool_use")
            {
                blocks.Add(new AiToolUseBlock(block.Id, block.Name, ParseArguments(block.Text.ToString())));
            }
        }

        var stop = _stop switch
        {
            "end_turn" or "stop_sequence" => AiStopReason.EndTurn,
            "tool_use" => AiStopReason.ToolUse,
            "max_tokens" => AiStopReason.MaxTokens,
            _ => blocks.OfType<AiToolUseBlock>().Any() ? AiStopReason.ToolUse : AiStopReason.Other,
        };
        return new AiResponse(new AiMessage(AiRole.Assistant, blocks), stop);
    }

    internal static JsonObject ParseArguments(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonNode.Parse(json) as JsonObject ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}

/// <summary>Collects a streamed chat-completions answer (OpenAI and compatible services).</summary>
public sealed class OpenAiStreamAccumulator(Action<string>? onText = null)
{
    private sealed class Call
    {
        public string Id = string.Empty;
        public string Name = string.Empty;
        public readonly StringBuilder Arguments = new();
    }

    private readonly StringBuilder _text = new();
    private readonly SortedDictionary<int, Call> _calls = [];
    private string? _finish;

    public void Feed(JsonObject chunk)
    {
        if (chunk["error"]?["message"]?.GetValue<string>() is { } error)
        {
            throw new AiProviderException("The service reported an error: " + error);
        }

        var choice = chunk["choices"]?[0];
        if (choice is null)
        {
            return;
        }

        var delta = choice["delta"];
        if (delta?["content"] is JsonValue content && content.TryGetValue<string>(out var piece) && piece.Length > 0)
        {
            _text.Append(piece);
            onText?.Invoke(piece);
        }

        foreach (var call in delta?["tool_calls"] as JsonArray ?? [])
        {
            var index = call?["index"]?.GetValue<int>() ?? 0;
            if (!_calls.TryGetValue(index, out var parts))
            {
                _calls[index] = parts = new Call();
            }

            parts.Id = call?["id"]?.GetValue<string>() ?? parts.Id;
            parts.Name = call?["function"]?["name"]?.GetValue<string>() ?? parts.Name;
            if (call?["function"]?["arguments"]?.GetValue<string>() is { } arguments)
            {
                parts.Arguments.Append(arguments);
            }
        }

        _finish = choice["finish_reason"]?.GetValue<string>() ?? _finish;
    }

    public AiResponse Build()
    {
        var blocks = new List<AiBlock>();
        if (_text.Length > 0)
        {
            blocks.Add(new AiTextBlock(_text.ToString()));
        }

        foreach (var call in _calls.Values)
        {
            if (call.Name.Length == 0)
            {
                throw new AiProviderException("The service returned an incomplete tool call.");
            }

            blocks.Add(new AiToolUseBlock(
                call.Id.Length == 0 ? Guid.NewGuid().ToString("N") : call.Id,
                call.Name,
                AnthropicStreamAccumulator.ParseArguments(call.Arguments.ToString())));
        }

        var stop = _finish switch
        {
            "stop" => AiStopReason.EndTurn,
            "tool_calls" => AiStopReason.ToolUse,
            "length" => AiStopReason.MaxTokens,
            _ => blocks.OfType<AiToolUseBlock>().Any() ? AiStopReason.ToolUse : AiStopReason.Other,
        };
        return new AiResponse(new AiMessage(AiRole.Assistant, blocks), stop);
    }
}

/// <summary>Collects a streamed OpenAI Responses answer.</summary>
public sealed class OpenAiResponsesStreamAccumulator(Action<string>? onText = null)
{
    private readonly StringBuilder _text = new();
    private readonly List<AiToolUseBlock> _calls = [];
    private readonly Dictionary<string, (string CallId, string Name, StringBuilder Arguments)> _open = [];
    private bool _incomplete;

    public void Feed(JsonObject evt)
    {
        switch (evt["type"]?.GetValue<string>())
        {
            case "response.output_text.delta":
                if (evt["delta"]?.GetValue<string>() is { Length: > 0 } piece)
                {
                    _text.Append(piece);
                    onText?.Invoke(piece);
                }

                break;
            case "response.output_item.added":
                if (evt["item"] is { } added && added["type"]?.GetValue<string>() == "function_call")
                {
                    var itemId = added["id"]?.GetValue<string>() ?? string.Empty;
                    _open[itemId] = (added["call_id"]?.GetValue<string>() ?? itemId, added["name"]?.GetValue<string>() ?? string.Empty, new StringBuilder());
                }

                break;
            case "response.function_call_arguments.delta":
                if (_open.TryGetValue(evt["item_id"]?.GetValue<string>() ?? string.Empty, out var open))
                {
                    open.Arguments.Append(evt["delta"]?.GetValue<string>());
                }

                break;
            case "response.output_item.done":
                if (evt["item"] is { } done && done["type"]?.GetValue<string>() == "function_call")
                {
                    var itemId = done["id"]?.GetValue<string>() ?? string.Empty;
                    var arguments = done["arguments"]?.GetValue<string>();
                    if (arguments is null && _open.TryGetValue(itemId, out var known))
                    {
                        arguments = known.Arguments.ToString();
                    }

                    _calls.Add(new AiToolUseBlock(
                        done["call_id"]?.GetValue<string>() ?? itemId,
                        done["name"]?.GetValue<string>() ?? throw new AiProviderException("A tool call had no name."),
                        AnthropicStreamAccumulator.ParseArguments(arguments ?? string.Empty)));
                    _open.Remove(itemId);
                }

                break;
            case "response.incomplete":
                _incomplete = true;
                break;
            case "response.failed":
                throw new AiProviderException("OpenAI could not complete the response: " +
                    (evt["response"]?["error"]?["message"]?.GetValue<string>() ?? "no details"));
            case "error":
                throw new AiProviderException("OpenAI reported an error: " + (evt["message"]?.GetValue<string>() ?? "unknown"));
        }
    }

    public AiResponse Build()
    {
        var blocks = new List<AiBlock>();
        if (_text.Length > 0)
        {
            blocks.Add(new AiTextBlock(_text.ToString()));
        }

        blocks.AddRange(_calls);
        var stop = _calls.Count > 0 ? AiStopReason.ToolUse : _incomplete ? AiStopReason.MaxTokens : AiStopReason.EndTurn;
        return new AiResponse(new AiMessage(AiRole.Assistant, blocks), stop);
    }
}
