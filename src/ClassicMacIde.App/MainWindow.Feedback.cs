using System.Windows;
using ClassicMacIde.Core.Feedback;

namespace ClassicMacIde.App;

/// <summary>Help &gt; Send feedback and the services the feedback and crash windows use.</summary>
public partial class MainWindow
{
    private FeedbackServices? _feedbackServices;

    /// <summary>Address (from the settings), system information and build output for reports. Also handed to the crash reporter.</summary>
    internal FeedbackServices FeedbackServicesForReports => _feedbackServices ??= CreateFeedbackServices();

    private FeedbackServices CreateFeedbackServices() => new()
    {
        Address = () => _settings.FeedbackEmail,
        SystemInfo = () => FeedbackInfo.Collect(
            ApplicationCommit,
            _projectFilePath is null ? null : _platform.DisplayName,
            _projectFilePath is null ? null : CurrentProjectKind.ToString()),
        LogText = () => Dispatcher.CheckAccess() ? BuildOutput.Text : Dispatcher.Invoke(() => BuildOutput.Text),
    };

    private void InstallCrashServices() => CrashReporter.Services = FeedbackServicesForReports;

    private void SendFeedback_Click(object sender, RoutedEventArgs e) =>
        new FeedbackWindow(FeedbackServicesForReports) { Owner = this }.ShowDialog();

    /// <summary>
    /// Startup self-check used by <c>--smoke-test</c>: the assistant pane builds with its pet and personality picker, a Markdown
    /// answer renders, the feedback window opens with a scrubbed preview, and the crash dialog builds a scrubbed report. The feedback
    /// address is empty by default, so mailing is disabled until one is set. Returns null on success.
    /// </summary>
    internal string? SelfTestAssistantAndFeedback()
    {
        if (_settings.FeedbackEmail.Length != 0)
        {
            return "The feedback address is not empty by default.";
        }

        var panel = EnsureAssistantPanel();
        if (!ReferenceEquals(AssistantTab.Content, panel) || panel.ConnectionText.Length == 0)
        {
            return "The assistant pane did not build.";
        }

        panel.Pet.SetActivity("coding");
        foreach (var state in CodifracticPet.States)
        {
            panel.Pet.SetActivity(state);
        }

        if (Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_ASSISTANT_SHOT") is { Length: > 0 } shot)
        {
            // A separate, larger window: the docked output pane is too short for a readable picture.
            var shotPanel = new AssistantPanel(CreateAssistantHost());
            shotPanel.PrepareSample();
            var shotWindow = new Window { Width = 820, Height = 620, Content = shotPanel, Owner = this, ShowInTaskbar = false, Title = "Assistant" };
            shotWindow.SetResourceReference(BackgroundProperty, "Theme.Window");
            shotWindow.Show();
            SmokeTest.Pump();
            SmokeTest.SaveScreenshot(shotWindow, shot);
            shotWindow.Close();
        }

        var view = new ChatMarkdownView();
        view.Complete("# Title\n\nSome **bold** and `code`.\n\n- one\n- two\n\n```c\nint x;\n```\n\n| a | b |\n|---|---|\n| 1 | 2 |");
        if (view.Document.Blocks.Count < 5)
        {
            return "The Markdown answer did not render.";
        }

        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var feedback = new FeedbackWindow(FeedbackServicesForReports) { Owner = this };
        feedback.Show();
        SmokeTest.Pump();
        feedback.Fill(FeedbackCategory.Bug, 4, "Smoke feedback in " + profile, "Needs api_key=abcdef123456 fixed.", attachSystem: true);
        var text = feedback.PreviewText;
        var feedbackProblem =
            !text.Contains("[Bug]") || !text.Contains("SYSTEM INFORMATION") ? "The feedback preview is incomplete."
            : text.Contains(profile, StringComparison.OrdinalIgnoreCase) || text.Contains("abcdef123456") ? "The feedback preview was not scrubbed."
            : feedback.MailEnabled ? "Mail is enabled without a feedback address."
            : null;
        feedback.Close();
        if (feedbackProblem is not null)
        {
            return feedbackProblem;
        }

        var services = new FeedbackServices
        {
            Address = () => "feedback@example.invalid",
            SystemInfo = FeedbackServicesForReports.SystemInfo,
            LogText = () => string.Empty,
        };
        var crash = new CrashWindow(new InvalidOperationException("Smoke crash at " + profile), "smoke test", fatal: false, services) { Owner = this };
        crash.Show();
        SmokeTest.Pump();
        var report = crash.ReportText;
        var crashProblem =
            !report.Contains("STACK TRACE") || !report.Contains("InvalidOperationException") ? "The crash report is incomplete."
            : report.Contains(profile, StringComparison.OrdinalIgnoreCase) ? "The crash report was not scrubbed."
            : !crash.MailEnabled ? "Mail stayed disabled although an address is set."
            : null;
        crash.Close();
        return crashProblem;
    }
}
