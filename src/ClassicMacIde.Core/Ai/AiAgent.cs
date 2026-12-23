using System.Text.Json.Nodes;

namespace ClassicMacIde.Core.Ai;

/// <summary>What the agent reports while it works, so the UI can show progress.</summary>
public enum AiAgentEventKind
{
    AssistantText,
    ToolRequested,
    ToolApproved,
    ToolDenied,
    ToolResult,
}

public sealed record AiAgentEvent(AiAgentEventKind Kind, string Text);

/// <summary>
/// Runs a conversation with tool calling: sends the history, executes the tools the model
/// asks for (mutating tools only after approval), feeds the results back, and repeats until
/// the model finishes. The loop is bounded, and the history is kept so the chat can continue.
/// </summary>
public sealed class AiAgent
{
    public const int DefaultMaxSteps = 12;

    private readonly IAiProvider _provider;
    private readonly IReadOnlyDictionary<string, AiToolDefinition> _tools;
    private readonly List<AiMessage> _history = [];

    public AiAgent(IAiProvider provider, IEnumerable<AiToolDefinition> tools, string systemPrompt)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _tools = tools.ToDictionary(tool => tool.Name, StringComparer.Ordinal);
        SystemPrompt = systemPrompt;
    }

    public string SystemPrompt { get; }

    public IReadOnlyList<AiMessage> History => _history;

    public void Reset() => _history.Clear();

    /// <summary>
    /// Sends a user message and returns the model's final text. <paramref name="approve"/> is asked
    /// before each mutating tool runs (tool name and arguments); null denies every mutation.
    /// <paramref name="onTextDelta"/> receives answer text as it streams in (providers that cannot stream ignore it).
    /// </summary>
    public async Task<string> SendAsync(
        string userText,
        Func<string, JsonObject, Task<bool>>? approve,
        Action<AiAgentEvent>? report,
        CancellationToken cancellationToken,
        int maxSteps = DefaultMaxSteps,
        Action<string>? onTextDelta = null)
    {
        _history.Add(AiMessage.User(userText));
        var finalText = string.Empty;
        for (var step = 0; step < maxSteps; step++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var response = onTextDelta is not null && _provider is IStreamingAiProvider streaming
                ? await streaming
                    .CompleteStreamingAsync(SystemPrompt, _history, [.. _tools.Values], onTextDelta, cancellationToken)
                    .ConfigureAwait(false)
                : await _provider
                    .CompleteAsync(SystemPrompt, _history, [.. _tools.Values], cancellationToken)
                    .ConfigureAwait(false);
            _history.Add(response.Message);
            if (response.Message.Text.Length > 0)
            {
                finalText = response.Message.Text;
                report?.Invoke(new AiAgentEvent(AiAgentEventKind.AssistantText, finalText));
            }

            var calls = response.Message.Blocks.OfType<AiToolUseBlock>().ToArray();
            if (calls.Length == 0)
            {
                return response.StopReason == AiStopReason.MaxTokens
                    ? finalText + "\n\n(The reply was cut off: the model reached its length limit.)"
                    : finalText;
            }

            var results = new List<AiBlock>();
            foreach (var call in calls)
            {
                results.Add(await RunToolAsync(call, approve, report).ConfigureAwait(false));
            }

            _history.Add(new AiMessage(AiRole.User, results));
        }

        return finalText + $"\n\n(Stopped after {maxSteps} steps without a final answer.)";
    }

    private async Task<AiToolResultBlock> RunToolAsync(
        AiToolUseBlock call, Func<string, JsonObject, Task<bool>>? approve, Action<AiAgentEvent>? report)
    {
        report?.Invoke(new AiAgentEvent(AiAgentEventKind.ToolRequested, $"{call.Name} {call.Input.ToJsonString()}"));
        if (!_tools.TryGetValue(call.Name, out var tool))
        {
            return new AiToolResultBlock(call.Id, $"Unknown tool '{call.Name}'.", true);
        }

        if (tool.Mutates)
        {
            var allowed = approve is not null && await approve(call.Name, call.Input).ConfigureAwait(false);
            if (!allowed)
            {
                report?.Invoke(new AiAgentEvent(AiAgentEventKind.ToolDenied, call.Name));
                return new AiToolResultBlock(call.Id, "The user did not approve this change. Nothing was modified.", true);
            }

            report?.Invoke(new AiAgentEvent(AiAgentEventKind.ToolApproved, call.Name));
        }

        try
        {
            var output = tool.Run(call.Input);
            report?.Invoke(new AiAgentEvent(AiAgentEventKind.ToolResult, output));
            return new AiToolResultBlock(call.Id, output, false);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            report?.Invoke(new AiAgentEvent(AiAgentEventKind.ToolResult, "Error: " + error.Message));
            return new AiToolResultBlock(call.Id, error.Message, true);
        }
    }
}
