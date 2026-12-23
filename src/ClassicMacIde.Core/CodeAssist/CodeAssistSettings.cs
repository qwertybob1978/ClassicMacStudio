namespace ClassicMacIde.Core.CodeAssist;

/// <summary>How much of the project the AI helpers may put into a request.</summary>
public enum AiContextLevel
{
    /// <summary>Only the selected code (or the current line). Nothing else leaves the machine.</summary>
    SelectionOnly,

    /// <summary>The selection and the code around it, up to the size limit.</summary>
    Surrounding,

    /// <summary>Surrounding code plus the signatures of project and library functions the code uses.</summary>
    SurroundingAndSymbols,
}

/// <summary>
/// The user's choices for code completion, IntelliCode and the AI code helpers (Tools &gt; Options &gt; Code assistance).
/// Everything that talks to a model is off or opt-in by default; no key is stored here.
/// </summary>
public sealed record CodeAssistSettings
{
    public const int MinContextCharacters = 500;
    public const int MaxContextCharacters = 30000;

    /// <summary>The completion list, signature help and quick info in the C editor.</summary>
    public bool CompletionEnabled { get; init; } = true;

    /// <summary>Open the completion list while typing (otherwise only Ctrl+Space opens it).</summary>
    public bool CompleteWhileTyping { get; init; } = true;

    /// <summary>Re-rank suggestions with local usage statistics.</summary>
    public bool IntelliCodeEnabled { get; init; } = true;

    /// <summary>Master switch of every AI code helper. When off, nothing is ever sent to a model from the editor.</summary>
    public bool AiEnabled { get; init; } = true;

    /// <summary>Ghost-text suggestions while typing. Off by default because it sends code to the model as you type.</summary>
    public bool AiInlineEnabled { get; init; }

    /// <summary>How much code a request may contain.</summary>
    public AiContextLevel AiContext { get; init; } = AiContextLevel.Surrounding;

    /// <summary>Upper limit of the code characters in one request (the selection counts first).</summary>
    public int AiMaxContextCharacters { get; init; } = 6000;

    /// <summary>Milliseconds of typing pause before an inline suggestion is requested.</summary>
    public int AiInlineDelayMilliseconds { get; init; } = 900;

    /// <summary>Clamps every value into its valid range.</summary>
    public CodeAssistSettings Normalized() => this with
    {
        AiMaxContextCharacters = Math.Clamp(AiMaxContextCharacters, MinContextCharacters, MaxContextCharacters),
        AiInlineDelayMilliseconds = Math.Clamp(AiInlineDelayMilliseconds, 300, 5000),
        AiContext = Enum.IsDefined(AiContext) ? AiContext : AiContextLevel.Surrounding,
    };
}
