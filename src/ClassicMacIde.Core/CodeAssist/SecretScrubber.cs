using System.Text.RegularExpressions;

namespace ClassicMacIde.Core.CodeAssist;

/// <summary>
/// Removes things that look like secrets from text before it can be put into an AI request: API keys and tokens,
/// private key blocks, bearer headers, passwords in assignments, URLs with credentials, and the user's home folder name.
/// It is a safety net, not a guarantee: the context limits in Options decide what is sent in the first place.
/// </summary>
public static partial class SecretScrubber
{
    public const string Mask = "[REDACTED]";

    [GeneratedRegex(@"-----BEGIN [A-Z ]*PRIVATE KEY-----.*?(?:-----END [A-Z ]*PRIVATE KEY-----|$)", RegexOptions.Singleline)]
    private static partial Regex PrivateKey();

    [GeneratedRegex(@"\b(?:sk-[A-Za-z0-9_\-]{16,}|sk-ant-[A-Za-z0-9_\-]{16,}|gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}|AKIA[0-9A-Z]{16}|AIza[0-9A-Za-z_\-]{30,}|xox[abprs]-[A-Za-z0-9\-]{10,}|eyJ[A-Za-z0-9_\-]{10,}\.[A-Za-z0-9_\-]{10,}\.[A-Za-z0-9_\-]{5,})")]
    private static partial Regex KnownTokens();

    [GeneratedRegex(@"(?i)\b(bearer|basic)\s+[A-Za-z0-9\-\._~\+/]{12,}=*")]
    private static partial Regex AuthorizationHeader();

    [GeneratedRegex(@"(?i)(?<name>\b[A-Za-z0-9_\-\.]*(?:password|passwd|pwd|secret|api[_\-]?key|apikey|access[_\-]?key|auth[_\-]?token|token|credential)[A-Za-z0-9_\-\.]*\b""?\s*[:=]\s*)(?<q>[""'])(?<value>[^""'\r\n]{3,})\k<q>")]
    private static partial Regex QuotedAssignment();

    [GeneratedRegex(@"(?i)(?<name>\b[A-Za-z0-9_\-\.]*(?:password|passwd|secret|api[_\-]?key|apikey|auth[_\-]?token)[A-Za-z0-9_\-\.]*\s*[:=]\s*)(?<value>[^\s""';,]{6,})")]
    private static partial Regex BareAssignment();

    [GeneratedRegex(@"(?i)(?<name>#\s*define\s+[A-Za-z0-9_]*(?:password|passwd|secret|api_?key|token)[A-Za-z0-9_]*\s+)(?<value>""[^""\r\n]+""|\S+)")]
    private static partial Regex DefineSecret();

    [GeneratedRegex(@"(?<scheme>\b[a-z][a-z0-9+.\-]*://)[^/\s:@]+:[^/\s@]+@")]
    private static partial Regex UrlCredentials();

    [GeneratedRegex(@"\b[0-9a-fA-F]{40,}\b")]
    private static partial Regex LongHex();

    /// <summary>File names that are never read for AI context.</summary>
    public static bool IsSensitiveFile(string path)
    {
        var name = Path.GetFileName(path).ToLowerInvariant();
        return name is ".env" or "credentials.json" or "secrets.json" or "id_rsa" or "id_ed25519" or ".npmrc" or ".netrc" ||
               name.StartsWith(".env.", StringComparison.Ordinal) ||
               name.EndsWith(".pem", StringComparison.Ordinal) || name.EndsWith(".pfx", StringComparison.Ordinal) ||
               name.EndsWith(".key", StringComparison.Ordinal) || name.EndsWith(".p12", StringComparison.Ordinal);
    }

    /// <summary>Returns the text with secrets replaced by <see cref="Mask"/>.</summary>
    public static string Scrub(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var result = PrivateKey().Replace(text, Mask);
        result = UrlCredentials().Replace(result, m => m.Groups["scheme"].Value + Mask + "@");
        result = KnownTokens().Replace(result, Mask);
        result = AuthorizationHeader().Replace(result, m => m.Groups[1].Value + " " + Mask);
        result = DefineSecret().Replace(result, m => m.Groups["name"].Value + Mask);
        result = QuotedAssignment().Replace(result, m => m.Groups["name"].Value + m.Groups["q"].Value + Mask + m.Groups["q"].Value);
        result = BareAssignment().Replace(result, m => m.Groups["name"].Value + Mask);
        result = LongHex().Replace(result, Mask);

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (home.Length > 3)
        {
            result = result.Replace(home, "~", StringComparison.OrdinalIgnoreCase).Replace(home.Replace('\\', '/'), "~", StringComparison.OrdinalIgnoreCase);
        }

        return result;
    }
}
