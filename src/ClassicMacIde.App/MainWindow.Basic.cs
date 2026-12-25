using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Basic;
using ClassicMacIde.Core.Help;
using ClassicMacIde.Core.Platforms.Toolchains;
using ICSharpCode.AvalonEdit.CodeCompletion;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;
using ICSharpCode.AvalonEdit.Rendering;
using Path = System.IO.Path;

namespace ClassicMacIde.App;

/// <summary>RetroBASIC in the IDE: highlighting, problems while typing, build and F1 on a keyword.</summary>
public partial class MainWindow
{
    private const string ReferenceSource = "retrobasic-reference";

    private DispatcherTimer? _basicCheck;
    private BasicMarkers? _basicMarkers;
    private int _basicCheckNumber;
    private static IHighlightingDefinition? s_basicHighlighting;

    private bool IsBasicProject => _projectLanguage == ClassicMacProject.BasicLanguage;

    private bool IsOpenFileBasic => _openCodeFilePath is not null &&
        Path.GetExtension(_openCodeFilePath).Equals(".bas", StringComparison.OrdinalIgnoreCase);

    private static IHighlightingDefinition BasicHighlighting()
    {
        if (s_basicHighlighting is not null) return s_basicHighlighting;
        using var stream = typeof(MainWindow).Assembly.GetManifestResourceStream("RetroBasic.xshd")!;
        using var reader = XmlReader.Create(stream);
        return s_basicHighlighting = HighlightingLoader.Load(reader, HighlightingManager.Instance);
    }

    /// <summary>Checks the program a moment after the last change.</summary>
    private void ScheduleBasicCheck()
    {
        if (!IsOpenFileBasic)
        {
            ClearBasicMarkers();
            return;
        }

        if (_basicCheck is null)
        {
            _basicCheck = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            _basicCheck.Tick += async (_, _) =>
            {
                _basicCheck.Stop();
                await CheckBasicAsync();
            };
        }

        _basicCheck.Stop();
        _basicCheck.Start();
    }

    private async Task CheckBasicAsync()
    {
        if (!IsBasicProject || !IsOpenFileBasic || _projectFilePath is null ||
            TargetProfileSelector.SelectedItem is not MacTargetProfile profile ||
            BasicTargets.Unsupported(_platform.Id, profile.Id) is not null)
        {
            ClearBasicMarkers();
            return;
        }

        var number = ++_basicCheckNumber;
        var projectDirectory = Path.GetDirectoryName(_projectFilePath)!;
        var openFile = Path.GetFullPath(_openCodeFilePath!);
        var overlay = new Dictionary<string, string> { [openFile] = CodeEditor.Text };
        var target = BasicTargets.For(_platform.Id, profile.Id);
        var analysis = await Task.Run(() => BasicFrontEnd.Analyze(projectDirectory, target, new DiskBasicFiles(overlay)));
        // The text or the file changed while the check ran: its result is stale.
        if (number != _basicCheckNumber || !IsOpenFileBasic) return;

        if (_basicMarkers is null)
        {
            _basicMarkers = new BasicMarkers(CodeEditor);
            CodeEditor.TextArea.TextView.BackgroundRenderers.Add(_basicMarkers);
        }

        _basicMarkers.Show(analysis.Diagnostics.Where(item => item.File.Equals(openFile, StringComparison.OrdinalIgnoreCase)));
        ShowBasicProblems(analysis.Diagnostics, reveal: false);
    }

    private void ClearBasicMarkers()
    {
        _basicCheckNumber++;
        _basicMarkers?.Show([]);
    }

    private void ShowBasicProblems(IReadOnlyList<BasicDiagnostic> diagnostics, bool reveal)
    {
        ProblemsList.ItemsSource = diagnostics.Select(item => new ProblemRow(item.ToBuildDiagnostic())).ToArray();
        var errors = diagnostics.Count(item => item.Severity == BasicSeverity.Error);
        var warnings = diagnostics.Count - errors;
        ProblemsTab.Header = diagnostics.Count == 0
            ? "Problems"
            : $"Problems ({errors} error{(errors == 1 ? "" : "s")}, {warnings} warning{(warnings == 1 ? "" : "s")})";
        if (reveal && diagnostics.Count > 0)
        {
            SetBuildOutputVisible(true);
            BuildPane.SelectedItem = ProblemsTab;
        }
    }

    /// <summary>Translates the BASIC project and returns the plan that builds it, or null after reporting why not.</summary>
    private SourceBuildPlan? CreateBasicPlan(string profileId, string repositoryRoot)
    {
        var projectDirectory = Path.GetDirectoryName(_projectFilePath!)!;
        BasicBuildResult result;
        try
        {
            result = BasicBuild.Create(
                _platform.Id, profileId, Path.GetFileNameWithoutExtension(_projectFilePath!), projectDirectory, repositoryRoot);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            StatusText.Text = "Build failed: " + error.Message;
            return null;
        }

        ShowBasicProblems(result.Diagnostics, reveal: true);
        foreach (var diagnostic in result.Diagnostics) AppendBuildOutput(diagnostic.ToString());
        if (result.Plan is null)
        {
            StatusText.Text = result.Problem ?? "The program has errors (see Problems).";
            if (result.Problem is not null) AppendBuildOutput(result.Problem);
        }

        return result.Plan;
    }

    /// <summary>Opens the completion list of a BASIC file; while typing it waits for two letters.</summary>
    private void ShowBasicCompletion(bool forced)
    {
        if (!IsOpenFileBasic || CodeEditor.IsReadOnly) return;
        var caret = CodeEditor.CaretOffset;
        var items = BasicEditing.Complete(CodeEditor.Text, caret, out var start);
        if (items.Count == 0 || (!forced && caret - start < 2)) return;
        _completionWindow?.Close();
        _completionWindow = new CompletionWindow(CodeEditor.TextArea) { StartOffset = start };
        foreach (var item in items) _completionWindow.CompletionList.CompletionData.Add(new BasicCompletionData(item));
        _completionWindow.Closed += (_, _) => _completionWindow = null;
        _completionWindow.Show();
        _completionWindow.CompletionList.SelectItem(CodeEditor.Document.GetText(start, caret - start));
    }

    /// <summary>Edit menu: the SUBs, FUNCTIONs, windows and labels of the open BASIC file, to jump to one.</summary>
    private void BasicOutline_Click(object sender, RoutedEventArgs e)
    {
        if (!IsOpenFileBasic)
        {
            StatusText.Text = "Open a BASIC file first.";
            return;
        }

        var menu = new ContextMenu { PlacementTarget = CodeEditor, Placement = PlacementMode.Center };
        foreach (var item in BasicEditing.Outline(CodeEditor.Text))
        {
            var entry = new MenuItem { Header = $"{item.Kind} {item.Name.Replace("_", "__")}" };
            entry.Click += (_, _) =>
            {
                CodeEditor.CaretOffset = CodeEditor.Document.GetLineByNumber(item.Line).Offset;
                CodeEditor.ScrollToLine(item.Line);
                CodeEditor.Focus();
            };
            menu.Items.Add(entry);
        }

        if (menu.Items.Count == 0) StatusText.Text = "The file has no SUB, FUNCTION, WINDOW or label.";
        else menu.IsOpen = true;
    }

    /// <summary>Edit menu: renumbers the numbered lines of the open BASIC file (one undo step).</summary>
    private void BasicRenumber_Click(object sender, RoutedEventArgs e)
    {
        if (!IsOpenFileBasic || CodeEditor.IsReadOnly)
        {
            StatusText.Text = "Open a BASIC file first.";
            return;
        }

        var renumbered = BasicEditing.Renumber(CodeEditor.Text);
        if (renumbered == CodeEditor.Text) StatusText.Text = "Nothing to renumber.";
        else CodeEditor.Document.Text = renumbered;
    }

    private sealed class BasicCompletionData(BasicSuggestion suggestion) : ICompletionData
    {
        public ImageSource? Image => null;

        public string Text => suggestion.Text;

        public object Content => suggestion.Text;

        public object Description => suggestion.Description;

        public double Priority => 0;

        public void Complete(ICSharpCode.AvalonEdit.Editing.TextArea textArea,
            ICSharpCode.AvalonEdit.Document.ISegment completionSegment, EventArgs insertionRequestEventArgs) =>
            textArea.Document.Replace(completionSegment, Text);
    }

    /// <summary>The reference entry of the word at the caret of a BASIC file.</summary>
    private string? BasicHelpTopic()
    {
        if (!IsOpenFileBasic || !CodeEditor.TextArea.IsKeyboardFocusWithin) return null;
        var text = CodeEditor.Text;
        bool Part(int at) => at >= 0 && at < text.Length && (char.IsAsciiLetterOrDigit(text[at]) || text[at] is '_' or '$' or '#');
        var start = CodeEditor.CaretOffset;
        while (Part(start - 1)) start--;
        var end = CodeEditor.CaretOffset;
        while (Part(end)) end++;
        var word = text[start..end];
        return ReferenceTopics.Find(word);
    }

    /// <summary>Red (errors) and orange (warnings) underlines in the editor.</summary>
    private sealed class BasicMarkers(ICSharpCode.AvalonEdit.TextEditor editor) : IBackgroundRenderer
    {
        private static readonly Pen ErrorPen = Frozen(Colors.Red);
        private static readonly Pen WarningPen = Frozen(Colors.DarkOrange);
        private IReadOnlyList<BasicDiagnostic> _items = [];

        public KnownLayer Layer => KnownLayer.Selection;

        private static Pen Frozen(Color color)
        {
            var pen = new Pen(new SolidColorBrush(color), 1.5);
            pen.Freeze();
            return pen;
        }

        public void Show(IEnumerable<BasicDiagnostic> items)
        {
            _items = items.ToArray();
            editor.TextArea.TextView.InvalidateLayer(Layer);
        }

        public void Draw(TextView textView, DrawingContext drawingContext)
        {
            var document = editor.Document;
            if (document is null || !textView.VisualLinesValid) return;
            foreach (var item in _items)
            {
                if (item.Line < 1 || item.Line > document.LineCount) continue;
                var line = document.GetLineByNumber(item.Line);
                var start = line.Offset + Math.Clamp(item.Column - 1, 0, line.Length);
                var length = Math.Clamp(item.Length, 1, Math.Max(1, line.EndOffset - start));
                var segment = new ICSharpCode.AvalonEdit.Document.TextSegment { StartOffset = start, Length = length };
                foreach (var rectangle in BackgroundGeometryBuilder.GetRectsForSegment(textView, segment))
                {
                    var pen = item.Severity == BasicSeverity.Error ? ErrorPen : WarningPen;
                    drawingContext.DrawLine(pen, rectangle.BottomLeft, rectangle.BottomRight);
                }
            }
        }
    }
}
