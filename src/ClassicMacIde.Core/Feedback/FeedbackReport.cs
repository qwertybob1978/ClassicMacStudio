using System.Text;
using System.Text.RegularExpressions;

namespace ClassicMacIde.Core.Feedback;

/// <summary>What a feedback message is about.</summary>
public enum FeedbackCategory
{
    Tip,
    Suggestion,
    Rfc,
    Bug,
    Question,
}

/// <summary>Facts about the IDE the user may attach to a report. Built by the app; no project paths, no file contents.</summary>
public sealed record FeedbackSystemInfo(string Version, string OperatingSystem, string Runtime, string? Platform, string? ProjectKind)
{
    public string ToText()
    {
        var text = new StringBuilder();
        text.AppendLine($"ClassicStudio: {Version}");
        text.AppendLine($"Operating system: {OperatingSystem}");
        text.AppendLine($"Runtime: {Runtime}");
        if (!string.IsNullOrWhiteSpace(Platform))
        {
            text.AppendLine($"Project platform: {Platform}");
        }

        if (!string.IsNullOrWhiteSpace(ProjectKind))
        {
            text.AppendLine($"Project kind: {ProjectKind}");
        }

        return text.ToString().TrimEnd();
    }
}

/// <summary>A finished report: a subject line and a body, both already scrubbed, ready to show, copy, save or mail.</summary>
public sealed record FeedbackMessage(string Subject, string Body)
{
    public string ToText() => "Subject: " + Subject + Environment.NewLine + Environment.NewLine + Body;
}

/// <summary>What the user chose to send in a feedback form.</summary>
public sealed record FeedbackDraft(
    FeedbackCategory Category,
    int Urgency,
    string Title,
    string Description,
    string Author,
    FeedbackSystemInfo? SystemInfo,
    string? LogExcerpt);

/// <summary>Builds the feedback and crash reports. Everything that goes into a report passes <see cref="ReportScrubber"/>.</summary>
public static class FeedbackReportBuilder
{
    public const int MaxLogLines = 60;

    public static string CategoryName(FeedbackCategory category) => category switch
    {
        FeedbackCategory.Tip => "Tip",
        FeedbackCategory.Suggestion => "Suggestion",
        FeedbackCategory.Rfc => "RFC",
        FeedbackCategory.Bug => "Bug",
        _ => "Question",
    };

    public static string UrgencyName(int urgency) => Math.Clamp(urgency, 1, 5) switch
    {
        1 => "Low: whenever there is time",
        2 => "Minor",
        3 => "Normal",
        4 => "High: hinders my work",
        _ => "Urgent: blocks my work",
    };

    public static FeedbackMessage CreateFeedback(FeedbackDraft draft, ScrubOptions? scrub = null)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var urgency = Math.Clamp(draft.Urgency, 1, 5);
        var title = ReportScrubber.Scrub(OneLine(draft.Title), scrub);
        if (title.Length == 0)
        {
            title = "(no title)";
        }

        var body = new StringBuilder();
        body.AppendLine($"Category: {CategoryName(draft.Category)}");
        body.AppendLine($"Urgency: {urgency}/5 ({UrgencyName(urgency)})");
        if (!string.IsNullOrWhiteSpace(draft.Author))
        {
            body.AppendLine($"From: {ReportScrubber.Scrub(OneLine(draft.Author), scrub)}");
        }

        body.AppendLine();
        body.AppendLine("Description:");
        body.AppendLine(ReportScrubber.Scrub(draft.Description.Trim(), scrub));
        if (draft.SystemInfo is { } info)
        {
            body.AppendLine();
            body.AppendLine("=== SYSTEM INFORMATION (attached with the user's consent) ===");
            body.AppendLine(ReportScrubber.Scrub(info.ToText(), scrub));
        }

        if (!string.IsNullOrWhiteSpace(draft.LogExcerpt))
        {
            body.AppendLine();
            body.AppendLine("=== BUILD / OUTPUT EXCERPT (attached with the user's consent) ===");
            body.AppendLine(ReportScrubber.Scrub(LastLines(draft.LogExcerpt, MaxLogLines), scrub));
        }

        return new FeedbackMessage(
            $"ClassicStudio feedback: [{CategoryName(draft.Category)}] {new string('*', urgency)} {title}",
            body.ToString().TrimEnd());
    }

    /// <summary>A crash report: the exception, its trace and the system information, scrubbed. <paramref name="userNote"/> is what the user typed in the crash dialog.</summary>
    public static FeedbackMessage CreateCrash(
        Exception exception, string source, bool fatal, FeedbackSystemInfo? info, string? userNote = null, ScrubOptions? scrub = null)
    {
        ArgumentNullException.ThrowIfNull(exception);
        var top = TopFrame(exception);
        var body = new StringBuilder();
        body.AppendLine("Category: Bug (crash)");
        body.AppendLine($"Fatal: {(fatal ? "yes, the IDE closes" : "no, the IDE kept running")}");
        body.AppendLine($"Caught by: {source}");
        body.AppendLine($"Exception: {exception.GetType().FullName}");
        body.AppendLine($"Message: {ReportScrubber.Scrub(OneLine(exception.Message), scrub)}");
        if (!string.IsNullOrWhiteSpace(userNote))
        {
            body.AppendLine();
            body.AppendLine("What the user was doing:");
            body.AppendLine(ReportScrubber.Scrub(userNote.Trim(), scrub));
        }

        if (info is not null)
        {
            body.AppendLine();
            body.AppendLine("=== SYSTEM INFORMATION ===");
            body.AppendLine(ReportScrubber.Scrub(info.ToText(), scrub));
        }

        body.AppendLine();
        body.AppendLine("=== STACK TRACE ===");
        body.AppendLine(ReportScrubber.Scrub(exception.ToString(), scrub));
        var subject = $"ClassicStudio crash: {exception.GetType().Name}" + (top.Length > 0 ? " in " + top : string.Empty);
        return new FeedbackMessage(ReportScrubber.Scrub(subject, scrub), body.ToString().TrimEnd());
    }

    /// <summary>A stable text for "have we reported this already": exception type and top frame.</summary>
    public static string CrashKey(Exception exception) => exception.GetType().FullName + "@" + TopFrame(exception);

    private static string TopFrame(Exception exception)
    {
        var frame = new System.Diagnostics.StackTrace(exception, false).GetFrames().FirstOrDefault()?.GetMethod();
        return frame is null ? string.Empty : $"{frame.DeclaringType?.Name}.{frame.Name}";
    }

    private static string OneLine(string text) => Regex.Replace(text ?? string.Empty, @"\s+", " ").Trim();

    private static string LastLines(string text, int count)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        return lines.Length <= count ? text : "[...]\n" + string.Join('\n', lines[^count..]);
    }
}

/// <summary>How a report is handed on: a <c>mailto:</c> link to the address in the settings. Nothing is sent by the IDE itself.</summary>
public static class FeedbackMail
{
    /// <summary>Longest mailto: link the shell reliably opens.</summary>
    public const int MaxLinkLength = 1900;

    /// <summary>True for a plausible single mail address (not a list, no display name).</summary>
    public static bool IsValidAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return false;
        }

        return Regex.IsMatch(address.Trim(), @"^[^@\s,;<>""]+@[^@\s,;<>""]+\.[^@\s,;<>""]+$");
    }

    /// <summary>
    /// The mailto: link for a message, or null when no valid address is configured. A long body is cut at a line end and
    /// marked; <paramref name="shortened"/> tells the caller to put the full text on the clipboard as well.
    /// </summary>
    public static string? MailtoUri(string? address, FeedbackMessage message, out bool shortened)
    {
        shortened = false;
        if (!IsValidAddress(address))
        {
            return null;
        }

        var prefix = "mailto:" + Uri.EscapeDataString(address!.Trim()) + "?subject=" + Uri.EscapeDataString(message.Subject) + "&body=";
        const string Marker = "\n\n[Report shortened: the full text is on the clipboard; paste it here.]";
        var body = message.Body;
        if (prefix.Length + Uri.EscapeDataString(body).Length > MaxLinkLength)
        {
            shortened = true;
            var room = MaxLinkLength - prefix.Length - Uri.EscapeDataString(Marker).Length;
            var cut = body;
            while (cut.Length > 0 && Uri.EscapeDataString(cut).Length > room)
            {
                cut = cut[..(int)(cut.Length * 0.9)];
            }

            var lastBreak = cut.LastIndexOf('\n');
            if (lastBreak > cut.Length / 2)
            {
                cut = cut[..lastBreak];
            }

            body = cut + Marker;
        }

        return prefix + Uri.EscapeDataString(body);
    }

    /// <summary>The sentence for a form or dialog that tells the user where a report can go.</summary>
    public static string Explain(string? address) => IsValidAddress(address)
        ? $"The report can be mailed to {address!.Trim()} through your mail program; you press Send there."
        : "No feedback address is configured (Tools > Options > Feedback address), so nothing can be mailed from here. " +
          "Copy the report or save it to a file and send it yourself.";
}
