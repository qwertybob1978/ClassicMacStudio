using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClassicMacIde.Core;
using ClassicMacIde.Core.CodeAssist;
using ICSharpCode.AvalonEdit.CodeCompletion;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;

namespace ClassicMacIde.App;

/// <summary>
/// Code completion in the C editor: the list (project symbols, platform libraries, generated names, Toolbox, snippets),
/// ranked by <see cref="CompletionEngine"/> with the IntelliCode statistics, plus the Toolbox reference (F1).
/// The orchestration (index, signature help, AI) is in <c>MainWindow.CodeAssist.cs</c>.
/// </summary>
public partial class MainWindow
{
    private CompletionWindow? _completionWindow;
    private IReadOnlyList<ToolboxFunction> _toolbox = [];
    private bool _toolboxLoading;

    private sealed class AssistCompletionData(
        CompletionItem item, string contextKey, string? includeQuote, Action<CompletionItem, string> picked) : ICompletionData
    {
        public System.Windows.Media.ImageSource? Image => null;

        public string Text => item.Label;

        public object Content
        {
            get
            {
                var panel = new StackPanel { Orientation = Orientation.Horizontal };
                panel.Children.Add(new TextBlock { Text = item.Label });
                panel.Children.Add(new TextBlock
                {
                    Text = "   " + item.Origin switch
                    {
                        "project" => "project",
                        "platform" => "platform",
                        "generated" => "generated",
                        "toolbox" => "Toolbox",
                        "library" => "library",
                        "snippet" => "snippet",
                        "keyword" => "C",
                        "file" => "file",
                        _ => string.Empty,
                    },
                    Foreground = Brushes.Gray,
                    FontSize = 10.5,
                    VerticalAlignment = VerticalAlignment.Center,
                });
                return panel;
            }
        }

        public object Description =>
            item.Documentation.Length > 0 && item.Documentation != item.Detail ? item.Detail + "\n" + item.Documentation : item.Detail;

        public double Priority => item.Score;

        public void Complete(TextArea textArea, ISegment completionSegment, EventArgs insertionRequestEventArgs)
        {
            var document = textArea.Document;
            if (item.Snippet is { } snippet)
            {
                var line = document.GetLineByOffset(completionSegment.Offset);
                var lineText = document.GetText(line.Offset, line.Length);
                var indent = new string(lineText.TakeWhile(c => c is ' ' or '\t').ToArray());
                var expansion = SnippetCatalog.Expand(snippet.Template, indent);
                document.Replace(completionSegment, expansion.Text);
                var start = completionSegment.Offset + expansion.CaretOffset;
                textArea.Caret.Offset = start;
                if (expansion.SelectionLength > 0)
                {
                    textArea.Selection = ICSharpCode.AvalonEdit.Editing.Selection.Create(textArea, start, start + expansion.SelectionLength);
                }
            }
            else
            {
                document.Replace(completionSegment, item.InsertText);
                if (includeQuote is not null && item.Kind == CodeSymbolKind.Header)
                {
                    var close = includeQuote == "<" ? ">" : "\"";
                    var end = completionSegment.Offset + item.InsertText.Length;
                    if (end >= document.TextLength || document.GetText(end, 1) != close)
                    {
                        document.Insert(end, close);
                        textArea.Caret.Offset = end + 1;
                    }
                }
            }

            picked(item, contextKey);
        }
    }

    private void InitializeCompletion()
    {
        CodeEditor.TextArea.TextEntered += CodeEditor_TextEntered;
        InitializeCodeAssist();
    }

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
            RefreshExternalSymbols();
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

    /// <summary>Generated form names and Toolbox functions, converted for the completion engine.</summary>
    private void RefreshExternalSymbols()
    {
        var symbols = new List<CodeSymbol>();
        foreach (var generated in GeneratedSuggestions())
        {
            symbols.Add(CodeSymbol.FromPrototype(generated.Description, "Generated from the form designer.", "designer_form.h")
                ?? CodeSymbol.Simple(generated.Text, CodeSymbolKind.Macro, generated.Description, "designer_form.h"));
        }

        if (_platform.Id == ClassicMacProject.DefaultPlatformId)
        {
            foreach (var function in _toolbox)
            {
                var open = function.Signature.IndexOf('(');
                var close = function.Signature.LastIndexOf(')');
                var parameters = open >= 0 && close > open ? CodeSymbol.SplitParameters(function.Signature[(open + 1)..close]) : [];
                symbols.Add(new CodeSymbol(
                    function.Name, CodeSymbolKind.Function, function.Signature,
                    function.Trap is null ? "Macintosh Toolbox." : $"Macintosh Toolbox, trap {function.Trap}.", "Toolbox", parameters));
            }
        }

        _assistEngine.SetExternalSymbols(symbols);
    }

    private void CodeEditor_TextEntered(object? sender, TextCompositionEventArgs e)
    {
        if (IsOpenFileBasic && Assist.CompletionEnabled && _completionWindow is null && e.Text.Length == 1 &&
            (e.Text == "." || (Assist.CompleteWhileTyping && char.IsLetter(e.Text[0]))))
        {
            ShowBasicCompletion(forced: e.Text == ".");
            return;
        }

        if (!IsCEditorFile || !Assist.CompletionEnabled || e.Text.Length != 1)
        {
            return;
        }

        var c = e.Text[0];
        if (c is '(' or ',' or ')')
        {
            UpdateSignatureHelp();
        }

        if (_completionWindow is not null)
        {
            return;
        }

        var opens = c switch
        {
            '.' => true,
            '>' => CodeEditor.CaretOffset >= 2 && CodeEditor.Text[CodeEditor.CaretOffset - 2] == '-',
            '<' or '"' => LineBeforeCaret().TrimStart().StartsWith("#include", StringComparison.Ordinal),
            _ => (char.IsLetter(c) || c == '_') && Assist.CompleteWhileTyping,
        };
        if (!opens)
        {
            return;
        }

        _ = EnsureToolboxLoadedAsync();
        _ = ShowCompletionAsync(forced: !(char.IsLetter(c) || c == '_'));
    }

    private string LineBeforeCaret()
    {
        var line = CodeEditor.Document.GetLineByOffset(CodeEditor.CaretOffset);
        return CodeEditor.Document.GetText(line.Offset, CodeEditor.CaretOffset - line.Offset);
    }

    private int _completionRequest;

    /// <summary>
    /// Computes the suggestions off the UI thread and opens the list when the answer arrives and the caret has not moved
    /// (Ctrl+Space uses <paramref name="forced"/>, which also lists names with no prefix typed).
    /// </summary>
    private async Task ShowCompletionAsync(bool forced)
    {
        if (!IsCEditorFile || !Assist.CompletionEnabled)
        {
            return;
        }

        EnsureAssistReady();
        FlushCurrentFileToIndex();
        var text = CodeEditor.Text;
        var caret = CodeEditor.CaretOffset;
        var request = ++_completionRequest;
        var engine = _assistEngine;
        var items = await Task.Run(() => engine.Complete(text, caret, forced));
        if (request != _completionRequest || caret != CodeEditor.CaretOffset || !IsCEditorFile)
        {
            return;
        }

        ShowCompletionItems(items, text, caret);
    }

    private void ShowCompletionItems(IReadOnlyList<CompletionItem> items, string text, int caret)
    {
        _completionWindow?.Close();
        if (items.Count == 0)
        {
            return;
        }

        var context = CompletionEngine.Analyze(text, caret);
        _completionWindow = new CompletionWindow(CodeEditor.TextArea)
        {
            StartOffset = context.PrefixStart,
            CloseWhenCaretAtBeginning = false,
        };
        foreach (var item in items)
        {
            _completionWindow.CompletionList.CompletionData.Add(
                new AssistCompletionData(item, context.Key, context.IncludeQuote, OnCompletionPicked));
        }

        _completionWindow.Closed += (_, _) => _completionWindow = null;
        _completionWindow.Show();
        // Highlight the best match so Enter or Tab accepts it straight away.
        _completionWindow.CompletionList.SelectItem(context.Prefix);
        if (_completionWindow.CompletionList.SelectedItem is null && _completionWindow.CompletionList.ListBox.Items.Count > 0)
        {
            _completionWindow.CompletionList.ListBox.SelectedIndex = 0;
        }
    }

    private void OnCompletionPicked(CompletionItem item, string contextKey)
    {
        if (Assist.IntelliCodeEnabled && _intelliStore is not null)
        {
            _intelliStore.RecordPick(contextKey, item.Label);
            if (++_intelliPicksSinceSave >= 10)
            {
                _intelliPicksSinceSave = 0;
                _intelliStore.Save();
            }
        }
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

        EnsureAssistReady();
        FlushCurrentFileToIndex();
        var function = _toolbox.FirstOrDefault(f => f.Name == word);
        var info = _assistEngine.QuickInfo(word);
        StatusText.Text = function is not null
            ? function.Trap is null ? function.Signature : $"{function.Signature}   [trap {function.Trap}]"
            : info is not null
                ? info.Replace('\n', ' ')
                : _toolbox.Count == 0 && _platform.Id == ClassicMacProject.DefaultPlatformId
                    ? "The Toolbox index is still loading; try again in a moment."
                    : $"No reference found for '{word}'.";
        _ = EnsureToolboxLoadedAsync();
    }
}
