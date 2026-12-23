using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ClassicMacIde.Core.Feedback;

namespace ClassicMacIde.App;

/// <summary>
/// Unhandled-exception handling. Errors on the UI thread, on other threads and in tasks nobody awaited open a crash dialog with
/// a scrubbed report that the user can read, edit and then copy, save or mail (when a feedback address is configured). Nothing is
/// ever sent automatically. An error on the UI thread leaves the IDE running; an error that ends the process shows the dialog first.
/// </summary>
internal static class CrashReporter
{
    private const int MaxDialogsPerSession = 3;

    private static readonly HashSet<string> Shown = new(StringComparer.Ordinal);
    private static int _count;
    private static int _busy;

    /// <summary>Set by the main window: address, system information and build output for reports.</summary>
    internal static FeedbackServices? Services { get; set; }

    internal static void Install(Application application)
    {
        application.DispatcherUnhandledException += (_, e) =>
        {
            e.Handled = true;
            Report(e.Exception, "Dispatcher (UI thread)", fatal: false);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception exception)
            {
                Report(exception, "AppDomain (background thread)", fatal: e.IsTerminating);
            }
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            e.SetObserved();
            Report(e.Exception, "TaskScheduler (a faulted task nobody awaited)", fatal: false);
        };
    }

    /// <summary>Shows the crash dialog for an exception (once per distinct error, at most a few per session). Never throws.</summary>
    internal static void Report(Exception exception, string source, bool fatal)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1)
        {
            return;
        }

        try
        {
            lock (Shown)
            {
                if (!Shown.Add(FeedbackReportBuilder.CrashKey(exception)) || ++_count > MaxDialogsPerSession)
                {
                    return;
                }
            }

            var application = Application.Current;
            if (application is null || application.Dispatcher.HasShutdownStarted)
            {
                return;
            }

            if (application.Dispatcher.CheckAccess())
            {
                Show(application, exception, source, fatal);
            }
            else
            {
                application.Dispatcher.Invoke(() => Show(application, exception, source, fatal));
            }
        }
        catch (Exception)
        {
            // An error while reporting an error must not take the IDE down.
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    private static void Show(Application application, Exception exception, string source, bool fatal)
    {
        var window = new CrashWindow(exception, source, fatal, Services ?? Fallback())
        {
            Owner = application.MainWindow is { IsVisible: true } main ? main : null,
        };
        window.ShowDialog();
    }

    private static FeedbackServices Fallback() => new()
    {
        Address = () => string.Empty,
        SystemInfo = () => FeedbackInfo.Collect(MainWindow.ApplicationCommit, null, null),
        LogText = () => string.Empty,
    };
}

/// <summary>Collects the system information a report may carry. No project paths, no file contents.</summary>
internal static class FeedbackInfo
{
    public static FeedbackSystemInfo Collect(string version, string? platform, string? projectKind) => new(
        version,
        System.Runtime.InteropServices.RuntimeInformation.OSDescription,
        $"{System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription} ({System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture})",
        platform,
        projectKind);
}

/// <summary>
/// The crash dialog: what happened, a note box for what the user was doing, and the scrubbed report in an editable box so the user
/// sees exactly what would be sent. Buttons: open in the mail program (only when a feedback address is configured), copy, save, continue.
/// </summary>
internal sealed class CrashWindow : Window
{
    private readonly Exception _exception;
    private readonly string _source;
    private readonly bool _fatal;
    private readonly FeedbackServices _services;
    private readonly TextBox _note = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 48, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly TextBox _report = new() { AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap, MinHeight = 200, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 12 };
    private readonly TextBlock _addressNote = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    private readonly Button _mail = new() { Content = "Send feedback by mail", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0) };

    public CrashWindow(Exception exception, string source, bool fatal, FeedbackServices services)
    {
        _exception = exception;
        _source = source;
        _fatal = fatal;
        _services = services;
        Title = "ClassicStudio hit an error";
        Width = 700;
        Height = 700;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = true;
        SetResourceReference(BackgroundProperty, "Theme.Window");
        SetResourceReference(ForegroundProperty, "Theme.WindowText");

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock
        {
            Text = fatal
                ? "ClassicStudio hit an error it cannot recover from and will close when you close this window."
                : "ClassicStudio hit an unexpected error. You can keep working, but save your project now.",
            TextWrapping = TextWrapping.Wrap,
            FontWeight = FontWeights.SemiBold,
        });
        panel.Children.Add(new TextBlock
        {
            Text = exception.GetType().Name + ": " + ReportScrubber.Scrub(exception.Message),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 0),
        });
        panel.Children.Add(new TextBlock { Text = "What were you doing? (optional, goes into the report)", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 2) });
        panel.Children.Add(_note);
        panel.Children.Add(new TextBlock { Text = "Report: exactly what would be sent. Keys, your user name and your profile folder are removed. You can edit it.", FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 2) });
        panel.Children.Add(_report);
        panel.Children.Add(_addressNote);

        var copy = new Button { Content = "Copy report", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0) };
        var save = new Button { Content = "Save to file...", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0) };
        var close = new Button { Content = fatal ? "Close ClassicStudio" : "Continue", Padding = new Thickness(14, 4, 14, 4), IsCancel = true };
        copy.Click += (_, _) => { ReportActions.Copy(Message().ToText()); _status.Text = "The report was copied to the clipboard."; };
        save.Click += (_, _) =>
        {
            var path = ReportActions.Save(this, Message().ToText());
            _status.Text = path is null ? "Not saved." : "Saved to " + path;
        };
        _mail.Click += (_, _) =>
        {
            var message = Message();
            _status.Text = ReportActions.OpenMail(_services.Address(), message.Subject, message.Body) ?? FeedbackMail.Explain(_services.Address());
        };
        close.Click += (_, _) => Close();
        panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0), Children = { _mail, copy, save, close } });
        panel.Children.Add(_status);
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = panel };

        var address = _services.Address();
        _mail.IsEnabled = FeedbackMail.IsValidAddress(address);
        _addressNote.Text = FeedbackMail.Explain(address);
        _note.TextChanged += (_, _) => RebuildReport();
        RebuildReport();
        Closed += (_, _) =>
        {
            if (_fatal)
            {
                Application.Current?.Shutdown(1);
            }
        };
    }

    internal string ReportText => _report.Text;

    internal bool MailEnabled => _mail.IsEnabled;

    /// <summary>The report as shown (and possibly edited) in the box.</summary>
    public FeedbackMessage Message()
    {
        var text = _report.Text.ReplaceLineEndings("\n");
        const string Prefix = "Subject: ";
        var split = text.IndexOf("\n\n", StringComparison.Ordinal);
        return text.StartsWith(Prefix, StringComparison.Ordinal) && split > 0
            ? new FeedbackMessage(text[Prefix.Length..split].Trim(), text[(split + 2)..].Replace("\n", Environment.NewLine))
            : new FeedbackMessage("ClassicStudio crash", text);
    }

    private void RebuildReport() =>
        _report.Text = FeedbackReportBuilder.CreateCrash(_exception, _source, _fatal, _services.SystemInfo(), _note.Text).ToText();
}
