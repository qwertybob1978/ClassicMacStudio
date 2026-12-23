using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Microsoft.Win32;
using ClassicMacIde.Core.Feedback;

namespace ClassicMacIde.App;

/// <summary>What the feedback and crash windows need from the application.</summary>
internal sealed class FeedbackServices
{
    /// <summary>The configured feedback address; empty when none is set.</summary>
    public required Func<string> Address { get; init; }
    public required Func<FeedbackSystemInfo> SystemInfo { get; init; }
    /// <summary>The recent build output, or empty.</summary>
    public required Func<string> LogText { get; init; }
}

/// <summary>Shared hand-over of a finished report: copy it, save it to a file, or open the user's mail program. Nothing is sent by the IDE.</summary>
internal static class ReportActions
{
    public static void Copy(string text)
    {
        try
        {
            Clipboard.SetText(text);
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            // The clipboard is held by another program; the user can use Save instead.
        }
    }

    /// <summary>Asks for a file and writes the report there; returns the path or null when cancelled.</summary>
    public static string? Save(Window owner, string text)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Save report",
            FileName = $"ClassicStudio-report-{DateTime.Now:yyyyMMdd-HHmmss}.txt",
            Filter = "Text file (*.txt)|*.txt",
            AddExtension = true,
        };
        if (dialog.ShowDialog(owner) != true)
        {
            return null;
        }

        File.WriteAllText(dialog.FileName, text);
        return dialog.FileName;
    }

    /// <summary>
    /// Opens a mail in the default mail program addressed to the configured address, with the (edited) report. The user presses Send
    /// there. Returns an explanation for the status line, or null when no address is configured.
    /// </summary>
    public static string? OpenMail(string address, string subject, string body)
    {
        var uri = FeedbackMail.MailtoUri(address, new FeedbackMessage(subject, body), out var shortened);
        if (uri is null)
        {
            return null;
        }

        if (shortened)
        {
            Copy(subject + Environment.NewLine + Environment.NewLine + body);
        }

        try
        {
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Copy(subject + Environment.NewLine + Environment.NewLine + body);
            return "No mail program could be opened (" + error.Message + "). The report was copied to the clipboard.";
        }

        return shortened
            ? "Your mail program opened with a shortened report; the full report is on the clipboard, paste it into the mail before sending."
            : "Your mail program opened with the report; press Send there to send it.";
    }
}

/// <summary>
/// Help &gt; Send feedback: category, urgency, title and description, with optional attachments (system information, recent build
/// output) that are only added when ticked. The preview shows exactly the text that would be sent, scrubbed of keys, user name and
/// profile folder, and can be edited. The window never sends anything: it opens the user's mail program (when a feedback address
/// is configured), copies the report, or saves it to a file.
/// </summary>
internal sealed class FeedbackWindow : Window
{
    private readonly FeedbackServices _services;
    private readonly ComboBox _category = new() { ItemsSource = Enum.GetValues<FeedbackCategory>() };
    private readonly ToggleButton[] _stars = new ToggleButton[5];
    private readonly TextBlock _urgencyText = new() { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBox _title = new();
    private readonly TextBox _description = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 90, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly TextBox _author = new();
    private readonly CheckBox _attachSystem = new() { Content = "Attach system information (version, Windows, runtime, project platform)" };
    private readonly CheckBox _attachLog = new() { Content = "Attach the last lines of the build output" };
    private readonly TextBox _preview = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 150, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 12 };
    private readonly TextBlock _addressNote = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    private readonly Button _mail = new() { Content = "Open in mail program", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0) };
    private int _urgency = 3;
    private bool _previewEdited;
    private bool _refreshing;

    public FeedbackWindow(FeedbackServices services)
    {
        _services = services;
        Title = "Send feedback";
        Width = 640;
        Height = 780;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        SetResourceReference(BackgroundProperty, "Theme.Window");
        SetResourceReference(ForegroundProperty, "Theme.WindowText");

        _category.SelectedItem = FeedbackCategory.Suggestion;
        var starRow = new StackPanel { Orientation = Orientation.Horizontal };
        for (var i = 0; i < _stars.Length; i++)
        {
            var value = i + 1;
            _stars[i] = new ToggleButton { Content = "\u2605", Width = 30, FontSize = 16, ToolTip = FeedbackReportBuilder.UrgencyName(value) };
            _stars[i].Click += (_, _) => { SetUrgency(value); Refresh(); };
            starRow.Children.Add(_stars[i]);
        }

        starRow.Children.Add(_urgencyText);

        var form = new StackPanel { Margin = new Thickness(16) };
        Caption(form, "Category");
        form.Children.Add(_category);
        Caption(form, "Urgency");
        form.Children.Add(starRow);
        Caption(form, "Title");
        form.Children.Add(_title);
        Caption(form, "Description");
        form.Children.Add(_description);
        Caption(form, "Your name (optional)");
        form.Children.Add(_author);
        form.Children.Add(new TextBlock { Text = "Attachments (only added when ticked)", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 2) });
        form.Children.Add(_attachSystem);
        form.Children.Add(_attachLog);
        Caption(form, "Preview: exactly what would be sent (you can edit it)");
        form.Children.Add(_preview);
        form.Children.Add(_addressNote);

        var copy = new Button { Content = "Copy report", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0) };
        var save = new Button { Content = "Save to file...", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0) };
        var close = new Button { Content = "Close", Padding = new Thickness(14, 4, 14, 4), IsCancel = true };
        copy.Click += (_, _) => { ReportActions.Copy(PreviewMessage().ToText()); _status.Text = "The report was copied to the clipboard."; };
        save.Click += (_, _) =>
        {
            var path = ReportActions.Save(this, PreviewMessage().ToText());
            _status.Text = path is null ? "Not saved." : "Saved to " + path;
        };
        _mail.Click += (_, _) =>
        {
            var message = PreviewMessage();
            _status.Text = ReportActions.OpenMail(_services.Address(), message.Subject, message.Body) ?? FeedbackMail.Explain(_services.Address());
        };
        form.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0), Children = { _mail, copy, save, close } });
        form.Children.Add(_status);
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = form };

        _category.SelectionChanged += (_, _) => Refresh();
        _title.TextChanged += (_, _) => Refresh();
        _description.TextChanged += (_, _) => Refresh();
        _author.TextChanged += (_, _) => Refresh();
        _attachSystem.Click += (_, _) => Refresh();
        _attachLog.Click += (_, _) => Refresh();
        _preview.TextChanged += (_, _) => { if (!_refreshing) { _previewEdited = true; } };
        SetUrgency(3);
        UpdateAddressNote();
        Refresh();
    }

    /// <summary>The message as the preview shows it (what Copy, Save and the mail use).</summary>
    public FeedbackMessage PreviewMessage()
    {
        var text = _preview.Text.ReplaceLineEndings("\n");
        const string Prefix = "Subject: ";
        var split = text.IndexOf("\n\n", StringComparison.Ordinal);
        return text.StartsWith(Prefix, StringComparison.Ordinal) && split > 0
            ? new FeedbackMessage(text[Prefix.Length..split].Trim(), text[(split + 2)..].Replace("\n", Environment.NewLine))
            : new FeedbackMessage("ClassicStudio feedback", text);
    }

    internal string PreviewText => _preview.Text;

    internal bool MailEnabled => _mail.IsEnabled;

    internal void Fill(FeedbackCategory category, int urgency, string title, string description, bool attachSystem)
    {
        _category.SelectedItem = category;
        SetUrgency(urgency);
        _title.Text = title;
        _description.Text = description;
        _attachSystem.IsChecked = attachSystem;
        Refresh();
    }

    private void UpdateAddressNote()
    {
        var address = _services.Address();
        _mail.IsEnabled = FeedbackMail.IsValidAddress(address);
        _addressNote.Text = FeedbackMail.Explain(address);
    }

    private void Refresh()
    {
        if (_preview is null || _refreshing)
        {
            return;
        }

        // The user's own edits of the preview are kept until a form field changes again.
        _refreshing = true;
        try
        {
            var draft = new FeedbackDraft(
                _category.SelectedItem is FeedbackCategory category ? category : FeedbackCategory.Suggestion,
                _urgency,
                _title.Text,
                _description.Text,
                _author.Text,
                _attachSystem.IsChecked == true ? _services.SystemInfo() : null,
                _attachLog.IsChecked == true ? _services.LogText() : null);
            _preview.Text = FeedbackReportBuilder.CreateFeedback(draft).ToText();
            _previewEdited = false;
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void SetUrgency(int value)
    {
        _urgency = Math.Clamp(value, 1, 5);
        for (var i = 0; i < _stars.Length; i++)
        {
            _stars[i].IsChecked = i < _urgency;
        }

        _urgencyText.Text = $"{_urgency}/5  {FeedbackReportBuilder.UrgencyName(_urgency)}";
    }

    private static void Caption(Panel panel, string text) =>
        panel.Children.Add(new TextBlock { Text = text, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 2) });
}
