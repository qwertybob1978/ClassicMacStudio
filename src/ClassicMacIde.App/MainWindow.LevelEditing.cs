using System.IO;
using System.Windows;
using System.Windows.Input;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

public partial class MainWindow
{
    private byte[] LevelLayer(bool create)
    {
        if (EditLayer == 1)
        {
            if (create && Level.Foreground.Length == 0) Level.Foreground = Enumerable.Repeat(byte.MaxValue, Level.Cells.Length).ToArray();
            return Level.Foreground;
        }
        if (EditLayer == 2)
        {
            if (create && Level.Collision.Length == 0) Level.Collision = new byte[Level.Cells.Length];
            return Level.Collision;
        }
        return Level.Cells;
    }

    private byte PaintValue() => EditLayer switch
    {
        1 when _strokeErase => 255,
        2 => _strokeErase ? (byte)0 : (byte)(LevelCollision)_levelCollision!.SelectedItem,
        _ => _strokeErase ? (byte)0 : (byte)_levelTiles!.Selected,
    };

    private int LevelIndex(Point cell) => (int)cell.Y * Level.Width + (int)cell.X;

    private void BeginLevelGesture(Point cell, MouseButton button, ModifierKeys modifiers)
    {
        _strokeBefore = null;
        if (button is not (MouseButton.Left or MouseButton.Right) || _levelLocks[EditLayer]) return;
        _strokeTool = modifiers.HasFlag(ModifierKeys.Alt) ? LevelTool.Eyedropper : (LevelTool)_levelTools!.SelectedItem;
        _strokeStart = _strokeLast = cell;
        _strokeErase = button == MouseButton.Right;
        _strokeReplace = modifiers.HasFlag(ModifierKeys.Control);
        if (EditLayer == 3)
        {
            var hit = Level.Objects.LastOrDefault(o => o.X == cell.X && o.Y == cell.Y);
            if (_strokeTool is LevelTool.Select or LevelTool.Eyedropper)
            {
                _levelObjects!.SelectedItem = hit;
                return;
            }
            var before = Level.ToJson();
            if (_strokeErase)
            {
                if (hit is not null && !IsPilot(Level)) Level.Objects.Remove(hit);
            }
            else if (_levelObjects!.SelectedItem is LevelObject selected)
            {
                if (hit is not null && hit != selected) return;
                var moved = selected with { X = (int)cell.X, Y = (int)cell.Y };
                Level.Objects[Level.Objects.IndexOf(selected)] = moved;
                CommitLevelEdit(before);
                _levelObjects.SelectedItem = moved;
                return;
            }
            else if (!IsPilot(Level)) EditLevelObject(cell);
            CommitLevelEdit(before);
            return;
        }
        if (_strokeTool == LevelTool.Eyedropper)
        {
            var layer = LevelLayer(false);
            if (layer.Length != 0)
            {
                var value = layer[LevelIndex(cell)];
                if (EditLayer == 2)
                {
                    if (Enum.IsDefined((LevelCollision)value)) _levelCollision!.SelectedItem = (LevelCollision)value;
                }
                else if (value < Level.Tiles.Count) _levelTiles!.Select(value);
            }
            return;
        }
        if (_strokeTool == LevelTool.Stamp)
        {
            PasteLevelCells(cell);
            return;
        }
        if (_strokeTool == LevelTool.Move && (LevelView.Selection is not Rect selectedCells || !selectedCells.Contains(cell))) return;
        _strokeBefore = Level.ToJson();
        if (_strokeTool == LevelTool.Select)
        {
            LevelView.Selection = CellRectangle(cell, cell);
            LevelView.InvalidateVisual();
            return;
        }
        if (EditLayer == 1 && !_strokeErase && _levelTiles!.Selected == 255)
        {
            _strokeBefore = null;
            _levelStatus!.Text = "Foreground tile 255 is reserved for empty cells.";
            return;
        }
        if (_strokeTool is LevelTool.Pencil or LevelTool.Fill)
        {
            var layer = LevelLayer(true);
            var value = PaintValue();
            var index = LevelIndex(cell);
            if (_strokeReplace)
            {
                var old = layer[index];
                for (var i = 0; i < layer.Length; i++)
                    if (layer[i] == old) layer[i] = value;
            }
            else if (_strokeTool == LevelTool.Fill) FloodLayer(layer, index, value);
            else layer[index] = value;
            RedrawLevel();
        }
    }

    private void DragLevelGesture(Point cell)
    {
        if (_strokeBefore is null) return;
        var end = Constraint(cell);
        switch (_strokeTool)
        {
            case LevelTool.Pencil when !_strokeReplace:
                PaintLine(LevelLayer(true), _strokeLast, cell, PaintValue());
                break;
            case LevelTool.Line:
            case LevelTool.Rectangle:
            case LevelTool.FilledRectangle:
                LevelView.Preview = CellRectangle(_strokeStart, end);
                break;
            case LevelTool.Move when LevelView.Selection is Rect selected:
                LevelView.Preview = MoveDestination(selected, cell);
                break;
            case LevelTool.Select:
                LevelView.Selection = CellRectangle(_strokeStart, end);
                break;
        }
        _strokeLast = cell;
        RedrawLevel();
    }

    private void EndLevelGesture(Point cell)
    {
        if (_strokeBefore is not { } before) return;
        DragLevelGesture(cell);
        var end = Constraint(cell);
        if (_strokeTool == LevelTool.Line) PaintLine(LevelLayer(true), _strokeStart, end, PaintValue());
        if (_strokeTool is LevelTool.Rectangle or LevelTool.FilledRectangle)
        {
            var target = LevelLayer(true);
            var rect = CellRectangle(_strokeStart, end);
            var value = PaintValue();
            for (var y = (int)rect.Top; y < rect.Bottom; y++)
            for (var x = (int)rect.Left; x < rect.Right; x++)
                if (_strokeTool == LevelTool.FilledRectangle || x == rect.Left || x + 1 == rect.Right || y == rect.Top || y + 1 == rect.Bottom)
                    target[y * Level.Width + x] = value;
        }
        if (_strokeTool == LevelTool.Move && LevelView.Selection is Rect selected && LevelLayer(false).Length != 0)
        {
            var destination = MoveDestination(selected, cell);
            CopyLevelCells();
            ClearSelection(selected);
            LevelView.Selection = destination;
            PasteLevelCells(destination.TopLeft, commit: false);
        }
        _strokeBefore = null;
        LevelView.Preview = null;
        CommitLevelEdit(before);
        RedrawLevel();
    }

    private Point Constraint(Point end)
    {
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) return end;
        var delta = end - _strokeStart;
        if (_strokeTool == LevelTool.Line)
            return Math.Abs(delta.X) > Math.Abs(delta.Y) ? new Point(end.X, _strokeStart.Y) : new Point(_strokeStart.X, end.Y);
        var side = Math.Min(Math.Abs(delta.X), Math.Abs(delta.Y));
        return _strokeStart + new Vector(side * Math.Sign(delta.X), side * Math.Sign(delta.Y));
    }

    private static Rect CellRectangle(Point start, Point end) => new(Math.Min(start.X, end.X), Math.Min(start.Y, end.Y),
        Math.Abs(start.X - end.X) + 1, Math.Abs(start.Y - end.Y) + 1);

    private void PaintLine(byte[] layer, Point from, Point to, byte value)
    {
        var x = (int)from.X;
        var y = (int)from.Y;
        var endX = (int)to.X;
        var endY = (int)to.Y;
        var dx = Math.Abs(endX - x);
        var dy = -Math.Abs(endY - y);
        var error = dx + dy;
        while (true)
        {
            layer[y * Level.Width + x] = value;
            if (x == endX && y == endY) break;
            var step = 2 * error;
            if (step >= dy) { error += dy; x += Math.Sign(endX - x); }
            if (step <= dx) { error += dx; y += Math.Sign(endY - y); }
        }
    }

    private void FloodLayer(byte[] layer, int index, byte value)
    {
        var old = layer[index];
        if (old == value) return;
        var queue = new Queue<int>();
        Visit(index);
        while (queue.TryDequeue(out var cell))
        {
            if (cell % Level.Width > 0) Visit(cell - 1);
            if (cell % Level.Width + 1 < Level.Width) Visit(cell + 1);
            if (cell >= Level.Width) Visit(cell - Level.Width);
            if (cell + Level.Width < layer.Length) Visit(cell + Level.Width);
        }

        void Visit(int cell)
        {
            if (layer[cell] != old) return;
            layer[cell] = value;
            queue.Enqueue(cell);
        }
    }

    private int _clipboardLayer;
    private void CopyLevelCells()
    {
        if (LevelView.Selection is not Rect rect || EditLayer >= 3 || LevelLayer(false) is not { Length: > 0 } source) return;
        _clipboardLayer = EditLayer;
        _clipboardWidth = (int)rect.Width;
        _levelClipboard = new byte[_clipboardWidth * (int)rect.Height];
        for (var y = 0; y < rect.Height; y++)
            Array.Copy(source, ((int)rect.Y + y) * Level.Width + (int)rect.X, _levelClipboard, y * _clipboardWidth, _clipboardWidth);
    }

    private Rect MoveDestination(Rect selection, Point cell) => new(
        Math.Clamp(selection.Left + cell.X - _strokeStart.X, 0, Level.Width - selection.Width),
        Math.Clamp(selection.Top + cell.Y - _strokeStart.Y, 0, Level.Height - selection.Height),
        selection.Width, selection.Height);

    private void CutLevelCells()
    {
        if (LevelView.Selection is not Rect selection || EditLayer >= 3 || _levelLocks[EditLayer] ||
            LevelLayer(false).Length == 0) return;
        var before = Level.ToJson();
        CopyLevelCells();
        ClearSelection(selection);
        CommitLevelEdit(before);
    }

    private void ClearSelection(Rect selection)
    {
        var layer = LevelLayer(false);
        for (var y = (int)selection.Top; y < selection.Bottom; y++)
            Array.Fill(layer, EditLayer == 1 ? byte.MaxValue : (byte)0, y * Level.Width + (int)selection.Left, (int)selection.Width);
    }

    private void TransformLevelSelection(bool rotate)
    {
        if (LevelView.Selection is not Rect selection || EditLayer >= 3 || _levelLocks[EditLayer] ||
            LevelLayer(false).Length == 0) return;
        CopyLevelCells();
        var original = _levelClipboard!;
        var w = _clipboardWidth;
        var h = original.Length / w;
        if (rotate && (selection.X + h > Level.Width || selection.Y + w > Level.Height)) return;
        var before = Level.ToJson();
        ClearSelection(selection);
        _levelClipboard = new byte[original.Length];
        _clipboardWidth = rotate ? h : w;
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
            _levelClipboard[rotate ? x * h + h - 1 - y : y * w + w - 1 - x] = original[y * w + x];
        if (rotate) LevelView.Selection = new Rect(selection.X, selection.Y, h, w);
        PasteLevelCells(selection.TopLeft, commit: false);
        CommitLevelEdit(before);
    }

    private void PasteLevelCells(Point? position = null, bool commit = true)
    {
        if (_levelClipboard is null || _clipboardLayer != EditLayer || _levelLocks[EditLayer]) return;
        var before = commit ? Level.ToJson() : null;
        var at = position ?? LevelView.Selection?.TopLeft ?? new Point();
        var layer = LevelLayer(true);
        var count = Math.Min(_clipboardWidth, Level.Width - (int)at.X);
        for (var y = 0; y < _levelClipboard.Length / _clipboardWidth && y + at.Y < Level.Height; y++)
        for (var x = 0; x < count; x++)
        {
            var value = _levelClipboard[y * _clipboardWidth + x];
            if (EditLayer == 2 || value < Level.Tiles.Count || EditLayer == 1 && value == 255)
                layer[((int)at.Y + y) * Level.Width + (int)at.X + x] = value;
        }
        if (before is not null) CommitLevelEdit(before);
    }

    private void LevelKeys(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            switch (e.Key)
            {
                case Key.C: CopyLevelCells(); break;
                case Key.X: CutLevelCells(); break;
                case Key.V: PasteLevelCells(); break;
                case Key.Z: LevelHistory(false); break;
                case Key.Y: LevelHistory(true); break;
                default: return;
            }
        }
        else if (e.Key is >= Key.D1 and <= Key.D9)
            _levelTiles!.Select(Math.Min(Level.Tiles.Count - 1, e.Key - Key.D1));
        else return;
        e.Handled = true;
    }

    private void RedrawLevel()
    {
        LevelView.InvalidateVisual();
        _levelMini!.InvalidateVisual();
    }

    private void CommitLevelEdit(string before)
    {
        if (before == Level.ToJson()) return;
        _activeLevel.Undo.Push(before);
        _activeLevel.Redo.Clear();
        if (!_levelFiles.Contains(_activeLevel))
        {
            _levelFiles.Add(_activeLevel);
            _levelList!.ItemsSource = _levelFiles.ToArray();
            _levelList.SelectedItem = _activeLevel;
        }
        _levelObjects!.ItemsSource = Level.Objects.ToArray();
        RedrawLevel();
        UpdateLevelStatus();
        RefreshWorkspaceDirty();
    }

    private void LevelHistory(bool redo)
    {
        var from = redo ? _activeLevel.Redo : _activeLevel.Undo;
        var to = redo ? _activeLevel.Undo : _activeLevel.Redo;
        if (from.Count == 0) return;
        to.Push(Level.ToJson());
        _activeLevel.Document = LevelDocument.FromJson(from.Pop());
        LevelView.Selection = null;
        _levelObjects!.ItemsSource = Level.Objects.ToArray();
        RefreshLevelArt();
        UpdateLevelStatus();
        RefreshWorkspaceDirty();
    }

    private IEnumerable<OpenLevelFile> LevelsUsingArt() => _levelFiles.Where(item =>
        string.IsNullOrEmpty(item.Document.TileSet) ||
        string.Equals(item.Document.TileSet, Path.GetFileName(_loadedSpritesPath), StringComparison.OrdinalIgnoreCase));

    partial void AddLevelTileUsage(int index, ref int count)
    {
        foreach (var item in LevelsUsingArt())
        {
            var level = item.Document;
            count += level.Cells.Count(id => level.Tiles[id].Art == index);
            count += level.Foreground.Count(id => id < level.Tiles.Count && id != 255 && level.Tiles[id].Art == index);
        }
    }

    partial void CaptureLevelArtState(ref object? snapshot) =>
        snapshot = LevelsUsingArt().ToDictionary(item => item, item => item.Document.Tiles.Select(tile => tile.Art).ToArray());

    partial void RestoreLevelArtState(object? snapshot)
    {
        if (snapshot is not Dictionary<OpenLevelFile, int[]> art) return;
        foreach (var (item, indexes) in art)
            for (var i = 0; i < Math.Min(item.Document.Tiles.Count, indexes.Length); i++)
                item.Document.Tiles[i] = item.Document.Tiles[i] with { Art = indexes[i] };
    }

    partial void RemapLevelTiles(int[] map)
    {
        foreach (var item in LevelsUsingArt())
        {
            item.Document.RemapArt(map);
            // History stores complete documents. Apply the same remapping to earlier tile references.
            RemapHistory(item.Undo);
            RemapHistory(item.Redo);
        }

        void RemapHistory(Stack<string> history)
        {
            var entries = history.Reverse().Select(json =>
            {
                var doc = LevelDocument.FromJson(json);
                doc.RemapArt(map);
                return doc.ToJson();
            }).ToArray();
            history.Clear();
            foreach (var entry in entries) history.Push(entry);
        }
    }

    partial void LoadWorkspaceLevels(IEnumerable<string> paths, List<string> errors)
    {
        _levelFiles.Clear();
        _deletedLevels.Clear();
        foreach (var path in paths.Where(p => p.EndsWith(LevelDocument.FileExtension, StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                var doc = LevelDocument.Load(path);
                var faults = doc.Validate(checkReachability: false);
                if (faults.Count != 0) throw new InvalidDataException(string.Join(" ", faults));
                _levelFiles.Add(new(path, doc, doc.ToJson()));
            }
            catch (Exception error) when (AssetFileError(error)) { errors.Add($"{Path.GetFileName(path)}: {error.Message}"); }
        }
        _levelFiles.Sort((left, right) => left.Document.Order.CompareTo(right.Document.Order));
        if (_levelTab is not null) ListLevels(_levelFiles.FirstOrDefault() ?? new(null, LevelDocument.Sample(), null));
    }

    private string? LevelPath(OpenLevelFile item)
    {
        if (item.Path is { } path && IsWorkspaceFile(path)) return path;
        return AssetsDirectory is { } assets ? Path.Combine(assets, "levels", item.Document.Name + LevelDocument.FileExtension) : null;
    }

    partial void CollectLevelWrites(Dictionary<string, string> writes)
    {
        foreach (var item in _levelFiles)
        {
            var json = item.Document.ToJson();
            if (item.Saved != json && LevelPath(item) is { } path) writes[path] = json;
        }
    }

    partial void MarkWorkspaceLevelsSaved()
    {
        foreach (var item in _levelFiles)
        {
            item.Path = LevelPath(item);
            item.Saved = item.Document.ToJson();
        }
        _deletedLevels.Clear();
    }

    partial void ExportWorkspaceHeaders(string project, IEnumerable<string> modified)
    {
        var source = Path.Combine(project, ProjectSourceFolder);
        LevelProjectAssets.Refresh(project, ProjectSourceFolder, _platform.Id);
        ClassicMacIde.Core.Platforms.Source.SplitScreenProject.Refresh(project, ProjectSourceFolder);
        // Atari 8-bit, Spectrum and VIC-20: art, tables, rules, map, sound and track; art outside the machine's limits is reported.
        ClassicMacIde.Core.Platforms.Source.ClassicGameAssets.Refresh(project, ProjectSourceFolder, _platform.Id);
        foreach (var path in modified.Where(p => p.EndsWith(".cmdata", StringComparison.OrdinalIgnoreCase)))
        {
            var stem = Path.GetFileNameWithoutExtension(path);
            var header = Path.Combine(source, stem + "_data.h");
            if (stem != "depot" && File.Exists(header))
                MacProjectSourceWriter.WriteIfChanged(header, ClassicMacIde.Core.Data.DataTableExporters.ToC(ClassicMacIde.Core.Data.DataSet.Load(path)));
        }
    }
}
