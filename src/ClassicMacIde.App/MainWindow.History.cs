using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using ClassicMacIde.Core;

namespace ClassicMacIde.App;

/// <summary>Designer undo/redo (workstream W0, stage F2).</summary>
public partial class MainWindow
{
    private DesignerHistory? _history;

    private DesignerSnapshot CaptureSnapshot() =>
        new(
            FormTitle.Text,
            _formTypeName,
            _formProperties,
            _controls.Select(control => control.Model),
            _nonVisualComponents,
            _applicationInfo);

    /// <summary>Starts a fresh history from the current state.</summary>
    private void ResetHistory()
    {
        if (_history is null)
        {
            _history = new DesignerHistory(CaptureSnapshot());
        }
        else
        {
            _history.Reset(CaptureSnapshot());
        }

        UpdateHistoryMenu();
    }

    /// <summary>Records the current state after an edit.</summary>
    private void RecordHistory(string coalesceKey)
    {
        if (_history is null)
        {
            ResetHistory();
            return;
        }

        _history.Record(CaptureSnapshot(), coalesceKey);
        UpdateHistoryMenu();
    }

    private void UpdateHistoryMenu()
    {
        UndoMenuItem.IsEnabled = _history?.CanUndo == true;
        RedoMenuItem.IsEnabled = _history?.CanRedo == true;
    }

    private void Undo_Click(object sender, RoutedEventArgs e) => UndoDesigner();

    private void Redo_Click(object sender, RoutedEventArgs e) => RedoDesigner();

    private void UndoDesigner()
    {
        if (_history?.CanUndo != true)
        {
            return;
        }

        RestoreSnapshot(_history.Undo());
        RequestLiveNativeRender();
        StatusText.Text = "Undo.";
    }

    private void RedoDesigner()
    {
        if (_history?.CanRedo != true)
        {
            return;
        }

        RestoreSnapshot(_history.Redo());
        RequestLiveNativeRender();
        StatusText.Text = "Redo.";
    }

    /// <summary>
    /// Rebuilds the designer surface from a snapshot. Unlike
    /// <see cref="ApplyProject"/>, this leaves the open code file alone.
    /// </summary>
    private void RestoreSnapshot(
        DesignerSnapshot snapshot,
        IReadOnlyList<string>? selectIds = null)
    {
        var selection = selectIds?.ToArray() ?? _selectedControlIds.ToArray();
        _loadingProject = true;
        try
        {
            _controls.Clear();
            _nonVisualComponents.Clear();
            FormCanvas.Children.Clear();
            _resizeHandles.Clear();
            _gripCanvases.Clear();
            _resizeGrips.Clear();
            _lineEndpointGrips.Clear();
            _graphicLinePaths.Clear();
            _selectedControlIds.Clear();
            _selectedControlId = null;
            _selectedNonVisualComponentId = null;
            _resizingControlId = null;
            _dragOrigins.Clear();

            FormTitle.Text = snapshot.FormTitle;
            FormTitleEditor.Text = snapshot.FormTitle;
            _formProperties = snapshot.FormProperties;
            _applicationInfo = snapshot.ApplicationInfo;
            foreach (var model in snapshot.Controls)
            {
                var view = CreateWidgetView(
                    model,
                    _widgetRegistry.GetRequired(model.WidgetTypeId));
                AttachWidgetInput(model.Id, view);
                Canvas.SetLeft(view, model.X);
                Canvas.SetTop(view, model.Y);
                _controls.Add((model, view));
                FormCanvas.Children.Add(view);
            }

            _nonVisualComponents.AddRange(snapshot.Components);
            RefreshNonVisualComponentTray();
            UpdateFormPreview();
            RefreshFormPropertiesInspector();
            RefreshApplicationInfoInspector();
        }
        finally
        {
            _loadingProject = false;
        }

        foreach (var id in selection.Where(id =>
            _controls.Any(control => control.Model.Id == id)))
        {
            SelectControl(id, toggleSelection: _selectedControlIds.Count > 0);
        }

        if (_selectedControlIds.Count == 0)
        {
            RefreshPropertyInspector(null);
        }

        RefreshMenuBarPreview();
        UpdateSelectionVisuals();
        UpdateBuildRunAvailability();
        MarkProjectDirty(record: false);
        UpdateHistoryMenu();
    }

    /// <summary>Handles Ctrl+Z / Ctrl+Y unless a text editor owns the key.</summary>
    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F1 && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            ContextHelp_Executed();
            return;
        }

        if (TryHandleEditKey(e))
        {
            return;
        }

        if (Keyboard.Modifiers != ModifierKeys.Control &&
            Keyboard.Modifiers != (ModifierKeys.Control | ModifierKeys.Shift))
        {
            return;
        }

        var wantsUndo = e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control;
        var wantsRedo = e.Key == Key.Y ||
            (e.Key == Key.Z && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
        if (!wantsUndo && !wantsRedo)
        {
            return;
        }

        if (Keyboard.FocusedElement is TextBoxBase or
            ICSharpCode.AvalonEdit.Editing.TextArea or ComboBox)
        {
            return;
        }

        if (wantsUndo)
        {
            UndoDesigner();
        }
        else
        {
            RedoDesigner();
        }

        e.Handled = true;
    }

    /// <summary>
    /// Startup self-check used by <c>--smoke-test</c>: add a widget, undo,
    /// redo, undo, and confirm the control list follows. Returns null when
    /// everything behaved, otherwise a description of the failure. Leaves the
    /// design and the dirty flag as it found them.
    /// </summary>
    internal string? SelfTestHistory()
    {
        var wasDirty = _projectDirty;
        var before = _controls.Count;
        var idsBefore = _controls.Select(control => control.Model.Id).ToArray();

        AddWidgetAt("button", 24, 24);
        if (_controls.Count != before + 1)
        {
            return "adding a widget did not add a control";
        }

        if (_history?.CanUndo != true)
        {
            return "the add was not recorded in the history";
        }

        UndoDesigner();
        if (!_controls.Select(control => control.Model.Id).SequenceEqual(idsBefore))
        {
            return "undo did not restore the previous controls";
        }

        if (_history?.CanRedo != true)
        {
            return "undo did not enable redo";
        }

        RedoDesigner();
        if (_controls.Count != before + 1)
        {
            return "redo did not restore the added control";
        }

        UndoDesigner();
        if (_controls.Count != before)
        {
            return "second undo did not remove the control";
        }

        _projectDirty = wasDirty;
        UpdateWindowTitle();
        return null;
    }

    private string HistoryKey(string caller) =>
        $"{caller}:{_selectedControlId ?? string.Empty}";
}
