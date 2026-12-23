using System.Security.Cryptography;
using System.Text;

namespace ClassicMacIde.Core.Ai;

/// <summary>One kind of connection the assistant can use.</summary>
public sealed record AiProviderChoice(string Id, string Label, string DefaultModel, string DefaultBaseUrl, bool AlwaysNeedsKey, string Hint);

/// <summary>
/// The connection kinds of the assistant: Claude (Anthropic Messages API), OpenAI (Responses API, for the Codex and GPT
/// models) and any OpenAI-compatible service (chat completions: OpenAI itself, Ollama, LM Studio, LiteLLM, OpenRouter).
/// Keys live in the Windows credential store under a target that depends on the provider and, for the open protocols, the
/// endpoint; they are never part of the settings file.
/// </summary>
public static class AiProviderCatalog
{
    public const string Anthropic = "anthropic";
    public const string OpenAiResponses = "openai-responses";
    public const string OpenAiCompatible = "openai";

    public const string DefaultCompatibleBaseUrl = "https://api.openai.com/v1";
    public const string DefaultLocalBaseUrl = "http://127.0.0.1:11434/v1";

    public static readonly IReadOnlyList<AiProviderChoice> All =
    [
        new(Anthropic, "Claude", "claude-sonnet-5-5", "https://api.anthropic.com", true,
            "Anthropic Messages API. Needs an API key."),
        new(OpenAiResponses, "OpenAI (Codex)", "gpt-5.5", "https://api.openai.com/v1", true,
            "OpenAI Responses API for the Codex and GPT models. Needs an API key."),
        new(OpenAiCompatible, "OpenAI-compatible", string.Empty, DefaultCompatibleBaseUrl, false,
            "Any chat-completions service: OpenAI, OpenRouter, or a local server such as Ollama or LM Studio (no key needed on this machine)."),
    ];

    public static AiProviderChoice Get(string? id) =>
        All.FirstOrDefault(choice => string.Equals(choice.Id, id, StringComparison.OrdinalIgnoreCase)) ?? All[0];

    /// <summary>The provider id of a stored setting, falling back to Claude for anything unknown.</summary>
    public static string Normalize(string? id) => Get(id).Id;

    /// <summary>
    /// True for an address the assistant may talk to: HTTPS anywhere, or plain HTTP to this machine or the user's own
    /// network, without credentials, query or fragment in the URL.
    /// </summary>
    public static bool TryValidateEndpoint(string? value, out Uri? endpoint, out string? problem)
    {
        endpoint = null;
        problem = null;
        if (!Uri.TryCreate((value ?? string.Empty).Trim().TrimEnd('/'), UriKind.Absolute, out var parsed))
        {
            problem = "Enter the API base URL, for example https://api.openai.com/v1 or http://127.0.0.1:11434/v1.";
            return false;
        }

        var secure = parsed.Scheme == Uri.UriSchemeHttps;
        var ownNetwork = parsed.Scheme == Uri.UriSchemeHttp && IsOwnNetwork(parsed);
        if (!secure && !ownNetwork)
        {
            problem = "Use an HTTPS address, or an HTTP address of this machine or your own network.";
            return false;
        }

        if (parsed.UserInfo.Length != 0 || parsed.Query.Length != 0 || parsed.Fragment.Length != 0)
        {
            problem = "The base URL must not contain credentials, a query or a fragment.";
            return false;
        }

        endpoint = parsed;
        return true;
    }

    /// <summary>True for loopback, private IPv4 ranges, .local names and single-label host names.</summary>
    public static bool IsOwnNetwork(Uri endpoint)
    {
        if (endpoint.IsLoopback)
        {
            return true;
        }

        if (endpoint.HostNameType == UriHostNameType.IPv4 && System.Net.IPAddress.TryParse(endpoint.Host, out var address))
        {
            var b = address.GetAddressBytes();
            return b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168);
        }

        return endpoint.HostNameType == UriHostNameType.Dns &&
               (!endpoint.Host.Contains('.') || endpoint.Host.EndsWith(".local", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Whether a request needs a stored key: always for the hosted kinds, and for a compatible endpoint that is not on this machine's own network.</summary>
    public static bool NeedsKey(string providerId, string? baseUrl)
    {
        var choice = Get(providerId);
        if (choice.AlwaysNeedsKey)
        {
            return true;
        }

        return !TryValidateEndpoint(string.IsNullOrWhiteSpace(baseUrl) ? choice.DefaultBaseUrl : baseUrl, out var endpoint, out _)
               || !IsOwnNetwork(endpoint!);
    }

    /// <summary>The credential-store target of the key for a connection. The open protocols get one key per endpoint.</summary>
    public static string CredentialTarget(string providerId, string? baseUrl)
    {
        var choice = Get(providerId);
        if (choice.Id == Anthropic)
        {
            return "ClassicStudio/ai-key";
        }

        var endpoint = (string.IsNullOrWhiteSpace(baseUrl) ? choice.DefaultBaseUrl : baseUrl).Trim().TrimEnd('/').ToLowerInvariant();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint)))[..16];
        return $"ClassicStudio/ai/{choice.Id}/{hash}";
    }

    /// <summary>The base URL to use for a provider: the stored one, else the provider's default.</summary>
    public static string EffectiveBaseUrl(string providerId, string? baseUrl) =>
        string.IsNullOrWhiteSpace(baseUrl) ? Get(providerId).DefaultBaseUrl : baseUrl.Trim();

    /// <summary>Builds the provider for a connection, or reports why it cannot be built (no model, bad address, no key).</summary>
    public static IAiProvider? Create(
        HttpClient http, string providerId, string? model, string? baseUrl, string? key, out string? problem)
    {
        problem = null;
        var choice = Get(providerId);
        var trimmedModel = (model ?? string.Empty).Trim();
        var hasKey = !string.IsNullOrWhiteSpace(key);
        if (choice.Id == Anthropic)
        {
            if (!hasKey)
            {
                problem = "No API key yet. Use Settings... in the Assistant pane to store your Anthropic key.";
                return null;
            }

            return new AnthropicProvider(http, key!, trimmedModel.Length == 0 ? choice.DefaultModel : trimmedModel);
        }

        var address = EffectiveBaseUrl(choice.Id, baseUrl);
        if (!TryValidateEndpoint(address, out var endpoint, out problem))
        {
            return null;
        }

        if (choice.Id == OpenAiResponses)
        {
            if (!hasKey && !IsOwnNetwork(endpoint!))
            {
                problem = "No API key yet. Use Settings... in the Assistant pane to store your OpenAI key.";
                return null;
            }

            return new OpenAiResponsesProvider(http, hasKey ? key : null, trimmedModel.Length == 0 ? choice.DefaultModel : trimmedModel, address);
        }

        if (trimmedModel.Length == 0)
        {
            problem = "Choose a model first (Settings...); the OpenAI-compatible connection needs one.";
            return null;
        }

        if (!hasKey && !IsOwnNetwork(endpoint!))
        {
            problem = "No API key yet. Use Settings... in the Assistant pane; only servers on this machine or your own network work without one.";
            return null;
        }

        return new OpenAiProvider(http, hasKey ? key : null, trimmedModel, address);
    }
}
