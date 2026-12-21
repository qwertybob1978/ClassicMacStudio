using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ClassicMacIde.Core;

namespace ClassicMacIde.App;

/// <summary>
/// Copy, cut, paste, duplicate, delete, select all, z-order, and the
/// component tree (W0 F3). Every structural change builds a new control list
/// and applies it through <see cref="RestoreSnapshot"/>, so it is undoable.
/// </summary>
public partial class MainWindow
{
    private const double PasteOffset = 8;
    private bool _syncingTree;

    private sealed record TreeEntry(string Id, string Display, bool IsComponent);

    private IReadOnlyList<DesignerControl> CurrentControls =>
        _controls.Select(control => control.Model).ToArray();

    private DesignerControl[] SelectedModels() =>
        _controls
            .Select(control => control.Model)
            .Where(model => _selectedControlIds.Contains(model.Id))
            .ToArray();

    /// <summary>
    /// Replaces the control list (undoable) and selects <paramref name="selectIds"/>.
    /// </summary>
    private void ApplyControlChange(
        IEnumerable<DesignerControl> controls,
        IReadOnlyList<string> selectIds,
        string historyKey)
    {
        var snapshot = new DesignerSnapshot(
            FormTitle.Text,
            _formTypeName,
            _formProperties,
            controls,
            _nonVisualComponents,
            _applicationInfo);
        RestoreSnapshot(snapshot, selectIds);
        // Pasting, deleting and reordering are discrete edits: never coalesce.
        RecordHistory(historyKey + ":" + Guid.NewGuid().ToString("N"));
    }

    private void Copy_Click(object sender, RoutedEventArgs e) => CopySelection();

    private void Cut_Click(object sender, RoutedEventArgs e)
    {
        if (CopySelection())
        {
            DeleteSelection();
        }
    }

    private void Paste_Click(object sender, RoutedEventArgs e) => PasteFromClipboard();

    private void Duplicate_Click(object sender, RoutedEventArgs e) => DuplicateSelection();

    private void Delete_Click(object sender, RoutedEventArgs e) => DeleteSelection();

    private void SelectAll_Click(object sender, RoutedEventArgs e) => SelectAllControls();

    private void ZOrder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string tag } &&
            Enum.TryParse<ZOrderMove>(tag, out var move))
        {
            ChangeZOrder(move);
        }
    }

    private bool CopySelection()
    {
        var selected = SelectedModels();
        if (selected.Length == 0)
        {
            StatusText.Text = "Select one or more components to copy.";
            return false;
        }

        try
        {
            Clipboard.SetText(DesignerClipboard.Serialize(selected));
            StatusText.Text = $"Copied {selected.Length} component(s).";
            return true;
        }
        catch (System.Runtime.InteropServices.ExternalException error)
        {
            StatusText.Text = $"Could not use the clipboard: {error.Message}";
            return false;
        }
    }

    private void PasteFromClipboard()
    {
        string? text;
        try
        {
            text = Clipboard.ContainsText() ? Clipboard.GetText() : null;
        }
        catch (System.Runtime.InteropServices.ExternalException error)
        {
            StatusText.Text = $"Could not use the clipboard: {error.Message}";
            return;
        }

        if (!DesignerClipboard.IsPayload(text))
        {
            StatusText.Text = "The clipboard does not contain ClassicMacStudio components.";
            return;
        }

        PasteControls(text!);
    }

    private void DuplicateSelection()
    {
        var selected = SelectedModels();
        if (selected.Length == 0)
        {
            StatusText.Text = "Select one or more components to duplicate.";
            return;
        }

        PasteControls(DesignerClipboard.Serialize(selected));
    }

    private void PasteControls(string payload)
    {
        try
        {
            var pasted = DesignerClipboard.Paste(
                payload,
                _controls.Select(control => control.Model.Id)
                    .Concat(_nonVisualComponents.Select(component => component.Id)),
                PasteOffset,
                FormCanvas.Width,
                FormCanvas.Height,
                _widgetRegistry);
            ApplyControlChange(
                CurrentControls.Concat(pasted),
                pasted.Select(control => control.Id).ToArray(),
                "paste");
            StatusText.Text = $"Pasted {pasted.Count} component(s).";
        }
        catch (Exception error) when (
            error is InvalidDataException or ArgumentException)
        {
            StatusText.Text = $"Could not paste: {error.Message}";
        }
    }

    private void DeleteSelection()
    {
        var selected = _selectedControlIds.ToHashSet(StringComparer.Ordinal);
        if (selected.Count == 0)
        {
            StatusText.Text = "Select one or more components to delete.";
            return;
        }

        ApplyControlChange(
            CurrentControls.Where(model => !selected.Contains(model.Id)),
            [],
            "delete");
        StatusText.Text = $"Deleted {selected.Count} component(s).";
    }

    private void SelectAllControls()
    {
        var ids = _controls.Select(control => control.Model.Id).ToArray();
        _selectedControlIds.Clear();
        _selectedControlId = null;
        foreach (var id in ids)
        {
            SelectControl(id, toggleSelection: _selectedControlIds.Count > 0);
        }

        if (ids.Length == 0)
        {
            ClearSelection();
        }
    }

    private void ChangeZOrder(ZOrderMove move)
    {
        if (_selectedControlIds.Count == 0)
        {
            StatusText.Text = "Select one or more components to reorder.";
            return;
        }

        var reordered = DesignerZOrder.Move(CurrentControls, _selectedControlIds, move);
        if (reordered.Select(c => c.Id).SequenceEqual(_controls.Select(c => c.Model.Id)))
        {
            return;
        }

        ApplyControlChange(reordered, _selectedControlIds.ToArray(), "zorder");
        StatusText.Text = move switch
        {
            ZOrderMove.BringToFront => "Brought to front.",
            ZOrderMove.SendToBack => "Sent to back.",
            ZOrderMove.Forward => "Brought forward.",
            _ => "Sent backward.",
        };
    }

    /// <summary>Returns a control ID that no control or component uses yet.</summary>
    private string CreateNextControlId(string widgetTypeId) =>
        DesignerClipboard.NextId(
            widgetTypeId + "-0",
            _controls.Select(control => control.Model.Id)
                .Concat(_nonVisualComponents.Select(component => component.Id)));

    /// <summary>Edit shortcuts. Text editors keep their own clipboard keys.</summary>
    private bool TryHandleEditKey(KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase or
            ICSharpCode.AvalonEdit.Editing.TextArea or ComboBox)
        {
            return false;
        }

        if (WorkspaceTabs.SelectedIndex != 0 &&
            WorkspaceTabs.SelectedItem is TabItem { Header: not "Designer" })
        {
            return false;
        }

        var ctrl = Keyboard.Modifiers == ModifierKeys.Control;
        if (e.Key == Key.Delete && Keyboard.Modifiers == ModifierKeys.None)
        {
            DeleteSelection();
        }
        else if (ctrl && e.Key == Key.C)
        {
            CopySelection();
        }
        else if (ctrl && e.Key == Key.X)
        {
            if (CopySelection())
            {
                DeleteSelection();
            }
        }
        else if (ctrl && e.Key == Key.V)
        {
            PasteFromClipboard();
        }
        else if (ctrl && e.Key == Key.D)
        {
            DuplicateSelection();
        }
        else if (ctrl && e.Key == Key.A)
        {
            SelectAllControls();
        }
        else
        {
            return false;
        }

        e.Handled = true;
        return true;
    }

    /// <summary>
    /// Startup self-check used by <c>--smoke-test</c>: add, duplicate, reorder
    /// and delete controls, then undo everything. Returns null on success.
    /// </summary>
    internal string? SelfTestEditing()
    {
        var wasDirty = _projectDirty;
        var baseline = _controls.Select(control => control.Model.Id).ToArray();
        var steps = 0;
        string? Fail(string message)
        {
            return message;
        }

        AddWidgetAt("button", 24, 24);
        steps++;
        var first = _selectedControlId;
        if (first is null || _controls.Count != baseline.Length + 1)
        {
            return Fail("add did not select the new control");
        }

        DuplicateSelection();
        steps++;
        if (_controls.Count != baseline.Length + 2 ||
            _selectedControlIds.Count != 1 ||
            _selectedControlId == first)
        {
            return Fail("duplicate did not add and select a copy");
        }

        var ids = _controls.Select(control => control.Model.Id).ToArray();
        if (ids.Distinct(StringComparer.OrdinalIgnoreCase).Count() != ids.Length)
        {
            return Fail("duplicate produced a duplicate ID");
        }

        var copy = _selectedControlId!;
        ChangeZOrder(ZOrderMove.SendToBack);
        steps++;
        if (_controls[0].Model.Id != copy)
        {
            return Fail("send to back did not move the control first");
        }

        // Deleting then adding must not reuse a live ID.
        _selectedControlIds.Clear();
        SelectControl(first);
        DeleteSelection();
        steps++;
        AddWidgetAt("button", 60, 60);
        steps++;
        ids = _controls.Select(control => control.Model.Id).ToArray();
        if (ids.Distinct(StringComparer.OrdinalIgnoreCase).Count() != ids.Length)
        {
            return Fail("add after delete reused an ID");
        }

        var treeCount = ComponentTreeList.Items.Count;
        if (treeCount != _controls.Count + _nonVisualComponents.Count)
        {
            return Fail($"component tree shows {treeCount} entries for " +
                $"{_controls.Count + _nonVisualComponents.Count} components");
        }

        for (var i = 0; i < steps; i++)
        {
            UndoDesigner();
        }

        if (!_controls.Select(control => control.Model.Id).SequenceEqual(baseline))
        {
            return Fail("undoing every edit did not restore the original controls");
        }

        _projectDirty = wasDirty;
        UpdateWindowTitle();
        return null;
    }

    // --- Component tree -------------------------------------------------

    private void RefreshComponentTree()
    {
        if (ComponentTreeList is null)
        {
            return;
        }

        _syncingTree = true;
        try
        {
            var entries = _controls
                .Select(control => new TreeEntry(
                    control.Model.Id,
                    $"{control.Model.Id}  ({control.Model.WidgetTypeId})",
                    IsComponent: false))
                .Reverse()
                .Concat(_nonVisualComponents.Select(component => new TreeEntry(
                    component.Id,
                    $"{component.Id}  ({component.ComponentTypeId})",
                    IsComponent: true)))
                .ToArray();
            ComponentTreeList.ItemsSource = entries;
            foreach (var entry in entries)
            {
                var selected = entry.IsComponent
                    ? entry.Id == _selectedNonVisualComponentId
                    : _selectedControlIds.Contains(entry.Id);
                if (selected)
                {
                    ComponentTreeList.SelectedItems.Add(entry);
                }
            }
        }
        finally
        {
            _syncingTree = false;
        }

        RefreshProjectTree();
    }

    private void ComponentTreeList_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (_syncingTree)
        {
            return;
        }

        var picked = ComponentTreeList.SelectedItems.OfType<TreeEntry>().ToArray();
        var component = picked.FirstOrDefault(entry => entry.IsComponent);
        if (component is not null && picked.Length == 1)
        {
            NonVisualComponentTray.SelectedItem = _nonVisualComponents.FirstOrDefault(
                item => item.Id == component.Id);
            return;
        }

        var ids = picked.Where(entry => !entry.IsComponent).Select(entry => entry.Id).ToArray();
        if (ids.Length == 0)
        {
            return;
        }

        _selectedControlIds.Clear();
        _selectedControlId = null;
        foreach (var id in ids)
        {
            SelectControl(id, toggleSelection: _selectedControlIds.Count > 0);
        }
    }
}
