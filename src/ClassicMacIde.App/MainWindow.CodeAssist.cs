using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Ai;
using ClassicMacIde.Core.CodeAssist;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;

namespace ClassicMacIde.App;

/// <summary>
/// Code assistance in the C editor: the project symbol index (background, incremental), signature help, hover, the
/// IntelliCode statistics, and the AI helpers (actions with a reviewable diff, inline ghost text). All AI features are
/// off-able in Tools &gt; Options &gt; Code assistance; nothing is sent unless the user invokes an action or has turned
/// inline suggestions on, and nothing is applied without the user's approval in the result window.
/// </summary>
public partial class MainWindow
{
    private static readonly HttpClient AssistHttp = new() { Timeout = TimeSpan.FromSeconds(90) };

    private readonly ProjectSymbolIndex _assistIndex = new();
    private CompletionEngine _assistEngine = null!;
    private IntelliCodeStore? _intelliStore;
    private string? _assistProjectKey;
    private bool _assistFileDirty = true;
    private CancellationTokenSource? _indexCancel;
    private int _intelliPicksSinceSave;

    private Popup? _signaturePopup;
    private ToolTip? _hoverTip;
    private GhostTextGenerator _ghost = null!;
    private DispatcherTimer? _ghostTimer;
    private CancellationTokenSource? _aiCancel;
    private bool _aiBusy;

    private CodeAssistSettings Assist => _settings.CodeAssist;

    private void InitializeCodeAssist()
    {
        _assistEngine = new CompletionEngine(_assistIndex, null, _platform.Id);
        var view = CodeEditor.TextArea.TextView;
        _ghost = new GhostTextGenerator(() => CodeEditor.FontFamily, () => CodeEditor.FontSize);
        view.ElementGenerators.Add(_ghost);
        _ghostTimer = new DispatcherTimer();
        _ghostTimer.Tick += (_, _) =>
        {
            _ghostTimer.Stop();
            _ = RequestInlineSuggestionAsync(manual: false);
        };

        CodeEditor.TextChanged += (_, _) =>
        {
            if (_loadingCodeFile)
            {
                return;
            }

            _assistFileDirty = true;
            ClearGhost();
            ScheduleInlineSuggestion();
        };
        CodeEditor.TextArea.Caret.PositionChanged += (_, _) =>
        {
            if (_ghost.Text is not null && CodeEditor.CaretOffset != _ghost.Offset)
            {
                ClearGhost();
            }

            if (_signaturePopup?.IsOpen == true)
            {
                UpdateSignatureHelp();
            }
        };
        CodeEditor.LostKeyboardFocus += (_, _) => HideSignature();

        _hoverTip = new ToolTip { PlacementTarget = CodeEditor, Placement = PlacementMode.Mouse, StaysOpen = true };
        view.MouseHover += CodeEditor_MouseHover;
        view.MouseHoverStopped += (_, _) =>
        {
            if (_hoverTip is not null)
            {
                _hoverTip.IsOpen = false;
            }
        };

        CodeEditor.ContextMenu = BuildEditorContextMenu();
        ProblemsList.ContextMenu = BuildProblemsContextMenu();
    }

    // ---- index and per-project state ----

    private string? ProjectSourceDirectory()
    {
        if (_projectFilePath is null)
        {
            return _openCodeFilePath is null ? null : Path.GetDirectoryName(_openCodeFilePath);
        }

        var root = Path.GetDirectoryName(_projectFilePath)!;
        var source = Path.Combine(root, "src");
        return Directory.Exists(source) ? source : root;
    }

    /// <summary>Makes sure the engine, index and IntelliCode store belong to the open project and the current settings.</summary>
    private void EnsureAssistReady()
    {
        var key = _projectFilePath ?? string.Empty;
        if (_assistProjectKey != key)
        {
            SaveAssistState();
            _assistProjectKey = key;
            _assistIndex.Clear();
            _assistFileDirty = true;
            _intelliStore = new IntelliCodeStore(key.Length == 0
                ? null
                : Path.Combine(CodeAssistPaths.DataDirectory(), IntelliCodeStore.FileNameFor(key)));
            RefreshExternalSymbols();
            RefreshAssistIndex();
        }

        _assistEngine.PlatformId = _platform.Id;
        _assistEngine.IntelliCode = Assist.IntelliCodeEnabled ? _intelliStore : null;
    }

    /// <summary>Re-reads changed project sources on a background thread. Safe to call often: it cancels the previous run.</summary>
    internal void RefreshAssistIndex()
    {
        var directory = ProjectSourceDirectory();
        _indexCancel?.Cancel();
        if (directory is null)
        {
            return;
        }

        var cancel = new CancellationTokenSource();
        _indexCancel = cancel;
        var engine = _assistEngine;
        var index = _assistIndex;
        _ = Task.Run(() =>
        {
            try
            {
                index.Refresh(directory, cancel.Token);
                engine.ProjectHeaders = [.. index.HeaderFiles()
                    .Select(path => Path.GetRelativePath(directory, path).Replace('\\', '/'))
                    .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)];
            }
            catch (OperationCanceledException)
            {
                // A newer refresh replaced this one.
            }
        }).ContinueWith(
            _ => _assistFileDirty = true, TaskScheduler.FromCurrentSynchronizationContext());
    }

    /// <summary>Puts the unsaved text of the open editor into the index so completion sees new declarations at once.</summary>
    private void FlushCurrentFileToIndex()
    {
        if (!_assistFileDirty || _openCodeFilePath is null ||
            Path.GetExtension(_openCodeFilePath).ToLowerInvariant() is not (".c" or ".h") ||
            CodeEditor.Document.TextLength > 400_000)
        {
            return;
        }

        _assistIndex.UpdateFile(_openCodeFilePath, CodeEditor.Text);
        _assistFileDirty = false;
    }

    internal void SaveAssistState() => _intelliStore?.Save();

    /// <summary>Forgets the IntelliCode statistics of every project (Tools &gt; Options &gt; Code assistance &gt; Reset).</summary>
    internal int ResetIntelliCode()
    {
        _intelliStore?.Reset();
        return IntelliCodeStore.ResetAll(CodeAssistPaths.DataDirectory());
    }

    // ---- key handling (called first by the editor's PreviewKeyDown) ----

    private bool TryHandleAssistKey(KeyEventArgs e)
    {
        var modifiers = Keyboard.Modifiers;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Tab && modifiers == ModifierKeys.None && _ghost.Text is not null && CodeEditor.CaretOffset == _ghost.Offset)
        {
            AcceptGhost();
            return true;
        }

        if (key == Key.Escape)
        {
            var used = false;
            if (_ghost.Text is not null)
            {
                ClearGhost();
                used = true;
            }

            if (_signaturePopup?.IsOpen == true)
            {
                HideSignature();
                used = true;
            }

            if (_aiBusy)
            {
                _aiCancel?.Cancel();
                used = true;
            }

            return used && _completionWindow is null;
        }

        if (!IsCEditorFile && !(key == Key.OemPeriod && modifiers == ModifierKeys.Control))
        {
            return false;
        }

        if (key == Key.Space && modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            UpdateSignatureHelp();
            return true;
        }

        if (key == Key.OemPeriod && modifiers == ModifierKeys.Control)
        {
            var menu = CodeEditor.ContextMenu!;
            var view = CodeEditor.TextArea.TextView;
            var location = view.GetVisualPosition(
                new TextViewPosition(CodeEditor.TextArea.Caret.Location), ICSharpCode.AvalonEdit.Rendering.VisualYPosition.LineBottom) - view.ScrollOffset;
            menu.PlacementTarget = view;
            menu.Placement = PlacementMode.Relative;
            menu.HorizontalOffset = location.X;
            menu.VerticalOffset = location.Y + 2;
            menu.IsOpen = true;
            return true;
        }

        if (key == Key.Oem5 && modifiers == ModifierKeys.Alt)
        {
            _ = RequestInlineSuggestionAsync(manual: true);
            return true;
        }

        return false;
    }

    // ---- signature help and hover ----

    private void UpdateSignatureHelp()
    {
        if (!IsCEditorFile || !Assist.CompletionEnabled)
        {
            HideSignature();
            return;
        }

        EnsureAssistReady();
        FlushCurrentFileToIndex();
        var info = _assistEngine.Signature(CodeEditor.Text, CodeEditor.CaretOffset);
        if (info is null)
        {
            HideSignature();
            return;
        }

        ShowSignature(info);
    }

    private Brush ThemeBrush(string key, Brush fallback) => TryFindResource(key) as Brush ?? fallback;

    private void ShowSignature(SignatureInfo info)
    {
        var label = new TextBlock { FontFamily = CodeEditor.FontFamily, FontSize = CodeEditor.FontSize, TextWrapping = TextWrapping.Wrap, MaxWidth = 640 };
        label.Foreground = ThemeBrush("Theme.WindowText", Brushes.Black);
        var text = info.Label;
        var cursor = 0;
        if (info.ActiveParameter >= 0 && info.ActiveParameter < info.ParameterSpans.Count)
        {
            var (start, length) = info.ParameterSpans[info.ActiveParameter];
            label.Inlines.Add(new System.Windows.Documents.Run(text[..start]));
            label.Inlines.Add(new System.Windows.Documents.Run(text.Substring(start, length)) { FontWeight = FontWeights.Bold, Foreground = Brushes.DodgerBlue });
            cursor = start + length;
        }

        label.Inlines.Add(new System.Windows.Documents.Run(text[cursor..]));
        var panel = new StackPanel();
        panel.Children.Add(label);
        if (info.Symbol.Description.Length > 0)
        {
            panel.Children.Add(new TextBlock
            {
                Text = info.Symbol.Description,
                Margin = new Thickness(0, 3, 0, 0),
                FontSize = 11.5,
                MaxWidth = 640,
                TextWrapping = TextWrapping.Wrap,
                Foreground = ThemeBrush("Theme.MutedText", Brushes.Gray),
            });
        }

        var border = new Border
        {
            Child = panel,
            Padding = new Thickness(6, 3, 6, 3),
            BorderThickness = new Thickness(1),
            Background = ThemeBrush("Theme.Window", Brushes.White),
            BorderBrush = ThemeBrush("Theme.SurfaceBorder", Brushes.Gray),
        };
        _signaturePopup ??= new Popup
        {
            PlacementTarget = CodeEditor.TextArea.TextView,
            Placement = PlacementMode.Relative,
            StaysOpen = true,
            AllowsTransparency = true,
            IsHitTestVisible = false,
        };
        _signaturePopup.Child = border;
        var view = CodeEditor.TextArea.TextView;
        var point = view.GetVisualPosition(new TextViewPosition(CodeEditor.TextArea.Caret.Location), ICSharpCode.AvalonEdit.Rendering.VisualYPosition.LineBottom)
                    - view.ScrollOffset;
        _signaturePopup.HorizontalOffset = Math.Max(0, point.X);
        _signaturePopup.VerticalOffset = point.Y + 2;
        _signaturePopup.IsOpen = true;
    }

    private void HideSignature()
    {
        if (_signaturePopup is not null)
        {
            _signaturePopup.IsOpen = false;
        }
    }

    private void CodeEditor_MouseHover(object? sender, MouseEventArgs e)
    {
        if (!IsCEditorFile || !Assist.CompletionEnabled || _hoverTip is null)
        {
            return;
        }

        var position = CodeEditor.GetPositionFromPoint(e.GetPosition(CodeEditor));
        if (position is null)
        {
            return;
        }

        var offset = CodeEditor.Document.GetOffset(position.Value.Location);
        var word = CodeCompletionProvider.WordAt(CodeEditor.Text, offset);
        if (word.Length == 0 || char.IsDigit(word[0]))
        {
            return;
        }

        EnsureAssistReady();
        FlushCurrentFileToIndex();
        var info = _assistEngine.QuickInfo(word);
        if (info is null)
        {
            return;
        }

        _hoverTip.Content = new TextBlock { Text = info, FontFamily = CodeEditor.FontFamily, MaxWidth = 640, TextWrapping = TextWrapping.Wrap };
        _hoverTip.IsOpen = true;
        e.Handled = true;
    }

    // ---- AI: connection ----

    private IAiProvider? CreateCodeAiProvider(out string? problem)
    {
        var settings = _settings;
        var key = AssistantPanel.ReadKey(settings.AiProvider, settings.AiBaseUrl);
        return AiProviderCatalog.Create(AssistHttp, settings.AiProvider, settings.AiModel, settings.AiBaseUrl, key, out problem);
    }

    private string AiConnectionLabel()
    {
        var choice = AiProviderCatalog.Get(_settings.AiProvider);
        var model = string.IsNullOrWhiteSpace(_settings.AiModel) ? choice.DefaultModel : _settings.AiModel;
        return model.Length == 0 ? choice.Label : $"{choice.Label} ({model})";
    }

    private void SetAiBusy(bool busy, string? status = null)
    {
        _aiBusy = busy;
        if (status is not null)
        {
            StatusText.Text = status;
        }
    }

    // ---- AI: actions with a reviewable result ----

    private (int Start, int Length)? ResolveAiRegion(AiCodeAction action, string text, BuildDiagnostic? diagnostic)
    {
        if (CodeEditor.SelectionLength > 0)
        {
            return (CodeEditor.SelectionStart, CodeEditor.SelectionLength);
        }

        var document = CodeEditor.Document;
        if (action == AiCodeAction.FixBuildError && diagnostic is { Line: > 0 } d && d.Line <= document.LineCount)
        {
            var first = document.GetLineByNumber(Math.Max(1, d.Line - 3));
            var last = document.GetLineByNumber(Math.Min(document.LineCount, d.Line + 3));
            return (first.Offset, last.EndOffset - first.Offset);
        }

        if (action != AiCodeAction.GenerateFromComment &&
            CodeRegion.EnclosingFunction(text, CodeEditor.CaretOffset) is { } function)
        {
            return function;
        }

        var line = document.GetLineByOffset(CodeEditor.CaretOffset);
        return (line.Offset, line.Length);
    }

    /// <summary>Runs one AI code action on the selection (or the function or line at the caret) and shows the result for review.</summary>
    internal async Task RunAiActionAsync(AiCodeAction action, BuildDiagnostic? diagnostic = null)
    {
        if (!Assist.AiEnabled)
        {
            StatusText.Text = "The AI code helpers are turned off. Turn them on in Tools > Options > Code assistance.";
            return;
        }

        if (_aiBusy)
        {
            StatusText.Text = "An AI request is already running. Press Esc in the editor to cancel it.";
            return;
        }

        if (_openCodeFilePath is null)
        {
            StatusText.Text = "Open a source file first.";
            return;
        }

        if (SecretScrubber.IsSensitiveFile(_openCodeFilePath))
        {
            StatusText.Text = "This file may contain secrets; the AI helpers do not read it.";
            return;
        }

        var changesCode = action is not (AiCodeAction.Explain or AiCodeAction.Review);
        if (changesCode && CodeEditor.IsReadOnly)
        {
            StatusText.Text = "This file is generated and read-only. Use Explain or Review, or change the design and rebuild.";
            return;
        }

        var provider = CreateCodeAiProvider(out var problem);
        if (provider is null)
        {
            StatusText.Text = problem ?? "The assistant is not configured. Open the Assistant pane and use Settings...";
            return;
        }

        var text = CodeEditor.Text;
        var region = ResolveAiRegion(action, text, diagnostic);
        if (region is null || region.Value.Length == 0 || text.Substring(region.Value.Start, region.Value.Length).Trim().Length == 0)
        {
            StatusText.Text = "There is no code to work on: put the caret in code or select some.";
            return;
        }

        var (start, length) = region.Value;
        var original = text.Substring(start, length);
        if (action == AiCodeAction.GenerateFromComment && !original.Contains("//") && !original.Contains("/*"))
        {
            StatusText.Text = "Select a comment that describes what to generate (// ... or /* ... */), then try again.";
            return;
        }

        EnsureAssistReady();
        FlushCurrentFileToIndex();
        CodeEditor.Select(start, length);
        var context = AiContextBuilder.Build(
            text, start, length, _openCodeFilePath, _platform.DisplayName, _platform.Id, Assist, _assistEngine.Lookup);
        var request = AiCodePrompts.Build(action, context, _settings.AiPersonalities, diagnostic?.Message);
        var connection = AiConnectionLabel();
        _aiCancel = new CancellationTokenSource();
        SetAiBusy(true, $"AI {request.Title}: sending {request.ContextCharacters:N0} characters to {connection}. Esc cancels.");
        AiCodeResult result;
        try
        {
            result = await AiCodeService.RunAsync(provider, request, _aiCancel.Token);
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = $"AI {request.Title} was cancelled.";
            return;
        }
        catch (AiProviderException error)
        {
            StatusText.Text = $"AI {request.Title} failed: {error.Message}";
            return;
        }
        catch (HttpRequestException error)
        {
            StatusText.Text = $"AI {request.Title} failed: {error.Message}";
            return;
        }
        finally
        {
            SetAiBusy(false);
            _aiCancel?.Dispose();
            _aiCancel = null;
        }

        ShowAiResult(request, result, original, start, length, connection);
    }

    private void ShowAiResult(AiCodeRequest request, AiCodeResult result, string original, int start, int length, string connection)
    {
        var sent = request.SystemPrompt + "\n\n" + request.UserPrompt;
        string? proposed = null;
        var note = string.Empty;
        if (request.ReplacesCode)
        {
            proposed = result.Code ?? original;
            if (proposed.Contains(SecretScrubber.Mask, StringComparison.Ordinal) && !original.Contains(SecretScrubber.Mask, StringComparison.Ordinal))
            {
                note = " Warning: the reply contains [REDACTED], a place where a secret was removed before sending; do not apply that part.";
            }
        }

        var window = new AiResultWindow(request.Title, connection + note, sent, request.ReplacesCode ? original : null, proposed, result.Reply, this);
        StatusText.Text = $"AI {request.Title}: result ready for review.";
        if (window.ShowDialog() != true || window.AcceptedText is null)
        {
            StatusText.Text = request.ReplacesCode ? $"AI {request.Title}: nothing applied." : StatusText.Text;
            return;
        }

        var document = CodeEditor.Document;
        if (start + length > document.TextLength || document.GetText(start, length) != original)
        {
            StatusText.Text = "The code changed while the AI was working, so the change was not applied. Run the action again.";
            return;
        }

        using (document.RunUpdate())
        {
            document.Replace(start, length, window.AcceptedText);
        }

        CodeEditor.Select(start, window.AcceptedText.Length);
        StatusText.Text = $"AI {request.Title}: applied. Ctrl+Z undoes it.";
    }

    // ---- AI: inline ghost text ----

    private void ScheduleInlineSuggestion()
    {
        _ghostTimer?.Stop();
        if (!Assist.AiEnabled || !Assist.AiInlineEnabled || !IsCEditorFile || _ghostTimer is null)
        {
            return;
        }

        _ghostTimer.Interval = TimeSpan.FromMilliseconds(Assist.AiInlineDelayMilliseconds);
        _ghostTimer.Start();
    }

    private void ClearGhost()
    {
        if (_ghost.Text is null)
        {
            return;
        }

        _ghost.Text = null;
        CodeEditor.TextArea.TextView.Redraw();
    }

    private void AcceptGhost()
    {
        var text = _ghost.Text;
        var offset = _ghost.Offset;
        ClearGhost();
        if (text is null)
        {
            return;
        }

        CodeEditor.Document.Insert(offset, text);
        CodeEditor.CaretOffset = offset + text.Length;
        StatusText.Text = "AI suggestion inserted. Ctrl+Z undoes it.";
    }

    private bool CaretAtLineEnd()
    {
        var line = CodeEditor.Document.GetLineByOffset(CodeEditor.CaretOffset);
        return CodeEditor.Document.GetText(CodeEditor.CaretOffset, line.EndOffset - CodeEditor.CaretOffset).Trim().Length == 0;
    }

    private async Task RequestInlineSuggestionAsync(bool manual)
    {
        if (!Assist.AiEnabled || (!manual && !Assist.AiInlineEnabled) || !IsCEditorFile || _aiBusy ||
            _completionWindow is not null || !CaretAtLineEnd() || _openCodeFilePath is null ||
            SecretScrubber.IsSensitiveFile(_openCodeFilePath))
        {
            return;
        }

        var provider = CreateCodeAiProvider(out var problem);
        if (provider is null)
        {
            if (manual)
            {
                StatusText.Text = problem ?? "The assistant is not configured.";
            }

            return;
        }

        var text = CodeEditor.Text;
        var caret = CodeEditor.CaretOffset;
        if (!manual && LineBeforeCaret().Trim().Length < 3)
        {
            return;
        }

        EnsureAssistReady();
        var context = AiContextBuilder.BuildAtCaret(text, caret, _openCodeFilePath, _platform.DisplayName, _platform.Id, Assist);
        var request = AiCodePrompts.Build(AiCodeAction.InlineCompletion, context, _settings.AiPersonalities);
        var cancel = new CancellationTokenSource();
        _aiCancel = cancel;
        SetAiBusy(true, "AI: suggesting... (Esc cancels)");
        try
        {
            var result = await AiCodeService.RunAsync(provider, request, cancel.Token);
            if (CodeEditor.CaretOffset != caret || CodeEditor.Text.Length != text.Length)
            {
                return;
            }

            var cleaned = AiCodePrompts.CleanInline(result.Reply, text[..caret]);
            if (cleaned is null)
            {
                StatusText.Text = "AI: no suggestion.";
                return;
            }

            _ghost.Text = cleaned;
            _ghost.Offset = caret;
            CodeEditor.TextArea.TextView.Redraw();
            StatusText.Text = "AI suggestion: Tab accepts, Esc dismisses.";
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "AI suggestion cancelled.";
        }
        catch (Exception error) when (error is AiProviderException or HttpRequestException)
        {
            StatusText.Text = $"AI suggestion failed: {error.Message}";
        }
        finally
        {
            SetAiBusy(false);
            if (ReferenceEquals(_aiCancel, cancel))
            {
                _aiCancel = null;
            }

            cancel.Dispose();
        }
    }

    // ---- menus ----

    private ContextMenu BuildEditorContextMenu()
    {
        var menu = new ContextMenu();
        menu.Items.Add(new MenuItem { Command = ApplicationCommands.Cut, CommandTarget = CodeEditor.TextArea });
        menu.Items.Add(new MenuItem { Command = ApplicationCommands.Copy, CommandTarget = CodeEditor.TextArea });
        menu.Items.Add(new MenuItem { Command = ApplicationCommands.Paste, CommandTarget = CodeEditor.TextArea });
        menu.Items.Add(new Separator());
        var actions = new (string Header, AiCodeAction Action, string Tip)[]
        {
            ("Explain", AiCodeAction.Explain, "Explain the selected code (or the function at the caret)."),
            ("Fix", AiCodeAction.Fix, "Find and fix a bug in the selected code."),
            ("Fix build error here", AiCodeAction.FixBuildError, "Fix the build error that is listed for this line in Problems."),
            ("Refactor / improve", AiCodeAction.Refactor, "Make the code clearer and smaller without changing what it does."),
            ("Generate code from comment", AiCodeAction.GenerateFromComment, "Select a comment; the code that implements it is proposed."),
            ("Add documentation comments", AiCodeAction.Document, "Document the function with comments."),
            ("Review", AiCodeAction.Review, "Review for bugs, overruns and platform limits."),
            ("Optimize for this platform", AiCodeAction.OptimizeForPlatform, "Reduce memory and cycles for the target machine."),
        };
        var ai = new MenuItem { Header = "AI code helpers" };
        foreach (var (header, action, tip) in actions)
        {
            var item = new MenuItem { Header = header, ToolTip = tip, Tag = action };
            item.Click += (_, _) => _ = RunAiActionAsync(action, action == AiCodeAction.FixBuildError ? DiagnosticAtCaret() : null);
            ai.Items.Add(item);
        }

        ai.Items.Add(new Separator());
        var inline = new MenuItem { Header = "Suggest inline completion", InputGestureText = "Alt+\\" };
        inline.Click += (_, _) => _ = RequestInlineSuggestionAsync(manual: true);
        ai.Items.Add(inline);
        menu.Items.Add(ai);
        var complete = new MenuItem { Header = "Complete", InputGestureText = "Ctrl+Space" };
        complete.Click += (_, _) => { _ = EnsureToolboxLoadedAsync(); _ = ShowCompletionAsync(forced: true); };
        var parameters = new MenuItem { Header = "Parameter info", InputGestureText = "Ctrl+Shift+Space" };
        parameters.Click += (_, _) => UpdateSignatureHelp();
        menu.Items.Add(complete);
        menu.Items.Add(parameters);
        menu.Opened += (_, _) =>
        {
            ai.IsEnabled = _openCodeFilePath is not null && Assist.AiEnabled;
            ai.ToolTip = Assist.AiEnabled ? null : "Turned off in Tools > Options > Code assistance.";
            foreach (var item in ai.Items.OfType<MenuItem>().Where(item => item.Tag is AiCodeAction))
            {
                var action = (AiCodeAction)item.Tag;
                var needsEdit = action is not (AiCodeAction.Explain or AiCodeAction.Review);
                item.IsEnabled = !(needsEdit && CodeEditor.IsReadOnly) &&
                                 (action != AiCodeAction.FixBuildError || DiagnosticAtCaret() is not null);
            }

            complete.IsEnabled = parameters.IsEnabled = IsCEditorFile && Assist.CompletionEnabled;
        };
        return menu;
    }

    private ContextMenu BuildProblemsContextMenu()
    {
        var menu = new ContextMenu();
        var fix = new MenuItem { Header = "Fix with AI..." };
        fix.Click += async (_, _) =>
        {
            if (ProblemsList.SelectedItem is ProblemRow row && GoToDiagnostic(row.Diagnostic))
            {
                await RunAiActionAsync(AiCodeAction.FixBuildError, row.Diagnostic);
            }
        };
        var go = new MenuItem { Header = "Go to source" };
        go.Click += (_, _) =>
        {
            if (ProblemsList.SelectedItem is ProblemRow row)
            {
                GoToDiagnostic(row.Diagnostic);
            }
        };
        menu.Items.Add(go);
        menu.Items.Add(fix);
        menu.Opened += (_, _) => fix.IsEnabled = Assist.AiEnabled && ProblemsList.SelectedItem is ProblemRow { Diagnostic: { File: not null, Line: > 0 } };
        return menu;
    }

    /// <summary>The first listed error on the caret's line of the open file, or null.</summary>
    private BuildDiagnostic? DiagnosticAtCaret()
    {
        if (_openCodeFilePath is null || ProblemsList.ItemsSource is not IEnumerable<ProblemRow> rows)
        {
            return null;
        }

        var line = CodeEditor.Document.GetLineByOffset(CodeEditor.CaretOffset).LineNumber;
        return rows.Select(row => row.Diagnostic).FirstOrDefault(d =>
            d.Line == line && d.File is not null &&
            string.Equals(Path.GetFullPath(d.File), _openCodeFilePath, StringComparison.OrdinalIgnoreCase));
    }

    // ---- settings ----

    internal void ApplyCodeAssistSettings()
    {
        if (!Assist.AiEnabled || !Assist.AiInlineEnabled)
        {
            _ghostTimer?.Stop();
            ClearGhost();
        }

        if (!Assist.CompletionEnabled)
        {
            _completionWindow?.Close();
            HideSignature();
        }

        if (!Assist.AiEnabled)
        {
            _aiCancel?.Cancel();
        }

        EnsureAssistReady();
    }

    // ---- self-test ----

    /// <summary>Startup self-check used by <c>--smoke-test</c>. Returns null on success.</summary>
    internal string? SelfTestCompletion()
    {
        var saved = _toolbox;
        var savedSettings = _settings;
        var savedKey = _assistProjectKey;
        var directory = Path.Combine(Path.GetTempPath(), "cms-completion-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, "sample.c");
        File.WriteAllText(file, "int helper_sum(int a, int b) { return a + b; }\n");
        var previousFile = _openCodeFilePath;
        try
        {
            _settings = _settings with { CodeAssist = new CodeAssistSettings() };
            _assistProjectKey = string.Empty;
            _intelliStore = new IntelliCodeStore();
            _assistIndex.Clear();
            _toolbox = ToolboxIndexParser.Parse(
                "pascal void ParamText(ConstStringPtr p0, ConstStringPtr p1) M68K_INLINE(0xA98B);\n");
            OpenCodeFile(file);
            RefreshExternalSymbols();
            _assistEngine.PlatformId = "mac";
            _assistEngine.IntelliCode = _intelliStore;

            // The popup itself, in the live editor, from the engine (the same path as typing).
            CodeEditor.Text = "void g(void) { ParamT";
            CodeEditor.CaretOffset = CodeEditor.Text.Length;
            _assistFileDirty = true;
            FlushCurrentFileToIndex();
            ShowCompletionItems(_assistEngine.Complete(CodeEditor.Text, CodeEditor.CaretOffset, forced: true), CodeEditor.Text, CodeEditor.CaretOffset);
            if (_completionWindow is null ||
                _completionWindow.CompletionList.CompletionData.Count < 1 ||
                _completionWindow.CompletionList.CompletionData[0].Text != "ParamText")
            {
                return "the completion popup did not open with ParamText";
            }

            _completionWindow.CompletionList.RequestInsertion(EventArgs.Empty);
            if (!CodeEditor.Text.EndsWith("ParamText", StringComparison.Ordinal))
            {
                return $"accepting the suggestion produced '{CodeEditor.Text}'";
            }

            if (_intelliStore.ItemCount == 0)
            {
                return "accepting a suggestion was not recorded by IntelliCode";
            }

            // Project symbols come from the index, and signature help knows the helper.
            // The definition stays in the buffer: the flush replaces the file's index entry, and the background index refresh races with it.
            CodeEditor.Text = "int helper_sum(int a, int b) { return a + b; }\nint x = helper_sum(1, ";
            CodeEditor.CaretOffset = CodeEditor.Text.Length;
            _assistFileDirty = true;
            FlushCurrentFileToIndex();
            var info = _assistEngine.Signature(CodeEditor.Text, CodeEditor.CaretOffset);
            if (info is null || info.Symbol.Name != "helper_sum" || info.ActiveParameter != 1)
            {
                return "signature help did not find helper_sum(int a, int b) with the second parameter active";
            }

            UpdateSignatureHelp();
            if (_signaturePopup?.Child is null)
            {
                return "the signature popup was not created";
            }

            HideSignature();

            CodeEditor.Text = "void g(void) { ParamText";
            CodeEditor.CaretOffset = CodeEditor.Text.Length;
            ShowToolboxReference();
            if (!StatusText.Text.Contains("[trap 0xA98B]", StringComparison.Ordinal))
            {
                return $"F1 reference showed '{StatusText.Text}'";
            }

            // The AI parts: ghost text generator installed, menu built, result window reviewable.
            if (!CodeEditor.TextArea.TextView.ElementGenerators.Contains(_ghost) || CodeEditor.ContextMenu is null ||
                CodeEditor.ContextMenu.Items.OfType<MenuItem>().All(item => item.Header as string != "AI code helpers"))
            {
                return "the AI code helper menu or ghost text is not installed";
            }

            var review = new AiResultWindow("Refactor", "test", "sent text", "a\nb\nc\n", "a\nB\nc\n", string.Empty, null);
            if (!review.HasDiff || review.HunkCount != 1)
            {
                return "the AI result window did not build the diff";
            }

            return null;
        }
        finally
        {
            _completionWindow?.Close();
            HideSignature();
            _toolbox = saved;
            _settings = savedSettings;
            _assistProjectKey = savedKey;
            _intelliStore = null;
            _assistIndex.Clear();
            _assistFileDirty = true;
            RefreshExternalSymbols();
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
