using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.App;

/// <summary>Tracker pattern grid: keyboard piano entry, per-row effect column, selection/clipboard/transpose, mute/solo, playhead, undo/redo.</summary>
public partial class MainWindow
{
    private const int SoundSegments = 5; // note, instrument, volume, effect letter, parameter

    private Border? _sHost;
    private Grid? _sGrid;
    private TextBlock[][][]? _sSeg;
    private Border[][]? _sCell;
    private TextBlock[]? _sRowLabels;
    private int _sRow, _sChan, _sField, _sNibble, _sOctave = 4, _sAnchorRow, _sAnchorChan, _sPlayRow = -1;
    private readonly Stack<string> _sUndo = new();
    private readonly Stack<string> _sRedo = new();
    private List<List<SoundNote>>? _sClip;

    private static readonly Brush CursorBrush = Freeze(new SolidColorBrush(Color.FromArgb(0xCC, 0xFF, 0xB0, 0x00)));
    private static readonly Brush SelectionBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x66, 0x3A, 0x7B, 0xD5)));
    private static readonly Brush PlayheadBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x55, 0x00, 0xC0, 0x40)));
    private static readonly Brush BeatBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x18, 0x80, 0x80, 0x80)));
    private static readonly FontFamily SoundMono = new("Consolas");

    private static Brush Freeze(SolidColorBrush brush) { brush.Freeze(); return brush; }

    private static readonly Dictionary<Key, int> PianoKeys = new()
    {
        [Key.Z] = 0, [Key.S] = 1, [Key.X] = 2, [Key.D] = 3, [Key.C] = 4, [Key.V] = 5, [Key.G] = 6, [Key.B] = 7, [Key.H] = 8, [Key.N] = 9, [Key.J] = 10, [Key.M] = 11,
        [Key.OemComma] = 12, [Key.L] = 13, [Key.OemPeriod] = 14, [Key.OemSemicolon] = 15, [Key.OemQuestion] = 16,
        [Key.Q] = 12, [Key.D2] = 13, [Key.W] = 14, [Key.D3] = 15, [Key.E] = 16, [Key.R] = 17, [Key.D5] = 18, [Key.T] = 19, [Key.D6] = 20, [Key.Y] = 21, [Key.D7] = 22, [Key.U] = 23,
        [Key.I] = 24, [Key.D9] = 25, [Key.O] = 26, [Key.D0] = 27, [Key.P] = 28,
    };

    private void InitializeSoundGrid()
    {
        _sGrid = new Grid { Margin = new Thickness(8), Background = Brushes.Transparent };
        _sHost = new Border
        {
            Focusable = true,
            BorderThickness = new Thickness(1),
            Child = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _sGrid, Focusable = false },
        };
        _sHost.SetResourceReference(Border.BorderBrushProperty, "Theme.Border");
        _sHost.PreviewKeyDown += SoundGrid_PreviewKeyDown;
        _sHost.GotKeyboardFocus += (_, _) => UpdateSoundHighlights();
        _sHost.LostKeyboardFocus += (_, _) => UpdateSoundHighlights();
        _sHost.MouseLeftButtonDown += (_, _) => _sHost.Focus();
    }

    private UIElement SoundGridHost() => _sHost!;

    private SoundPattern? CurrentSoundPattern() =>
        _soundPatternBox is { SelectedIndex: >= 0 } box && box.SelectedIndex < _sound.Patterns.Count ? _sound.Patterns[box.SelectedIndex] : null;

    private int SoundGridCellCount() => _sCell?.Sum(r => r.Length) ?? 0;

    // ---------------------------------------------------------------- grid construction

    private void BuildSoundGrid()
    {
        var grid = _sGrid!;
        grid.Children.Clear();
        grid.RowDefinitions.Clear();
        grid.ColumnDefinitions.Clear();
        _sSeg = null; _sCell = null; _sRowLabels = null;
        var pattern = CurrentSoundPattern();
        if (pattern is null) { return; }
        _sRow = Math.Clamp(_sRow, 0, pattern.Rows - 1);
        _sChan = Math.Clamp(_sChan, 0, pattern.Channels.Count - 1);

        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var c = 0; c < pattern.Channels.Count; c++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2) };
            header.Children.Add(new TextBlock { Text = $"Ch{c + 1} ", FontFamily = SoundMono, VerticalAlignment = VerticalAlignment.Center });
            var channel = c;
            var mute = new CheckBox { Content = "M", IsChecked = _sound.MutedChannels.Contains(c), ToolTip = "Mute channel", Margin = new Thickness(2, 0, 2, 0) };
            mute.Click += (_, _) => { ToggleChannel(_sound.MutedChannels, channel, mute.IsChecked == true); };
            var solo = new CheckBox { Content = "S", IsChecked = _sound.SoloChannels.Contains(c), ToolTip = "Solo channel", Margin = new Thickness(2, 0, 2, 0) };
            solo.Click += (_, _) => { ToggleChannel(_sound.SoloChannels, channel, solo.IsChecked == true); };
            header.Children.Add(mute);
            header.Children.Add(solo);
            Grid.SetRow(header, 0);
            Grid.SetColumn(header, c + 1);
            grid.Children.Add(header);
        }

        _sSeg = new TextBlock[pattern.Rows][][];
        _sCell = new Border[pattern.Rows][];
        _sRowLabels = new TextBlock[pattern.Rows];
        for (var r = 0; r < pattern.Rows; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var label = new TextBlock { Text = r.ToString("X2", CultureInfo.InvariantCulture), Margin = new Thickness(2, 0, 6, 0), FontFamily = SoundMono };
            Grid.SetRow(label, r + 1);
            grid.Children.Add(label);
            _sRowLabels[r] = label;
            _sSeg[r] = new TextBlock[pattern.Channels.Count][];
            _sCell[r] = new Border[pattern.Channels.Count];
            for (var c = 0; c < pattern.Channels.Count; c++)
            {
                var row = r;
                var chan = c;
                var panel = new StackPanel { Orientation = Orientation.Horizontal };
                var segs = new TextBlock[SoundSegments];
                for (var s = 0; s < SoundSegments; s++)
                {
                    segs[s] = new TextBlock { FontFamily = SoundMono, Margin = new Thickness(s == 0 ? 2 : 4, 0, 0, 0), Padding = new Thickness(1, 0, 1, 0) };
                    var segment = s;
                    segs[s].MouseLeftButtonDown += (_, e) => { _sRow = row; _sChan = chan; _sField = segment; _sNibble = 0; _sAnchorRow = row; _sAnchorChan = chan; UpdateSoundHighlights(); _sHost!.Focus(); e.Handled = true; };
                    panel.Children.Add(segs[s]);
                }

                var border = new Border { Child = panel, Margin = new Thickness(1, 0, 1, 0) };
                Grid.SetRow(border, r + 1);
                Grid.SetColumn(border, c + 1);
                grid.Children.Add(border);
                _sSeg[r][c] = segs;
                _sCell[r][c] = border;
                UpdateCellText(pattern, r, c);
            }
        }

        UpdateSoundHighlights();
    }

    private void ToggleChannel(List<int> list, int channel, bool on)
    {
        PushSoundUndo();
        list.Remove(channel);
        if (on) { list.Add(channel); }
    }

    private static string SoundInsText(SoundNote n) => n.Pitch >= 0 ? n.Instrument.ToString("X2", CultureInfo.InvariantCulture) : "--";

    private void UpdateCellText(SoundPattern pattern, int r, int c)
    {
        var n = pattern.Channels[c][r];
        var segs = _sSeg![r][c];
        segs[0].Text = n.Pitch switch { SoundNote.Empty => "---", SoundNote.Off => "OFF", _ => SoundTables.NoteName(n.Pitch) };
        segs[1].Text = SoundInsText(n);
        segs[2].Text = n.Pitch >= 0 ? n.Volume.ToString("X", CultureInfo.InvariantCulture) : "-";
        segs[3].Text = n.Effect < 0 ? "-" : SoundFx.Letter(n.Effect).ToString();
        segs[4].Text = n.Effect < 0 ? "--" : n.Param.ToString("X2", CultureInfo.InvariantCulture);
    }

    private (int R1, int R2, int C1, int C2) SoundSelection() =>
        (Math.Min(_sRow, _sAnchorRow), Math.Max(_sRow, _sAnchorRow), Math.Min(_sChan, _sAnchorChan), Math.Max(_sChan, _sAnchorChan));

    private void UpdateSoundHighlights()
    {
        if (_sCell is null || _sSeg is null) { return; }
        var (r1, r2, c1, c2) = SoundSelection();
        var focused = _sHost?.IsKeyboardFocusWithin == true;
        for (var r = 0; r < _sCell.Length; r++)
        {
            _sRowLabels![r].Background = r == _sPlayRow ? PlayheadBrush : r % 4 == 0 ? BeatBrush : Brushes.Transparent;
            for (var c = 0; c < _sCell[r].Length; c++)
            {
                var inSelection = r >= r1 && r <= r2 && c >= c1 && c <= c2 && (r1 != r2 || c1 != c2);
                _sCell[r][c].Background = inSelection ? SelectionBrush : r == _sPlayRow ? PlayheadBrush : r % 4 == 0 ? BeatBrush : Brushes.Transparent;
                for (var s = 0; s < SoundSegments; s++)
                {
                    _sSeg[r][c][s].Background = r == _sRow && c == _sChan && s == _sField ? (focused ? CursorBrush : SelectionBrush) : Brushes.Transparent;
                }
            }
        }
    }

    private void SetSoundPlayhead(int row)
    {
        if (_sPlayRow == row) { return; }
        _sPlayRow = row;
        UpdateSoundHighlights();
    }

    // ---------------------------------------------------------------- undo / redo

    private void PushSoundUndo()
    {
        _sUndo.Push(_sound.ToJson());
        _sRedo.Clear();
        if (_sUndo.Count > 80)
        {
            var keep = _sUndo.Reverse().Skip(_sUndo.Count - 80).Reverse().ToArray();
            _sUndo.Clear();
            foreach (var item in keep.Reverse()) { _sUndo.Push(item); }
        }
    }

    private void SoundUndo()
    {
        if (_sUndo.Count == 0) { _soundStatus!.Text = "Nothing to undo."; return; }
        _sRedo.Push(_sound.ToJson());
        RestoreSound(_sUndo.Pop());
    }

    private void SoundRedo()
    {
        if (_sRedo.Count == 0) { _soundStatus!.Text = "Nothing to redo."; return; }
        _sUndo.Push(_sound.ToJson());
        RestoreSound(_sRedo.Pop());
    }

    private void RestoreSound(string json)
    {
        var pattern = Math.Max(0, _soundPatternBox!.SelectedIndex);
        _sound = SoundProject.FromJson(json);
        RefreshSoundLists(Math.Min(pattern, _sound.Patterns.Count - 1));
    }

    // ---------------------------------------------------------------- editing

    private void SoundTrackerSelfEdit()
    {
        var pattern = CurrentSoundPattern();
        if (pattern is null) { return; }
        _sRow = 0; _sChan = 0; _sField = 0;
        SetSoundNote(pattern, 12);
    }

    private void SetSoundNote(SoundPattern pattern, int offset)
    {
        PushSoundUndo();
        var pitch = Math.Clamp((_sOctave + 1) * 12 + offset, 0, 127);
        var instrument = Math.Clamp(_soundInstrumentBox!.SelectedIndex, 0, Math.Max(0, _sound.Instruments.Count - 1));
        var note = pattern.Channels[_sChan][_sRow];
        note.Pitch = pitch;
        note.Instrument = instrument;
        note.Volume = 15;
        UpdateCellText(pattern, _sRow, _sChan);
        PreviewNote(note);
    }

    private static int HexValue(Key key) => key switch
    {
        >= Key.D0 and <= Key.D9 => key - Key.D0,
        >= Key.NumPad0 and <= Key.NumPad9 => key - Key.NumPad0,
        >= Key.A and <= Key.F => 10 + key - Key.A,
        _ => -1,
    };

    private static char KeyChar(Key key) => key switch
    {
        >= Key.D0 and <= Key.D9 => (char)('0' + (key - Key.D0)),
        >= Key.A and <= Key.Z => (char)('A' + (key - Key.A)),
        Key.OemMinus or Key.Subtract => '-',
        _ => '\0',
    };

    private void MoveSoundCursor(int dRow, int dChan, int dField, bool extend)
    {
        var pattern = CurrentSoundPattern();
        if (pattern is null) { return; }
        _sNibble = 0;
        _sField += dField;
        if (_sField < 0) { _sField = SoundSegments - 1; dChan--; }
        else if (_sField >= SoundSegments) { _sField = 0; dChan++; }
        _sChan += dChan;
        if (_sChan < 0) { _sChan = pattern.Channels.Count - 1; }
        else if (_sChan >= pattern.Channels.Count) { _sChan = 0; }
        _sRow = Math.Clamp(_sRow + dRow, 0, pattern.Rows - 1);
        if (!extend) { _sAnchorRow = _sRow; _sAnchorChan = _sChan; }
        UpdateSoundHighlights();
    }

    private void ForEachSelected(SoundPattern pattern, Action<SoundNote> action)
    {
        var (r1, r2, c1, c2) = SoundSelection();
        for (var c = c1; c <= c2; c++)
        {
            for (var r = r1; r <= r2; r++) { action(pattern.Channels[c][r]); UpdateCellText(pattern, r, c); }
        }
    }

    private static void ClearNote(SoundNote n) { n.Pitch = SoundNote.Empty; n.Instrument = 0; n.Volume = 15; n.Effect = SoundFx.None; n.Param = 0; }

    private void SoundGrid_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var pattern = CurrentSoundPattern();
        if (pattern is null || _sSeg is null) { return; }
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        e.Handled = true;

        if (ctrl)
        {
            switch (key)
            {
                case Key.Home: SoundTransportRewind(); return;
                case Key.Z: SoundUndo(); return;
                case Key.Y: SoundRedo(); return;
                case Key.C: CopySoundSelection(pattern); return;
                case Key.X: CopySoundSelection(pattern); PushSoundUndo(); ForEachSelected(pattern, ClearNote); return;
                case Key.V: PasteSoundSelection(pattern); return;
                case Key.A: _sAnchorRow = 0; _sAnchorChan = 0; _sRow = pattern.Rows - 1; _sChan = pattern.Channels.Count - 1; UpdateSoundHighlights(); return;
                case Key.Up or Key.Down:
                    PushSoundUndo();
                    var step = (key == Key.Up ? 1 : -1) * (shift ? 12 : 1);
                    ForEachSelected(pattern, n => { if (n.Pitch >= 0) { n.Pitch = Math.Clamp(n.Pitch + step, 0, 127); } });
                    _soundStatus!.Text = $"Transposed {step:+0;-0} semitone(s).";
                    return;
            }
        }

        switch (key)
        {
            case Key.Up: MoveSoundCursor(-1, 0, 0, shift); return;
            case Key.Down: MoveSoundCursor(1, 0, 0, shift); return;
            case Key.Left: MoveSoundCursor(0, 0, -1, shift); return;
            case Key.Right: MoveSoundCursor(0, 0, 1, shift); return;
            case Key.Tab: MoveSoundCursor(0, shift ? -1 : 1, 0, false); _sField = 0; UpdateSoundHighlights(); return;
            case Key.PageUp: MoveSoundCursor(-16, 0, 0, shift); return;
            case Key.PageDown: MoveSoundCursor(16, 0, 0, shift); return;
            case Key.Home: MoveSoundCursor(-pattern.Rows, 0, 0, shift); return;
            case Key.End: MoveSoundCursor(pattern.Rows, 0, 0, shift); return;
            case >= Key.F1 and <= Key.F8: _sOctave = key - Key.F1; _soundStatus!.Text = $"Octave {_sOctave}"; return;
            case Key.Space: SoundTransportToggle(shift); return;
            case Key.Enter: PreviewNote(pattern.Channels[_sChan][_sRow]); return;
            case Key.Delete:
                PushSoundUndo();
                ForEachSelected(pattern, ClearNote);
                MoveSoundCursor(0, 0, 0, true);
                return;
            case Key.Back:
                PushSoundUndo();
                ClearNote(pattern.Channels[_sChan][_sRow]);
                UpdateCellText(pattern, _sRow, _sChan);
                MoveSoundCursor(-1, 0, 0, false);
                return;
        }

        var cell = pattern.Channels[_sChan][_sRow];
        switch (_sField)
        {
            case 0:
                if (PianoKeys.TryGetValue(key, out var offset) && !shift)
                {
                    SetSoundNote(pattern, offset);
                    MoveSoundCursor(1, 0, 0, false);
                    return;
                }

                if (key is Key.D1 or Key.OemTilde or Key.OemBackslash or Key.OemOpenBrackets)
                {
                    PushSoundUndo();
                    cell.Pitch = SoundNote.Off;
                    UpdateCellText(pattern, _sRow, _sChan);
                    MoveSoundCursor(1, 0, 0, false);
                    return;
                }

                break;
            case 1 or 2 or 4:
                var digit = HexValue(key);
                if (digit < 0) { break; }
                PushSoundUndo();
                if (_sField == 1)
                {
                    cell.Instrument = Math.Clamp(_sNibble == 0 ? digit : (cell.Instrument << 4 | digit) & 0xFF, 0, Math.Max(0, _sound.Instruments.Count - 1));
                    if (cell.Pitch < 0) { cell.Pitch = SoundNote.Empty; }
                }
                else if (_sField == 2) { cell.Volume = digit; }
                else
                {
                    if (cell.Effect < 0) { cell.Effect = SoundFx.Arpeggio; }
                    cell.Param = _sNibble == 0 ? digit : (cell.Param << 4 | digit) & 0xFF;
                }

                UpdateCellText(pattern, _sRow, _sChan);
                if (_sField != 2 && _sNibble == 0) { _sNibble = 1; UpdateSoundHighlights(); }
                else { MoveSoundCursor(1, 0, 0, false); }
                return;
            case 3:
                var ch = KeyChar(key);
                if (ch == '\0') { break; }
                var code = SoundFx.FromLetter(ch);
                if (code != SoundFx.None && !SoundFx.ForChip(SoundChipId).Contains(code)) { _soundStatus!.Text = $"Effect {ch} ({SoundFx.Name(code)}) is not implemented by {SoundChips.ById(SoundChipId)?.Name ?? "this chip"}."; return; }
                PushSoundUndo();
                cell.Effect = code;
                if (code == SoundFx.None) { cell.Param = 0; }
                UpdateCellText(pattern, _sRow, _sChan);
                if (code != SoundFx.None) { _sField = 4; _sNibble = 0; UpdateSoundHighlights(); }
                return;
        }

        e.Handled = false;
    }

    private void CopySoundSelection(SoundPattern pattern)
    {
        var (r1, r2, c1, c2) = SoundSelection();
        _sClip = [];
        for (var c = c1; c <= c2; c++)
        {
            var column = new List<SoundNote>();
            for (var r = r1; r <= r2; r++)
            {
                var n = pattern.Channels[c][r];
                column.Add(new SoundNote { Pitch = n.Pitch, Instrument = n.Instrument, Volume = n.Volume, Effect = n.Effect, Param = n.Param });
            }

            _sClip.Add(column);
        }

        _soundStatus!.Text = $"Copied {(c2 - c1 + 1) * (r2 - r1 + 1)} cell(s).";
    }

    private void PasteSoundSelection(SoundPattern pattern)
    {
        if (_sClip is null) { return; }
        PushSoundUndo();
        for (var c = 0; c < _sClip.Count && _sChan + c < pattern.Channels.Count; c++)
        {
            for (var r = 0; r < _sClip[c].Count && _sRow + r < pattern.Rows; r++)
            {
                var src = _sClip[c][r];
                var dst = pattern.Channels[_sChan + c][_sRow + r];
                dst.Pitch = src.Pitch; dst.Instrument = Math.Min(src.Instrument, Math.Max(0, _sound.Instruments.Count - 1)); dst.Volume = src.Volume; dst.Effect = src.Effect; dst.Param = src.Param;
                UpdateCellText(pattern, _sRow + r, _sChan + c);
            }
        }
    }
}
