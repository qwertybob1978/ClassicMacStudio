using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ClassicMacIde.Core;

namespace ClassicMacIde.App;

/// <summary>Problems list: parsed build diagnostics with jump-to-line (W2 D0).</summary>
public partial class MainWindow
{
    private sealed record ProblemRow(BuildDiagnostic Diagnostic)
    {
        public string SeverityText => Diagnostic.Severity.ToString();

        public string Message => Diagnostic.Message;

        public string FileName =>
            Diagnostic.File is null ? string.Empty : Path.GetFileName(Diagnostic.File);

        public string LineText => Diagnostic.Line > 0 ? Diagnostic.Line.ToString() : string.Empty;
    }

    /// <summary>Parses build output into the Problems tab. Shows the tab if anything was found.</summary>
    private void ShowBuildProblems(string output) =>
        ShowProblems(
            BuildDiagnosticParser.Parse(output)
                .Where(d => d.Severity != BuildDiagnosticSeverity.Note)
                .ToArray(),
            showWhenEmpty: false);

    private void ShowProblems(IReadOnlyList<BuildDiagnostic> diagnostics, bool showWhenEmpty)
    {
        ProblemsList.ItemsSource = diagnostics.Select(d => new ProblemRow(d)).ToArray();
        var errors = diagnostics.Count(d => d.Severity == BuildDiagnosticSeverity.Error);
        ProblemsTab.Header = diagnostics.Count == 0
            ? "Problems"
            : $"Problems ({errors} error{(errors == 1 ? string.Empty : "s")}, {diagnostics.Count - errors} warning{(diagnostics.Count - errors == 1 ? string.Empty : "s")})";
        if (diagnostics.Count > 0 || showWhenEmpty)
        {
            SetBuildOutputVisible(true);
            BuildPane.SelectedItem = ProblemsTab;
        }
    }

    /// <summary>Run &gt; Check Code: heuristic classic-Mac advice on the project's C files.</summary>
    private void AdviseCode_Click(object sender, RoutedEventArgs e)
    {
        if (_projectFilePath is null)
        {
            StatusText.Text = "Save the project first so its source files can be checked.";
            return;
        }

        var advice = AdviseProjectSources(Path.Combine(Path.GetDirectoryName(_projectFilePath)!, "src"));
        ShowProblems(advice, showWhenEmpty: true);
        StatusText.Text = advice.Count == 0
            ? "Check Code: no problems found in your C files."
            : $"Check Code: {advice.Count} suggestion{(advice.Count == 1 ? string.Empty : "s")} (see Problems).";
    }

    /// <summary>Analyzes the user's C files (generated files are skipped).</summary>
    internal static IReadOnlyList<BuildDiagnostic> AdviseProjectSources(string sourceDirectory)
    {
        if (!Directory.Exists(sourceDirectory))
        {
            return [];
        }

        return Directory.GetFiles(sourceDirectory, "*.c")
            .Where(file => !IsGeneratedSourceFile(file))
            .OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
            .SelectMany(file => MacAdvisor.Analyze(file, File.ReadAllText(file)))
            .Select(item => new BuildDiagnostic(
                item.File,
                item.Line,
                0,
                item.Severity == AdviceSeverity.Warning
                    ? BuildDiagnosticSeverity.Warning
                    : BuildDiagnosticSeverity.Note,
                $"[{item.RuleId}] {item.Message}"))
            .ToArray();
    }

    private void ProblemsList_MouseDoubleClick(object sender, MouseButtonEventArgs e) =>
        GoToSelectedProblem();

    private void ProblemsList_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            GoToSelectedProblem();
            e.Handled = true;
        }
    }

    private void GoToSelectedProblem()
    {
        if (ProblemsList.SelectedItem is ProblemRow row)
        {
            GoToDiagnostic(row.Diagnostic);
        }
    }

    /// <summary>Opens the diagnostic's file in the code tab and moves the caret to its line.</summary>
    internal bool GoToDiagnostic(BuildDiagnostic diagnostic)
    {
        if (diagnostic.File is null || !File.Exists(diagnostic.File))
        {
            StatusText.Text = diagnostic.File is null
                ? diagnostic.Message
                : $"File not found: {diagnostic.File}";
            return false;
        }

        if (!string.Equals(
                _openCodeFilePath, Path.GetFullPath(diagnostic.File), StringComparison.OrdinalIgnoreCase) &&
            !ConfirmCodeFileSwitch(diagnostic.File))
        {
            return false;
        }

        OpenCodeFile(diagnostic.File);
        if (diagnostic.Line > 0 && diagnostic.Line <= CodeEditor.Document.LineCount)
        {
            var line = CodeEditor.Document.GetLineByNumber(diagnostic.Line);
            var column = Math.Clamp(Math.Max(diagnostic.Column, 1), 1, line.Length + 1);
            CodeEditor.TextArea.Caret.Offset = line.Offset + column - 1;
            CodeEditor.ScrollToLine(diagnostic.Line);
        }

        StatusText.Text = diagnostic.Message;
        return true;
    }

    /// <summary>Startup self-check used by <c>--smoke-test</c>. Returns null on success.</summary>
    internal string? SelfTestProblems()
    {
        var directory = Path.Combine(Path.GetTempPath(), "cms-problems-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, "sample.c");
        File.WriteAllText(file, "int a;\nint b;\nint c = oops;\n");
        File.WriteAllText(Path.Combine(directory, "advice.c"), "void f(void) { printf(\"x\"); }\n");
        File.WriteAllText(Path.Combine(directory, "designer_form.c"), "void g(void) { printf(\"y\"); }\n");
        var previousFile = _openCodeFilePath;
        try
        {
            var advice = AdviseProjectSources(directory);
            if (advice.Count != 1 || !advice[0].Message.StartsWith("[IO001]", StringComparison.Ordinal) ||
                !advice[0].File!.EndsWith("advice.c", StringComparison.Ordinal))
            {
                return $"Check Code returned {advice.Count} items (expected one from advice.c only)";
            }

            ShowBuildProblems($"{file}:3:9: error: 'oops' undeclared\n{file}:1:5: warning: unused variable 'a'\n");
            if (ProblemsList.Items.Count != 2 || BuildPane.Visibility != Visibility.Visible ||
                !ReferenceEquals(BuildPane.SelectedItem, ProblemsTab))
            {
                return "problems were not listed and shown";
            }

            if (ProblemsTab.Header as string != "Problems (1 error, 1 warning)")
            {
                return $"problems header was '{ProblemsTab.Header}'";
            }

            if (!GoToDiagnostic(((ProblemRow)ProblemsList.Items[0]).Diagnostic))
            {
                return "jump to the diagnostic failed";
            }

            var caret = CodeEditor.TextArea.Caret;
            if (!string.Equals(_openCodeFilePath, file, StringComparison.OrdinalIgnoreCase) ||
                caret.Line != 3 || caret.Column != 9)
            {
                return $"caret at {caret.Line}:{caret.Column} in '{_openCodeFilePath}', expected 3:9 in the file";
            }

            return null;
        }
        finally
        {
            ProblemsList.ItemsSource = null;
            ProblemsTab.Header = "Problems";
            SetBuildOutputVisible(false);
            if (previousFile is null)
            {
                CodeEditor.Clear();
                _openCodeFilePath = null;
                _codeFileDirty = false;
                WorkspaceTabs.SelectedIndex = 0;
            }

            Directory.Delete(directory, recursive: true);
        }
    }
}
