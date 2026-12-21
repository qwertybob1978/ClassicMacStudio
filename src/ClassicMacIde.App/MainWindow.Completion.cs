using System.IO;
using System.Windows;
using System.Windows.Input;
using ClassicMacIde.Core;
using ICSharpCode.AvalonEdit.CodeCompletion;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;

namespace ClassicMacIde.App;

/// <summary>Code completion and Toolbox reference in the C editor (W2 D1, D2).</summary>
public partial class MainWindow
{
    private CompletionWindow? _completionWindow;
    private IReadOnlyList<ToolboxFunction> _toolbox = [];
    private bool _toolboxLoading;

    private sealed class EditorCompletionData(CompletionSuggestion suggestion) : ICompletionData
    {
        public System.Windows.Media.ImageSource? Image => null;

        public string Text => suggestion.Text;

        public object Content => suggestion.Kind switch
        {
            CompletionKind.Generated => $"{suggestion.Text}  (generated)",
            CompletionKind.Toolbox => $"{suggestion.Text}  (Toolbox)",
            CompletionKind.Keyword => $"{suggestion.Text}  (C)",
            _ => suggestion.Text,
        };

        public object Description => suggestion.Description;

        public double Priority => 0;

        public void Complete(TextArea textArea, ISegment completionSegment, EventArgs insertionRequestEventArgs) =>
            textArea.Document.Replace(completionSegment, suggestion.Text);
    }

    private void InitializeCompletion() =>
        CodeEditor.TextArea.TextEntered += CodeEditor_TextEntered;

    private bool IsCEditorFile =>
        _openCodeFilePath is not null &&
        !CodeEditor.IsReadOnly &&
        Path.GetExtension(_openCodeFilePath).ToLowerInvariant() is ".c" or ".h";

    private string ToolboxIndexPath =>
        Path.Combine(
            Path.GetDirectoryName(ClassicMacIdeSettingsStore.DefaultPath())!,
            "toolbox-index.json");

    /// <summary>Loads the Toolbox index in the background the first time completion is used.</summary>
    private async Task EnsureToolboxLoadedAsync()
    {
        if (_toolbox.Count > 0 || _toolboxLoading)
        {
            return;
        }

        _toolboxLoading = true;
        try
        {
            _toolbox = await ToolboxIndexParser.LoadOrBuildAsync(ToolboxIndexPath);
        }
        catch (Exception error) when (
            error is InvalidOperationException or IOException or System.ComponentModel.Win32Exception)
        {
            StatusText.Text = $"Toolbox completion is unavailable: {error.Message}";
        }
        finally
        {
            _toolboxLoading = false;
        }
    }

    private IReadOnlyList<CompletionSuggestion> GeneratedSuggestions()
    {
        if (_openCodeFilePath is null)
        {
            return [];
        }

        var header = Path.Combine(Path.GetDirectoryName(_openCodeFilePath)!, "designer_form.h");
        return File.Exists(header)
            ? CodeCompletionProvider.ParseGeneratedHeader(File.ReadAllText(header))
            : [];
    }

    internal IReadOnlyList<CompletionSuggestion> EditorSuggestions(
        string text, int caret, int minimumPrefix) =>
        CodeCompletionProvider.Suggest(text, caret, GeneratedSuggestions(), _toolbox, minimumPrefix);

    private void CodeEditor_TextEntered(object? sender, TextCompositionEventArgs e)
    {
        if (!IsCEditorFile || _completionWindow is not null ||
            e.Text.Length != 1 || !(char.IsLetter(e.Text[0]) || e.Text[0] == '_'))
        {
            return;
        }

        _ = EnsureToolboxLoadedAsync();
        ShowCompletion(minimumPrefix: 3);
    }

    /// <summary>Opens the completion popup (Ctrl+Space uses a one-letter minimum).</summary>
    private void ShowCompletion(int minimumPrefix)
    {
        if (!IsCEditorFile)
        {
            return;
        }

        var caret = CodeEditor.CaretOffset;
        var suggestions = EditorSuggestions(CodeEditor.Text, caret, minimumPrefix);
        if (suggestions.Count == 0)
        {
            return;
        }

        var prefixLength = CodeCompletionProvider.PrefixAt(CodeEditor.Text, caret).Length;
        _completionWindow = new CompletionWindow(CodeEditor.TextArea)
        {
            StartOffset = caret - prefixLength,
        };
        foreach (var suggestion in suggestions)
        {
            _completionWindow.CompletionList.CompletionData.Add(new EditorCompletionData(suggestion));
        }

        _completionWindow.Closed += (_, _) => _completionWindow = null;
        _completionWindow.Show();
        // Highlight the best match so Enter or Tab accepts it straight away.
        _completionWindow.CompletionList.SelectItem(CodeEditor.Text.Substring(caret - prefixLength, prefixLength));
    }

    /// <summary>F1 on a function name shows its signature and trap number.</summary>
    private void ShowToolboxReference()
    {
        var word = CodeCompletionProvider.WordAt(CodeEditor.Text, CodeEditor.CaretOffset);
        if (word.Length == 0)
        {
            StatusText.Text = "Put the caret on a function name and press F1.";
            return;
        }

        var function = _toolbox.FirstOrDefault(f => f.Name == word);
        var generated = GeneratedSuggestions().FirstOrDefault(g => g.Text == word);
        StatusText.Text = function is not null
            ? function.Trap is null ? function.Signature : $"{function.Signature}   [trap {function.Trap}]"
            : generated is not null
                ? generated.Description
                : _toolbox.Count == 0
                    ? "The Toolbox index is still loading; try again in a moment."
                    : $"No reference found for '{word}'.";
        _ = EnsureToolboxLoadedAsync();
    }

    /// <summary>Startup self-check used by <c>--smoke-test</c>. Returns null on success.</summary>
    internal string? SelfTestCompletion()
    {
        var saved = _toolbox;
        var directory = Path.Combine(Path.GetTempPath(), "cms-completion-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, "sample.c");
        File.WriteAllText(file, "void f(void) { }\n");
        var previousFile = _openCodeFilePath;
        try
        {
            _toolbox = ToolboxIndexParser.Parse(
                "pascal void ParamText(ConstStringPtr p0, ConstStringPtr p1) M68K_INLINE(0xA98B);\n");
            var suggestions = CodeCompletionProvider.Suggest("ParamT", 6, [], _toolbox);
            if (suggestions.Count != 1 || suggestions[0].Text != "ParamText" ||
                !suggestions[0].Description.Contains("0xA98B", StringComparison.Ordinal))
            {
                return "Toolbox completion did not suggest ParamText with its trap number";
            }

            // The popup itself, in the live editor.
            OpenCodeFile(file);
            CodeEditor.Text = "void g(void) { ParamT";
            CodeEditor.CaretOffset = CodeEditor.Text.Length;
            ShowCompletion(minimumPrefix: 1);
            if (_completionWindow is null ||
                _completionWindow.CompletionList.CompletionData.Count != 1 ||
                _completionWindow.CompletionList.CompletionData[0].Text != "ParamText")
            {
                return "the completion popup did not open with ParamText";
            }

            _completionWindow.CompletionList.RequestInsertion(EventArgs.Empty);
            if (!CodeEditor.Text.EndsWith("ParamText", StringComparison.Ordinal))
            {
                return $"accepting the suggestion produced '{CodeEditor.Text}'";
            }

            ShowToolboxReference();
            if (!StatusText.Text.Contains("[trap 0xA98B]", StringComparison.Ordinal))
            {
                return $"F1 reference showed '{StatusText.Text}'";
            }

            return null;
        }
        finally
        {
            _completionWindow?.Close();
            _toolbox = saved;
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
