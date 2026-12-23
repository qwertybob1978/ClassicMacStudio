using System.Text.RegularExpressions;

namespace ClassicMacIde.Core.Feedback;

/// <summary>The machine facts to hide. Null members are read from the environment.</summary>
public sealed record ScrubOptions(string? UserProfile = null, string? UserName = null, string? MachineName = null)
{
    public static ScrubOptions FromEnvironment() => new(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.UserName, Environment.MachineName);
}

/// <summary>
/// Removes what must not leave the machine in a report: API keys and tokens, passwords in URLs, other mail addresses,
/// the user's profile folder, user name and computer name. The result is what the dialogs show, so the user sees exactly
/// what would be sent.
/// </summary>
public static partial class ReportScrubber
{
    public static string Scrub(string text, ScrubOptions? options = null)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text ?? string.Empty;
        }

        options ??= ScrubOptions.FromEnvironment();
        var result = text;
        if (!string.IsNullOrWhiteSpace(options.UserProfile) && options.UserProfile.Length > 3)
        {
            var profile = options.UserProfile.TrimEnd('\\', '/');
            result = ReplaceIgnoreCase(result, profile, "%USERPROFILE%");
            result = ReplaceIgnoreCase(result, profile.Replace('\\', '/'), "%USERPROFILE%");
        }

        if (!string.IsNullOrWhiteSpace(options.UserName) && options.UserName.Length > 2)
        {
            result = Regex.Replace(result, $@"(?<![A-Za-z0-9]){Regex.Escape(options.UserName)}(?![A-Za-z0-9])", "[user]", RegexOptions.IgnoreCase);
        }

        if (!string.IsNullOrWhiteSpace(options.MachineName) && options.MachineName.Length > 2)
        {
            result = Regex.Replace(result, $@"(?<![A-Za-z0-9]){Regex.Escape(options.MachineName)}(?![A-Za-z0-9])", "[machine]", RegexOptions.IgnoreCase);
        }

        result = UrlPassword().Replace(result, "$1[hidden]@");
        result = KeyPrefixed().Replace(result, "[secret]");
        result = Bearer().Replace(result, "$1[secret]");
        result = Assignment().Replace(result, "$1$2[secret]");
        result = EmailAddress().Replace(result, "[email]");
        result = LongToken().Replace(result, "[secret]");
        return result;
    }

    private static string ReplaceIgnoreCase(string text, string find, string replacement) =>
        text.Replace(find, replacement, StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"(://[^/\s:@]+:)[^/\s@]+@")]
    private static partial Regex UrlPassword();

    [GeneratedRegex(@"\b(?:sk-ant-|sk-|ghp_|gho_|github_pat_|xox[abp]-|AIza)[A-Za-z0-9_\-]{12,}")]
    private static partial Regex KeyPrefixed();

    [GeneratedRegex(@"(?i)(\bBearer\s+)[A-Za-z0-9._\-]{12,}")]
    private static partial Regex Bearer();

    [GeneratedRegex(@"(?i)\b((?:api[_-]?key|apikey|secret|token|password|passwd|pwd|authorization)\b""?\s*)([:=]\s*""?)[^\s""',;]{4,}")]
    private static partial Regex Assignment();

    [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}")]
    private static partial Regex EmailAddress();

    [GeneratedRegex(@"(?<![A-Za-z0-9])[A-Za-z0-9+/_\-]{40,}={0,2}(?![A-Za-z0-9])")]
    private static partial Regex LongToken();
}
