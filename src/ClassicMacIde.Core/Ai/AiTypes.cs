using System.Text.Json.Nodes;

namespace ClassicMacIde.Core.Ai;

public enum AiRole
{
    User,
    Assistant,
}

/// <summary>One block of a message: plain text, a tool request from the model, or a tool result.</summary>
public abstract record AiBlock;

public sealed record AiTextBlock(string Text) : AiBlock;

public sealed record AiToolUseBlock(string Id, string Name, JsonObject Input) : AiBlock;

public sealed record AiToolResultBlock(string ToolUseId, string Content, bool IsError) : AiBlock;

public sealed record AiMessage(AiRole Role, IReadOnlyList<AiBlock> Blocks)
{
    public static AiMessage User(string text) => new(AiRole.User, [new AiTextBlock(text)]);

    public string Text => string.Concat(Blocks.OfType<AiTextBlock>().Select(block => block.Text));
}

/// <summary>A tool the model may call. <see cref="Mutates"/> tools need user approval.</summary>
public sealed record AiToolDefinition(
    string Name,
    string Description,
    JsonObject InputSchema,
    Func<JsonObject, string> Run,
    bool Mutates);

public enum AiStopReason
{
    EndTurn,
    ToolUse,
    MaxTokens,
    Other,
}

public sealed record AiResponse(AiMessage Message, AiStopReason StopReason);

/// <summary>A model provider. Implementations translate to and from the provider's wire format.</summary>
public interface IAiProvider
{
    string Name { get; }

    Task<AiResponse> CompleteAsync(
        string systemPrompt,
        IReadOnlyList<AiMessage> messages,
        IReadOnlyList<AiToolDefinition> tools,
        CancellationToken cancellationToken);
}

/// <summary>Raised for provider failures (bad key, rate limit, malformed reply) with a user-readable message.</summary>
public sealed class AiProviderException(string message) : Exception(message);
