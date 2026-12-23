using ClassicMacIde.Core.Ai;

namespace ClassicMacIde.Core.CodeAssist;

/// <summary>The outcome of a code helper request.</summary>
public sealed record AiCodeResult(AiCodeRequest Request, string Reply, string? Code);

/// <summary>
/// Runs a code helper request through an assistant provider (the connection and key of the Assistant pane). It sends one
/// message without tools, so the model cannot touch the project; whatever it returns is only shown, and a change is applied
/// by the editor after the user accepts it.
/// </summary>
public static class AiCodeService
{
    /// <summary>Sends the request and returns the reply, with the extracted code for requests that replace code.</summary>
    public static async Task<AiCodeResult> RunAsync(IAiProvider provider, AiCodeRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(provider);
        var response = await provider.CompleteAsync(
            request.SystemPrompt, [AiMessage.User(request.UserPrompt)], [], cancellationToken).ConfigureAwait(false);
        var reply = response.Message.Text;
        return new AiCodeResult(request, reply, request.ReplacesCode ? AiCodePrompts.ExtractCode(reply) : null);
    }
}
