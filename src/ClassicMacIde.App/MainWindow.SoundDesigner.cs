using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.App;

/// <summary>
/// The Music designer shell of the Sound editor: a document with Pattern / Piano roll / Waveform views, the contextual
/// "Music" ribbon tab, the Music Inspector, Instruments and Mixer panes (shown while the document is the active one) and the
/// MIDI keyboard input. The tracker grid is in MainWindow.SoundTracker.cs, the per-chip instrument editors in
/// MainWindow.SoundInstruments.cs, playback and files in MainWindow.Sound.cs.
/// </summary>
public partial class MainWindow
{
    private TabItem? _musicRibbonTab;
    private bool _musicActive;
    private TabControl? _soundViews;
    private Canvas? _waveCanvas;
    private Canvas? _rollCanvas;
    private Canvas? _envelopeCanvas;
    private TextBlock? _envelopeCaption;
    private TextBlock? _soundFxHelp;
    private WrapPanel? _mixerStrips;
    private Canvas? _pianoCanvas;
    private TextBlock? _pianoOctave;
    private CheckBox? _soundLoopBox;
    private CheckBox? _soundEntryBox;
    private ComboBox? _soundStepBox;
    private ComboBox? _midiScopeBox;
    private int _sStep = 1;
    private bool _sEntry = true;
    private bool _soundLastPatternOnly;
    private TextBlock[]? _sHeaders;

    // ---- MIDI
    private WinmmMidiInput? _midi;
    private MidiInputSettings _midiSettings = new();
    private readonly List<ComboBox> _midiDeviceBoxes = [];
    private readonly List<Ellipse> _midiLeds = [];
    private readonly List<Button> _midiRecButtons = [];
    private readonly List<TextBlock> _midiStatusTexts = [];
    private DispatcherTimer? _midiRescan;
    private DispatcherTimer? _midiLedTimer;
    private string _midiDeviceNames = string.Empty;
    private bool _midiUpdating;
    private readonly MidiStepEntry _midiStep = new();
    private MidiRecorder? _midiRecorder;
    private IReadOnlyList<SoundPattern>? _midiTakePatterns;
    private double _midiTakeStartMs;
    private double _midiCountInMs;
    private double _midiTakeDurationMs;
    private bool _midiRecording;

    private static readonly Brush[] ChannelBrushes =
    [
        Freeze(new SolidColorBrush(Color.FromRgb(0x3A, 0x7B, 0xD5))), Freeze(new SolidColorBrush(Color.FromRgb(0xD5, 0x6A, 0x3A))),
        Freeze(new SolidColorBrush(Color.FromRgb(0x3A, 0xB0, 0x6A))), Freeze(new SolidColorBrush(Color.FromRgb(0xB0, 0x3A, 0xB0))),
        Freeze(new SolidColorBrush(Color.FromRgb(0xD5, 0xB0, 0x3A))), Freeze(new SolidColorBrush(Color.FromRgb(0x3A, 0xB0, 0xB0))),
        Freeze(new SolidColorBrush(Color.FromRgb(0xB0, 0x3A, 0x5A))), Freeze(new SolidColorBrush(Color.FromRgb(0x7A, 0x7A, 0x7A))),
    ];

    // ---------------------------------------------------------------- small UI helpers

    private TextBlock Muted(string text, double size = 11)
    {
        var block = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        block.SetResourceReference(TextBlock.ForegroundProperty, "Theme.MutedText");
        return block;
    }

    private Button RibbonButton(string icon, string text, Action click, string tip, double minWidth = 38)
    {
        var content = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        content.Children.Add(new MaterialIcon { Kind = icon, Size = 22, HorizontalAlignment = HorizontalAlignment.Center });
        content.Children.Add(new TextBlock { Text = text, FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center });
        var button = new Button { Style = (Style)FindResource("RibbonCommandButtonStyle"), MinWidth = minWidth, Margin = new Thickness(0), Padding = new Thickness(3, 3, 3, 3), Content = content, ToolTip = tip };
        AutomationProperties.SetName(button, text);
        button.Click += (_, _) => click();
        return button;
    }

    private static Button SmallButton(string text, Action click, string tip)
    {
        var button = new Button { Content = text, FontSize = 11, Margin = new Thickness(1), Padding = new Thickness(4, 1, 4, 1), MinWidth = 34, ToolTip = tip };
        AutomationProperties.SetName(button, tip);
        button.Click += (_, _) => click();
        return button;
    }

    private static StackPanel RibbonColumn(params UIElement[] items)
    {
        var column = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 2, 0) };
        foreach (var item in items) { column.Children.Add(item); }
        return column;
    }

    private Border RibbonGroup(string title, params UIElement[] items)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var item in items) { row.Children.Add(item); }
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition());
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.Children.Add(row);
        var caption = Muted(title);
        caption.HorizontalAlignment = HorizontalAlignment.Center;
        Grid.SetRow(caption, 1);
        grid.Children.Add(caption);
        return new Border { Style = (Style)FindResource("RibbonGroupStyle"), Padding = new Thickness(5, 3, 5, 3), Child = grid };
    }

    private static void FormRow(Panel parent, string label, UIElement control, double labelWidth = 84)
    {
        var grid = new Grid { Margin = new Thickness(0, 2, 0, 2) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(labelWidth) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
        grid.Children.Add(text);
        Grid.SetColumn((FrameworkElement)control, 1);
        grid.Children.Add(control);
        parent.Children.Add(grid);
    }

    private StackPanel Section(Panel parent, string title)
    {
        var header = new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 2) };
        var border = new Border { BorderThickness = new Thickness(0, 0, 0, 1), Margin = new Thickness(0, 8, 0, 4), Child = header };
        border.SetResourceReference(Border.BorderBrushProperty, "Theme.SurfaceBorder");
        parent.Children.Add(border);
        var content = new StackPanel();
        parent.Children.Add(content);
        return content;
    }

    private CheckBox MidiCheck(string text, Func<bool> get, Action<bool> set, string tip)
    {
        var box = new CheckBox { Content = text, IsChecked = get(), Margin = new Thickness(0, 2, 0, 2), ToolTip = tip };
        box.Click += (_, _) => { set(box.IsChecked == true); SaveMidiSettings(); };
        return box;
    }

    // ---------------------------------------------------------------- building the designer

    /// <summary>Builds the document, the Music ribbon tab and the three panes around the controls created in InitializeSoundEditor.</summary>
    private void BuildMusicDesigner()
    {
        _midiSettings = MidiInputSettings.Load(MidiInputSettings.DefaultPath());
        _soundLoopBox = new CheckBox { Content = "Loop", Width = 56, ToolTip = "Play again when the song ends", Margin = new Thickness(2, 1, 2, 1) };
        _soundEntryBox = new CheckBox { Content = "Entry", Width = 58, IsChecked = true, ToolTip = "Edit entry: piano keys write notes into the pattern. Off: the keys only play.", Margin = new Thickness(2, 1, 2, 1) };
        _soundEntryBox.Click += (_, _) => _sEntry = _soundEntryBox.IsChecked == true;
        _soundStepBox = new ComboBox { ItemsSource = Enumerable.Range(0, 9).Select(i => i.ToString(CultureInfo.InvariantCulture)).ToArray(), SelectedIndex = 1, Width = 44, ToolTip = "Edit step: rows the cursor advances after a note is entered", Margin = new Thickness(2, 1, 2, 1) };
        _soundStepBox.SelectionChanged += (_, _) => _sStep = Math.Max(0, _soundStepBox.SelectedIndex);
        foreach (var box in new Control[] { _soundLoopBox, _soundEntryBox }) { AutomationProperties.SetName(box, ((CheckBox)box).Content!.ToString()!); }
        InitializeSoundMidi();

        WorkspaceTabs.RegisterTool(DockIds.MusicInspector, "Music Inspector", BuildMusicInspector());
        WorkspaceTabs.RegisterTool(DockIds.Instruments, "Instruments", BuildInstrumentsPane());
        WorkspaceTabs.RegisterTool(DockIds.Mixer, "Mixer", BuildMixerPane());
        BuildMusicRibbon();
        WorkspaceTabs.SelectionChanged += (_, _) => ApplyMusicDesignerState(force: false);
        WorkspaceTabs.ToolVisibilityChanged += (_, _) => RefreshMusicPaneMenu();
    }

    /// <summary>The document: pattern strip on top, the views in the middle, status and key help below.</summary>
    private UIElement BuildMusicDocument()
    {
        var strip = new WrapPanel { Margin = new Thickness(6, 4, 6, 2) };
        TextBlock Label(string text) => new() { Text = text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 2, 0) };
        strip.Children.Add(Label("Pattern"));
        _soundPatternBox!.MinWidth = 130;
        strip.Children.Add(_soundPatternBox);
        strip.Children.Add(Label("Rows"));
        strip.Children.Add(_soundRowsBox!);
        strip.Children.Add(Label("Order"));
        _soundOrderBox!.Width = 260;
        strip.Children.Add(_soundOrderBox);
        strip.Children.Add(Muted("pattern numbers in play order, separated by spaces"));

        _waveCanvas = new Canvas { ClipToBounds = true };
        _rollCanvas = new Canvas { ClipToBounds = true };
        _soundViews = new TabControl { Margin = new Thickness(4, 2, 4, 0) };
        _soundViews.Items.Add(new TabItem { Header = "Pattern", Content = SoundGridHost() });
        _soundViews.Items.Add(new TabItem { Header = "Piano roll", Content = ViewHost(_rollCanvas) });
        _soundViews.Items.Add(new TabItem { Header = "Waveform", Content = ViewHost(_waveCanvas) });
        _soundViews.SelectionChanged += (_, e) =>
        {
            if (!ReferenceEquals(e.OriginalSource, _soundViews)) { return; }
            RefreshSoundView();
        };
        _rollCanvas.SizeChanged += (_, _) => RefreshSoundView();
        _waveCanvas.SizeChanged += (_, _) => RefreshSoundView();

        var footer = new StackPanel { Margin = new Thickness(8, 2, 8, 4) };
        footer.Children.Add(_soundStatus!);
        _soundStatus!.Margin = new Thickness(0);
        footer.Children.Add(Muted("Keys: F1-F8 octave, Z-M / Q-P piano, Del clears, Ins / Ctrl+Del insert / delete a row, Ctrl+C/X/V, Ctrl+Up/Down transpose, Ctrl+I interpolate volume, Shift+arrows select, Space plays."));

        var doc = new DockPanel();
        DockPanel.SetDock(_soundWarningBanner!, Dock.Top);
        doc.Children.Add(_soundWarningBanner!);
        DockPanel.SetDock(strip, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
        doc.Children.Add(strip);
        doc.Children.Add(footer);
        doc.Children.Add(_soundViews);
        return doc;
    }

    private Border ViewHost(Canvas canvas)
    {
        var host = new Border { BorderThickness = new Thickness(1), Child = canvas };
        host.SetResourceReference(Border.BorderBrushProperty, "Theme.SurfaceBorder");
        host.SetResourceReference(Border.BackgroundProperty, "Theme.Surface");
        return host;
    }

    private UIElement BuildMusicInspector()
    {
        var root = new StackPanel { Margin = new Thickness(8, 2, 8, 8) };
        var song = Section(root, "Song");
        _soundNameBox!.Margin = new Thickness(0);
        _soundNameBox.Width = double.NaN;
        FormRow(song, "Name", _soundNameBox);
        _soundChipBox!.Margin = new Thickness(0); _soundChipBox.MinWidth = 0;
        FormRow(song, "Sound chip", _soundChipBox);
        _soundCardBox!.Margin = new Thickness(0); _soundCardBox.MinWidth = 0;
        FormRow(song, "Sound card", _soundCardBox);
        _soundTempoBox!.Margin = new Thickness(0); _soundTempoBox.Width = 60; _soundTempoBox.HorizontalAlignment = HorizontalAlignment.Left;
        FormRow(song, "Tempo (BPM)", _soundTempoBox);
        _soundSpeedBox!.Margin = new Thickness(0); _soundSpeedBox.Width = 60; _soundSpeedBox.HorizontalAlignment = HorizontalAlignment.Left;
        FormRow(song, "Speed (ticks)", _soundSpeedBox);
        _soundGenericBox!.Margin = new Thickness(0, 2, 0, 2);
        song.Children.Add(_soundGenericBox);
        _soundCardInfo!.Margin = new Thickness(0, 4, 0, 0);
        _soundCardInfo.MaxWidth = double.PositiveInfinity;
        _soundCardInfo.FontSize = 11;
        song.Children.Add(_soundCardInfo);

        var instrument = Section(root, "Selected instrument");
        _soundInstrumentPanel!.Margin = new Thickness(0);
        instrument.Children.Add(_soundInstrumentPanel);

        var effects = Section(root, "Effects of the chip");
        _soundFxHelp = new TextBlock { FontFamily = SoundMono, FontSize = 11, TextWrapping = TextWrapping.Wrap };
        effects.Children.Add(_soundFxHelp);

        var midi = Section(root, "MIDI keyboard");
        BuildMidiInspectorSection(midi);

        var sfx = Section(root, "Sound effect");
        _soundEffectBox!.Margin = new Thickness(0); _soundEffectBox.MinWidth = 0;
        sfx.Children.Add(_soundEffectBox);
        var sfxButtons = new WrapPanel { Margin = new Thickness(0, 2, 0, 2) };
        sfxButtons.Children.Add(SmallButton("Add", () => { _sound.Effects.Add(new SoundEffect { Name = "Effect " + _sound.Effects.Count }); RefreshSoundLists(); _soundEffectBox.SelectedIndex = _sound.Effects.Count - 1; }, "Add a sound effect"));
        sfxButtons.Children.Add(SmallButton("Play", () => { if (_soundEffectBox.SelectedIndex >= 0) { PlaySound(SoundSynth.RenderEffect(_sound.Effects[_soundEffectBox.SelectedIndex]), SoundSynth.DefaultRate, null); } }, "Play the sound effect"));
        sfx.Children.Add(sfxButtons);
        sfx.Children.Add(_soundEffectPanel!);

        return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = root };
    }

    private UIElement BuildInstrumentsPane()
    {
        _soundInstrumentBox = new ListBox { BorderThickness = new Thickness(1), MinHeight = 80 };
        var buttons = new WrapPanel { Margin = new Thickness(4, 4, 4, 2) };
        buttons.Children.Add(SmallButton("New", NewSoundInstrument, "Add an instrument"));
        buttons.Children.Add(SmallButton("Clone", CopyInstrument, "Duplicate the selected instrument"));
        buttons.Children.Add(SmallButton("Delete", DeleteInstrument, "Delete the selected instrument"));
        buttons.Children.Add(SmallButton("Play", PreviewInstrument, "Play the selected instrument at middle C"));
        buttons.Children.Add(SmallButton("Chip preset", () => ConvertInstruments_Click(this, new RoutedEventArgs()), "Rebuild every instrument for the selected chip from the shared waveform and envelope fields"));

        _envelopeCanvas = new Canvas { Height = 96, ClipToBounds = true };
        var preview = ViewHost(_envelopeCanvas);
        preview.Margin = new Thickness(4);
        _envelopeCaption = Muted(string.Empty);
        _envelopeCaption.Margin = new Thickness(6, 0, 6, 4);
        _envelopeCanvas.SizeChanged += (_, _) => UpdateEnvelopePreview();

        var pane = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Top);
        var bottom = new StackPanel();
        bottom.Children.Add(preview);
        bottom.Children.Add(_envelopeCaption);
        DockPanel.SetDock(bottom, Dock.Bottom);
        pane.Children.Add(buttons);
        pane.Children.Add(bottom);
        _soundInstrumentBox.Margin = new Thickness(4, 0, 4, 4);
        pane.Children.Add(_soundInstrumentBox);
        _soundInstrumentBox.SelectionChanged += (_, _) => { if (!_soundUpdating) { BuildInstrumentFields(); } };
        _soundInstrumentPanel!.AddHandler(LostFocusEvent, new RoutedEventHandler((_, _) => UpdateEnvelopePreview()));
        return pane;
    }

    private UIElement BuildMixerPane()
    {
        _mixerStrips = new WrapPanel { Margin = new Thickness(6, 4, 6, 4), Orientation = Orientation.Vertical };
        var strips = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = _mixerStrips };

        _pianoCanvas = new Canvas { Width = 14 * 24 + 4, Height = 88 };
        _pianoOctave = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0), MinWidth = 70 };
        var octaveBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 2) };
        octaveBar.Children.Add(Muted("Keyboard"));
        octaveBar.Children.Add(_pianoOctave);
        octaveBar.Children.Add(SmallButton("-", () => SetSoundOctave(_sOctave - 1), "Octave down (F1-F8)"));
        octaveBar.Children.Add(SmallButton("+", () => SetSoundOctave(_sOctave + 1), "Octave up (F1-F8)"));
        var piano = new StackPanel { Margin = new Thickness(8, 4, 8, 4) };
        piano.Children.Add(octaveBar);
        piano.Children.Add(_pianoCanvas);

        var pane = new DockPanel();
        DockPanel.SetDock(piano, Dock.Right);
        pane.Children.Add(piano);
        pane.Children.Add(strips);
        BuildPiano();
        return pane;
    }

    private void SetSoundOctave(int octave)
    {
        _sOctave = Math.Clamp(octave, 0, 7);
        _pianoOctave!.Text = $"Octave {_sOctave}";
        if (_soundStatus is not null) { _soundStatus.Text = $"Octave {_sOctave}"; }
    }

    private void BuildPiano()
    {
        var canvas = _pianoCanvas!;
        canvas.Children.Clear();
        _pianoOctave!.Text = $"Octave {_sOctave}";
        int[] whiteOffsets = [0, 2, 4, 5, 7, 9, 11];
        int[] blackAfter = [0, 2, -1, 5, 7, 9, -1]; // offset of the black key after each white key, -1 for none
        for (var i = 0; i < 14; i++)
        {
            var offset = whiteOffsets[i % 7] + 12 * (i / 7);
            var key = new Border { Width = 23, Height = 84, BorderThickness = new Thickness(1), Cursor = Cursors.Hand, ToolTip = SoundTables.NoteName((_sOctave + 1) * 12 + offset), Tag = offset, Background = Brushes.White, BorderBrush = Brushes.Gray };
            key.MouseLeftButtonDown += PianoKey_Down;
            Canvas.SetLeft(key, 2 + i * 24);
            Canvas.SetTop(key, 2);
            canvas.Children.Add(key);
        }

        for (var i = 0; i < 14; i++)
        {
            var black = blackAfter[i % 7];
            if (black < 0 || i == 13) { continue; }
            var offset = black + 1 + 12 * (i / 7);
            var key = new Border { Width = 15, Height = 52, Background = Brushes.Black, Cursor = Cursors.Hand, Tag = offset, ToolTip = SoundTables.NoteName((_sOctave + 1) * 12 + offset) };
            key.MouseLeftButtonDown += PianoKey_Down;
            Canvas.SetLeft(key, 2 + i * 24 + 16);
            Canvas.SetTop(key, 2);
            Panel.SetZIndex(key, 1);
            canvas.Children.Add(key);
        }
    }

    private void PianoKey_Down(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: int offset }) { return; }
        PianoKeyPressed(offset);
        e.Handled = true;
    }

    /// <summary>A key of the on-screen piano (offset in semitones from C of the current octave).</summary>
    private void PianoKeyPressed(int offset)
    {
        var pattern = CurrentSoundPattern();
        var pitch = Math.Clamp((_sOctave + 1) * 12 + offset, 0, 127);
        if (pattern is null || !_sEntry)
        {
            PreviewNote(new SoundNote { Pitch = pitch, Instrument = Math.Max(0, _soundInstrumentBox!.SelectedIndex), Volume = 15 });
            return;
        }

        SetSoundNote(pattern, offset);
        MoveSoundCursor(_sStep, 0, 0, false);
    }

    // ---------------------------------------------------------------- the Music ribbon tab

    private void BuildMusicRibbon()
    {
        _musicRibbonTab = new TabItem { Header = "Music", Visibility = Visibility.Collapsed };
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 2, 4, 2) };

        var tempo = RibbonColumn(
            SmallButton("BPM +5", () => ChangeTempo(5), "Faster"),
            SmallButton("BPM -5", () => ChangeTempo(-5), "Slower"));
        var checks = new StackPanel { Orientation = Orientation.Horizontal };
        checks.Children.Add(_soundLoopBox!);
        checks.Children.Add(_soundEntryBox!);
        var entry = RibbonColumn(checks, StepRow());
        panel.Children.Add(RibbonGroup("Transport",
            RibbonButton("SkipPrevious", "Rewind", SoundTransportRewind, "Back to the start of the song (Ctrl+Home)"),
            RibbonButton("Play", "Play", SoundTransportPlay, "Play the whole song, or resume after Pause (Space)"),
            RibbonButton("Pause", "Pause", SoundTransportPause, "Pause at the current position (Space)"),
            RibbonButton("Play", "Pattern", () => PlaySoundSong(true), "Play the selected pattern (Shift+Space)"),
            RibbonButton("Stop", "Stop", StopSound, "Stop and return to the start; ends a recording take"),
            entry, tempo, _soundTimeText!));
        panel.Children.Add(RibbonGroup("Preview",
            RibbonColumn(Muted("Output device"), _soundDeviceBox!),
            RibbonButton("FolderOpen", "Example", () => OpenExample_Click(_musicRibbonTab!.Content, new RoutedEventArgs()), "Open a bundled, freely licensed MOD or MIDI example (licences: MUSIC-EXAMPLES-LICENSES.md)", 44)));

        panel.Children.Add(RibbonGroup("Edit",
            RibbonButton("Undo", "Undo", SoundUndo, "Undo (Ctrl+Z)"),
            RibbonButton("Redo", "Redo", SoundRedo, "Redo (Ctrl+Y)"),
            RibbonButton("ContentCut", "Cut", () => WithPattern(p => { CopySoundSelection(p); PushSoundUndo(); ForEachSelected(p, ClearNote); }), "Cut the selection (Ctrl+X)"),
            RibbonButton("ContentCopy", "Copy", () => WithPattern(CopySoundSelection), "Copy the selection (Ctrl+C)"),
            RibbonButton("ContentPaste", "Paste", () => WithPattern(PasteSoundSelection), "Paste at the cursor (Ctrl+V)"),
            RibbonColumn(
                SmallButton("+1", () => TransposeSelection(1), "Transpose the selection up a semitone (Ctrl+Up)"),
                SmallButton("-1", () => TransposeSelection(-1), "Transpose the selection down a semitone (Ctrl+Down)"),
                SmallButton("+12", () => TransposeSelection(12), "Transpose the selection up an octave")),
            RibbonColumn(
                SmallButton("-12", () => TransposeSelection(-12), "Transpose the selection down an octave"),
                SmallButton("Fade", InterpolateSelection, "Interpolate the volume between the first and the last note of the selection (Ctrl+I)"),
                SmallButton("Clear", () => WithPattern(p => { PushSoundUndo(); ForEachSelected(p, ClearNote); }), "Empty the selected cells (Del)"))));

        panel.Children.Add(RibbonGroup("Pattern",
            RibbonButton("Plus", "Add", () => { PushSoundUndo(); _sound.Patterns.Add(SoundPattern.Create("Pattern " + _sound.Patterns.Count, 16, _sound.ChannelCount)); RefreshSoundLists(_sound.Patterns.Count - 1); }, "Add an empty pattern"),
            RibbonButton("ContentDuplicate", "Duplicate", ClonePattern, "Duplicate the selected pattern"),
            RibbonButton("Broom", "Clear", () => WithPattern(p => { PushSoundUndo(); SoundPatternOps.Clear(p, 0, p.Rows - 1, 0, p.Channels.Count - 1); BuildSoundGrid(); }), "Empty the whole pattern"),
            RibbonColumn(
                SmallButton("Insert row", InsertSoundRow, "Insert an empty row at the cursor (Ins)"),
                SmallButton("Delete row", DeleteSoundRow, "Delete the cursor row (Ctrl+Del)"),
                SmallButton("Rows +4", () => ChangeRows(4), "Make the pattern four rows longer (the Rows box sets any length)"))));

        _soundFormatBox!.Margin = new Thickness(2, 1, 2, 1);
        _soundFormatBox.MinWidth = 100;
        _soundFormatBox.Width = 100;
        panel.Children.Add(RibbonGroup("Song",
            RibbonButton("Import", "Import", () => ImportSoundFile_Click(this, new RoutedEventArgs()), "Import a .mid (type 0/1) or ProTracker .mod file onto the voices of the selected chip", 36),
            RibbonButton("MusicNote", "Test tune", () => LoadTestTune_Click(this, new RoutedEventArgs()), "Replace the song with the built-in test tune for the selected chip", 36),
            RibbonButton("FolderOpen", "Load", () => LoadSound_Click(this, new RoutedEventArgs()), "Load the song from the project's assets", 36),
            RibbonButton("ContentSave", "Save", () => SaveSound_Click(this, new RoutedEventArgs()), "Save the song as a .cmsound file", 36),
            RibbonColumn(_soundFormatBox, ExportRow())));

        panel.Children.Add(BuildVoicesRibbonGroup());

        panel.Children.Add(RibbonGroup("Instruments",
            RibbonButton("Plus", "New", NewSoundInstrument, "Add an instrument", 36),
            RibbonButton("ContentDuplicate", "Clone", CopyInstrument, "Duplicate the selected instrument", 36),
            RibbonButton("Play", "Preview", PreviewInstrument, "Play the selected instrument at middle C", 36),
            RibbonButton("Tune", "Chip preset", () => ConvertInstruments_Click(this, new RoutedEventArgs()), "Rebuild every instrument for the selected chip from the shared fields (lossy)", 36)));

        panel.Children.Add(BuildMidiRibbonGroup());

        _musicRibbonTab.Content = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = panel };
        RibbonTabs.Items.Add(_musicRibbonTab);
    }

    private UIElement ExportRow()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(SmallButton("Export", () => ExportSound_Click(this, new RoutedEventArgs()), "Export in the selected format for the platform"));
        row.Children.Add(SmallButton("SID", () => BuildSid_Click(this, new RoutedEventArgs()), "Build the C64 .prg/.sid with ca65/ld65 (SidPlayer export format, needs cc65)"));
        return row;
    }

    private UIElement StepRow()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new TextBlock { Text = "Step", FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 2, 0) });
        row.Children.Add(_soundStepBox!);
        return row;
    }

    private void WithPattern(Action<SoundPattern> action)
    {
        if (CurrentSoundPattern() is { } pattern) { action(pattern); }
    }

    private void ChangeTempo(int delta)
    {
        _sound.Tempo = Math.Clamp(_sound.Tempo + delta, 20, 400);
        _soundTempoBox!.Text = _sound.Tempo.ToString(CultureInfo.InvariantCulture);
    }

    private void ChangeRows(int delta)
    {
        if (CurrentSoundPattern() is not { } pattern) { return; }
        var rows = Math.Clamp(pattern.Rows + delta, 1, 64);
        if (rows == pattern.Rows) { return; }
        PushSoundUndo();
        SoundPatternOps.Resize(pattern, rows);
        _soundRowsBox!.Text = rows.ToString(CultureInfo.InvariantCulture);
        BuildSoundGrid();
    }

    private void TransposeSelection(int semitones)
    {
        if (CurrentSoundPattern() is not { } pattern) { return; }
        PushSoundUndo();
        var (r1, r2, c1, c2) = SoundSelection();
        var moved = SoundPatternOps.Transpose(pattern, r1, r2, c1, c2, semitones);
        RefreshSoundCells(pattern);
        _soundStatus!.Text = $"Transposed {moved} note(s) by {semitones:+0;-0} semitone(s).";
    }

    private void InterpolateSelection()
    {
        if (CurrentSoundPattern() is not { } pattern) { return; }
        PushSoundUndo();
        var (r1, r2, c1, c2) = SoundSelection();
        var changed = SoundPatternOps.InterpolateVolume(pattern, r1, r2, c1, c2);
        RefreshSoundCells(pattern);
        _soundStatus!.Text = changed == 0 ? "Select a range with at least three notes in a channel to fade their volume." : $"Interpolated the volume of {changed} note(s).";
    }

    private void InsertSoundRow()
    {
        if (CurrentSoundPattern() is not { } pattern) { return; }
        PushSoundUndo();
        SoundPatternOps.InsertRow(pattern, _sRow);
        RefreshSoundCells(pattern);
    }

    private void DeleteSoundRow()
    {
        if (CurrentSoundPattern() is not { } pattern) { return; }
        PushSoundUndo();
        SoundPatternOps.DeleteRow(pattern, _sRow);
        RefreshSoundCells(pattern);
    }

    private void RefreshSoundCells(SoundPattern pattern)
    {
        if (_sSeg is null) { return; }
        for (var r = 0; r < pattern.Rows && r < _sSeg.Length; r++)
        {
            for (var c = 0; c < pattern.Channels.Count; c++) { UpdateCellText(pattern, r, c); }
        }
    }

    private void NewSoundInstrument()
    {
        PushSoundUndo();
        _sound.Instruments.Add(NewInstrument());
        RefreshSoundLists();
        _soundInstrumentBox!.SelectedIndex = _sound.Instruments.Count - 1;
    }

    // ---------------------------------------------------------------- activation (ribbon tab and panes follow the document)

    /// <summary>The Music ribbon tab and the three panes are present while the Sound document is the active one.</summary>
    private void ApplyMusicDesignerState(bool force)
    {
        if (_musicRibbonTab is null) { return; }
        var active = _soundTab is { Visibility: Visibility.Visible } && ReferenceEquals(WorkspaceTabs.SelectedItem, _soundTab);
        if (!force && active == _musicActive) { return; }
        var wasActive = _musicActive;
        _musicActive = active;
        _musicRibbonTab.Visibility = Show(active);
        foreach (var id in DockIds.MusicPanes) { WorkspaceTabs.SetToolVisible(id, active || WorkspaceTabs.IsPinned(id)); }
        WorkspaceTabs.SetDocumentEmphasis(EditorIds.Sound, active);
        if (active)
        {
            if (!wasActive) { RibbonTabs.SelectedItem = _musicRibbonTab; }
            WorkspaceTabs.ActivateTool(DockIds.Instruments, byUser: false);
            OpenMidi();
            UpdateEnvelopePreview();
        }
        else
        {
            if (RibbonTabs.SelectedItem is TabItem { Visibility: Visibility.Collapsed }) { RibbonTabs.SelectedIndex = 0; }
            if (_midiRecording) { StopSound(); }
            CloseMidi();
        }

        RefreshMusicPaneMenu();
    }

    private void RefreshMusicPaneMenu()
    {
        var enabled = _soundTab is { Visibility: Visibility.Visible };
        MusicInspectorPaneMenuItem.IsChecked = WorkspaceTabs.IsShown(DockIds.MusicInspector);
        InstrumentsPaneMenuItem.IsChecked = WorkspaceTabs.IsShown(DockIds.Instruments);
        MixerPaneMenuItem.IsChecked = WorkspaceTabs.IsShown(DockIds.Mixer);
        MusicInspectorPaneMenuItem.IsEnabled = InstrumentsPaneMenuItem.IsEnabled = MixerPaneMenuItem.IsEnabled = enabled;
    }

    private void MusicInspectorPaneMenuItem_Click(object sender, RoutedEventArgs e) =>
        WorkspaceTabs.SetToolVisible(DockIds.MusicInspector, MusicInspectorPaneMenuItem.IsChecked, byUser: true);

    private void InstrumentsPaneMenuItem_Click(object sender, RoutedEventArgs e) =>
        WorkspaceTabs.SetToolVisible(DockIds.Instruments, InstrumentsPaneMenuItem.IsChecked, byUser: true);

    private void MixerPaneMenuItem_Click(object sender, RoutedEventArgs e) =>
        WorkspaceTabs.SetToolVisible(DockIds.Mixer, MixerPaneMenuItem.IsChecked, byUser: true);

    // ---------------------------------------------------------------- mixer

    private void BuildMixer()
    {
        if (_mixerStrips is null) { return; }
        _mixerStrips.Children.Clear();
        for (var c = 0; c < _sound.ChannelCount; c++)
        {
            var channel = c;
            var strip = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 1, 12, 1) };
            strip.Children.Add(new TextBlock { Text = $"Ch{c + 1}", Width = 34, FontFamily = SoundMono, VerticalAlignment = VerticalAlignment.Center, Foreground = ChannelBrushes[c % ChannelBrushes.Length] });
            var mute = new CheckBox { Content = "M", Width = 40, Margin = new Thickness(3, 0, 3, 0), VerticalAlignment = VerticalAlignment.Center, IsChecked = _sound.MutedChannels.Contains(c), ToolTip = "Mute the channel" };
            mute.Click += (_, _) => { PushSoundUndo(); SoundMixer.SetMute(_sound, channel, mute.IsChecked == true); UpdateChannelHeaders(); };
            var solo = new CheckBox { Content = "S", Width = 40, Margin = new Thickness(3, 0, 3, 0), VerticalAlignment = VerticalAlignment.Center, IsChecked = _sound.SoloChannels.Contains(c), ToolTip = "Solo the channel: only soloed channels are heard" };
            solo.Click += (_, _) => { PushSoundUndo(); SoundMixer.SetSolo(_sound, channel, solo.IsChecked == true); UpdateChannelHeaders(); };
            var value = new TextBlock { Width = 22, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, FontFamily = SoundMono, Text = SoundMixer.Volume(_sound, c).ToString(CultureInfo.InvariantCulture) };
            var fader = new Slider { Minimum = 0, Maximum = SoundMixer.MaxVolume, Width = 110, Value = SoundMixer.Volume(_sound, c), TickFrequency = 1, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Channel volume 0-15" };
            fader.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler((_, _) => PushSoundUndo()));
            fader.ValueChanged += (_, e) =>
            {
                if (_soundUpdating) { return; }
                SoundMixer.SetVolume(_sound, channel, (int)e.NewValue);
                value.Text = ((int)e.NewValue).ToString(CultureInfo.InvariantCulture);
                UpdateHeadroomMeter();
            };
            strip.Children.Add(mute);
            strip.Children.Add(solo);
            strip.Children.Add(fader);
            strip.Children.Add(value);
            AddVoiceStripParts(strip, c);
            _mixerStrips.Children.Add(strip);
        }

        RefreshVoiceControls();
    }

    private void UpdateChannelHeaders()
    {
        if (_sHeaders is null) { return; }
        for (var c = 0; c < _sHeaders.Length; c++)
        {
            _sHeaders[c].Opacity = SoundMixer.IsAudible(_sound, c) ? 1 : 0.4;
            _sHeaders[c].Text = TrackTag(c) + (_sound.MutedChannels.Contains(c) ? " M" : _sound.SoloChannels.Contains(c) ? " S" : string.Empty);
        }
    }

    // ---------------------------------------------------------------- inspector refresh, envelope, views

    private void UpdateEffectHelp()
    {
        if (_soundFxHelp is null) { return; }
        var chip = SoundChips.ById(SoundChipId);
        _soundFxHelp.Text = chip is null
            ? string.Empty
            : string.Join(Environment.NewLine, SoundFx.ForChip(chip.Id).Select(code => $"{SoundFx.Letter(code)}xx  {SoundFx.Name(code)}"));
    }

    private void UpdateEnvelopePreview()
    {
        if (_envelopeCanvas is null || _soundInstrumentBox is null) { return; }
        var canvas = _envelopeCanvas;
        canvas.Children.Clear();
        var index = _soundInstrumentBox.SelectedIndex;
        double width = canvas.ActualWidth, height = canvas.ActualHeight;
        if (index < 0 || index >= _sound.Instruments.Count || width < 20 || height < 20) { return; }
        var ins = _sound.Instruments[index];
        var points = new PointCollection();
        if (SoundChipId == "paula" && ins.Paula is { Sample.Length: > 0 } paula)
        {
            var step = Math.Max(1, paula.Sample.Length / (int)width);
            for (var x = 0; x < (int)width && x * step < paula.Sample.Length; x++)
            {
                points.Add(new Point(x, height / 2 - (sbyte)paula.Sample[x * step] / 128.0 * (height / 2 - 4)));
            }

            _envelopeCaption!.Text = $"Paula sample, {paula.Sample.Length} bytes, volume {paula.Volume}/64";
        }
        else
        {
            var a = Math.Max(1, ins.AttackMs); var d = Math.Max(1, ins.DecayMs); var r = Math.Max(1, ins.ReleaseMs);
            var hold = (a + d + r) / 3.0;
            var total = a + d + hold + r;
            double X(double ms) => 4 + ms / total * (width - 8);
            double Y(double level) => height - 4 - level / 15.0 * (height - 8);
            points.Add(new Point(X(0), Y(0)));
            points.Add(new Point(X(a), Y(15)));
            points.Add(new Point(X(a + d), Y(ins.Sustain)));
            points.Add(new Point(X(a + d + hold), Y(ins.Sustain)));
            points.Add(new Point(X(total), Y(0)));
            _envelopeCaption!.Text = $"{ins.Waveform}  A {ins.AttackMs} ms  D {ins.DecayMs} ms  S {ins.Sustain}  R {ins.ReleaseMs} ms";
        }

        var line = new Polyline { Points = points, StrokeThickness = 1.5, StrokeLineJoin = PenLineJoin.Round };
        line.SetResourceReference(Shape.StrokeProperty, "Theme.Accent");
        canvas.Children.Add(line);
    }

    /// <summary>Redraws the piano roll or the waveform when that view is the visible one.</summary>
    private void RefreshSoundView()
    {
        if (_soundViews is null) { return; }
        switch (_soundViews.SelectedIndex)
        {
            case 1: DrawPianoRoll(); break;
            case 2: DrawWaveform(); break;
        }
    }

    private void DrawPianoRoll()
    {
        var canvas = _rollCanvas!;
        canvas.Children.Clear();
        var pattern = CurrentSoundPattern();
        double width = canvas.ActualWidth, height = canvas.ActualHeight;
        if (pattern is null || width < 40 || height < 40) { return; }
        var pitches = pattern.Channels.SelectMany(c => c).Where(n => n.Pitch >= 0).Select(n => n.Pitch).ToArray();
        int low = pitches.Length > 0 ? pitches.Min() - 2 : 48, high = pitches.Length > 0 ? pitches.Max() + 2 : 72;
        high = Math.Max(high, low + 12);
        var left = 34.0;
        var cellW = (width - left - 4) / pattern.Rows;
        var cellH = Math.Min(14.0, (height - 4) / (high - low + 1));
        for (var r = 0; r <= pattern.Rows; r += 4)
        {
            var x = left + r * cellW;
            var line = new Line { X1 = x, X2 = x, Y1 = 0, Y2 = height, StrokeThickness = r % 16 == 0 ? 1.2 : 0.6 };
            line.SetResourceReference(Shape.StrokeProperty, "Theme.SurfaceBorder");
            canvas.Children.Add(line);
        }

        for (var p = low; p <= high; p++)
        {
            var y = 2 + (high - p) * cellH;
            if (p % 12 == 0)
            {
                var label = Muted(SoundTables.NoteName(p), 10);
                Canvas.SetLeft(label, 2);
                Canvas.SetTop(label, y - 2);
                canvas.Children.Add(label);
                var line = new Line { X1 = left, X2 = width, Y1 = y + cellH, Y2 = y + cellH, StrokeThickness = 0.6 };
                line.SetResourceReference(Shape.StrokeProperty, "Theme.SurfaceBorder");
                canvas.Children.Add(line);
            }
        }

        for (var c = 0; c < pattern.Channels.Count; c++)
        {
            var notes = pattern.Channels[c];
            for (var r = 0; r < pattern.Rows; r++)
            {
                if (notes[r].Pitch < 0) { continue; }
                var end = r + 1;
                while (end < pattern.Rows && notes[end].Pitch == SoundNote.Empty) { end++; }
                var rect = new Rectangle
                {
                    Width = Math.Max(2, (end - r) * cellW - 1),
                    Height = Math.Max(3, cellH - 1),
                    Fill = ChannelBrushes[c % ChannelBrushes.Length],
                    Opacity = SoundMixer.IsAudible(_sound, c) ? 0.9 : 0.3,
                    ToolTip = $"Ch{c + 1} {SoundTables.NoteName(notes[r].Pitch)} row {r:X2}",
                };
                Canvas.SetLeft(rect, left + r * cellW);
                Canvas.SetTop(rect, 2 + (high - notes[r].Pitch) * cellH);
                canvas.Children.Add(rect);
            }
        }
    }

    private void DrawWaveform()
    {
        var canvas = _waveCanvas!;
        canvas.Children.Clear();
        double width = canvas.ActualWidth, height = canvas.ActualHeight;
        if (_sound.Patterns.Count == 0 || _soundPatternBox!.SelectedIndex < 0 || width < 40 || height < 40) { return; }
        var (pcm, rate) = RenderSoundPreview(SinglePatternSong());
        if (pcm.Length == 0) { return; }
        var points = new PointCollection();
        var columns = (int)width - 8;
        var per = Math.Max(1, pcm.Length / columns);
        var mid = height / 2;
        for (var x = 0; x < columns; x++)
        {
            short min = 0, max = 0;
            for (var i = x * per; i < (x + 1) * per && i < pcm.Length; i++) { min = Math.Min(min, pcm[i]); max = Math.Max(max, pcm[i]); }
            points.Add(new Point(4 + x, mid - max / 32768.0 * (mid - 6)));
            points.Add(new Point(4 + x, mid - min / 32768.0 * (mid - 6)));
        }

        var wave = new Polyline { Points = points, StrokeThickness = 1 };
        wave.SetResourceReference(Shape.StrokeProperty, "Theme.Accent");
        canvas.Children.Add(wave);
        var caption = Muted($"Pattern rendered with the {(SoundChips.ById(SoundChipId)?.Name ?? "generic synth")} model: {pcm.Length / (double)rate:0.0} s");
        Canvas.SetLeft(caption, 8);
        Canvas.SetTop(caption, 4);
        canvas.Children.Add(caption);
    }

    // ---------------------------------------------------------------- MIDI input

    private void InitializeSoundMidi()
    {
        _midi = new WinmmMidiInput();
        _midi.MessageReceived += message => Dispatcher.BeginInvoke(() => HandleMidiMessage(message));
        _midiRescan = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _midiRescan.Tick += (_, _) => { if (_musicActive) { RescanMidi(); } };
        _midiLedTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(140) };
        _midiLedTimer.Tick += (_, _) => { _midiLedTimer.Stop(); SetMidiLeds(false); };
        _midiRescan.Start();
    }

    private ComboBox CreateMidiDeviceBox(double width)
    {
        var box = new ComboBox { Width = width, Margin = new Thickness(1) };
        box.SelectionChanged += (_, _) =>
        {
            if (_midiUpdating || box.SelectedItem is not string name) { return; }
            _midiSettings.DeviceName = name;
            SaveMidiSettings();
            OpenMidi();
            SyncMidiBoxes(name);
        };
        _midiDeviceBoxes.Add(box);
        return box;
    }

    private Ellipse CreateMidiLed()
    {
        var led = new Ellipse { Width = 11, Height = 11, StrokeThickness = 1, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0), ToolTip = "MIDI activity" };
        led.SetResourceReference(Shape.StrokeProperty, "Theme.SurfaceBorder");
        led.SetResourceReference(Shape.FillProperty, "Theme.Window");
        _midiLeds.Add(led);
        return led;
    }

    private void SetMidiLeds(bool on)
    {
        foreach (var led in _midiLeds) { led.SetResourceReference(Shape.FillProperty, on ? "Theme.Accent" : "Theme.Window"); }
    }

    private UIElement BuildMidiRibbonGroup()
    {
        var device = CreateMidiDeviceBox(104);
        var enabled = new CheckBox { Content = "On", Width = 48, IsChecked = _midiSettings.Enabled, Margin = new Thickness(2, 1, 2, 1), ToolTip = "Use the MIDI keyboard as input" };
        enabled.Click += (_, _) => { _midiSettings.Enabled = enabled.IsChecked == true; SaveMidiSettings(); if (_midiSettings.Enabled) { OpenMidi(); } else { CloseMidi(); } };
        var top = new StackPanel { Orientation = Orientation.Horizontal };
        top.Children.Add(device);
        top.Children.Add(CreateMidiLed());
        var bottom = new StackPanel { Orientation = Orientation.Horizontal };
        bottom.Children.Add(enabled);
        var record = RibbonButton("RecordCircle", "Record", StartMidiRecord, "Record from the MIDI keyboard: count-in, then the pattern (or song) plays and played notes are quantised into the rows. Undo removes the whole take.");
        _midiRecButtons.Add(record);
        return RibbonGroup("MIDI keyboard", record, RibbonColumn(top, bottom));
    }

    private void BuildMidiInspectorSection(Panel section)
    {
        var deviceRow = new StackPanel { Orientation = Orientation.Horizontal };
        deviceRow.Children.Add(CreateMidiDeviceBox(150));
        deviceRow.Children.Add(CreateMidiLed());
        deviceRow.Children.Add(SmallButton("Rescan", RescanMidi, "Look for MIDI keyboards again"));
        section.Children.Add(deviceRow);
        var status = Muted(string.Empty);
        _midiStatusTexts.Add(status);
        section.Children.Add(status);

        section.Children.Add(MidiCheck("Enable MIDI input", () => _midiSettings.Enabled, v => { _midiSettings.Enabled = v; if (v) { OpenMidi(); } else { CloseMidi(); } }, "Use the MIDI keyboard"));
        var channel = new ComboBox { ItemsSource = new[] { "Omni (all)" }.Concat(Enumerable.Range(1, 16).Select(i => "Channel " + i)).ToArray(), SelectedIndex = Math.Clamp(_midiSettings.Channel, 0, 16), HorizontalAlignment = HorizontalAlignment.Left, Width = 120 };
        channel.SelectionChanged += (_, _) => { _midiSettings.Channel = Math.Max(0, channel.SelectedIndex); SaveMidiSettings(); };
        FormRow(section, "MIDI channel", channel);
        section.Children.Add(MidiCheck("Step entry (write notes at the cursor)", () => _midiSettings.StepEntry, v => _midiSettings.StepEntry = v, "Notes played on the keyboard are written at the cursor and the cursor advances by the edit step. Chords fill the next channels."));
        section.Children.Add(MidiCheck("Velocity sets the volume column", () => _midiSettings.VelocityToVolume, v => _midiSettings.VelocityToVolume = v, "Key velocity 1-127 becomes tracker volume 1-F"));
        section.Children.Add(MidiCheck("Write note-off after the note", () => _midiSettings.WriteNoteOff, v => _midiSettings.WriteNoteOff = v, "Releasing the key writes an OFF into the next empty cell"));
        section.Children.Add(MidiCheck("Program change selects the instrument", () => _midiSettings.ProgramChangeSelectsInstrument, v => _midiSettings.ProgramChangeSelectsInstrument = v, "MIDI program n selects instrument n"));
        section.Children.Add(MidiCheck("Mod wheel writes vibrato", () => _midiSettings.ModWheelVibrato, v => _midiSettings.ModWheelVibrato = v, "While recording, the mod wheel adds a vibrato effect where the chip has one"));
        section.Children.Add(MidiCheck("Controllers drive the mixer", () => _midiSettings.ControllerMixer, v => _midiSettings.ControllerMixer = v, "CC 7 sets the volume of the cursor channel, CC 20-27 mute channels 1-8"));

        var rec = Section(section, "Recording");
        var quantise = new ComboBox { ItemsSource = new[] { "1 row", "2 rows", "4 rows" }, SelectedIndex = _midiSettings.Quantise >= 4 ? 2 : _midiSettings.Quantise >= 2 ? 1 : 0, HorizontalAlignment = HorizontalAlignment.Left, Width = 100 };
        quantise.SelectionChanged += (_, _) => { _midiSettings.Quantise = quantise.SelectedIndex switch { 2 => 4, 1 => 2, _ => 1 }; SaveMidiSettings(); };
        FormRow(rec, "Quantise", quantise);
        var mode = new ComboBox { ItemsSource = new[] { "Overdub (keep notes)", "Replace (clear first)" }, SelectedIndex = _midiSettings.Overdub ? 0 : 1, HorizontalAlignment = HorizontalAlignment.Left, Width = 160 };
        mode.SelectionChanged += (_, _) => { _midiSettings.Overdub = mode.SelectedIndex == 0; SaveMidiSettings(); };
        FormRow(rec, "Take", mode);
        _midiScopeBox = new ComboBox { ItemsSource = new[] { "Selected pattern", "Whole song (order)" }, SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Left, Width = 160 };
        FormRow(rec, "Record into", _midiScopeBox);
        var countIn = new ComboBox { ItemsSource = new[] { "None", "1 beat", "2 beats", "4 beats", "8 beats" }, SelectedIndex = _midiSettings.CountInBeats switch { 0 => 0, 1 => 1, 2 => 2, 8 => 4, _ => 3 }, HorizontalAlignment = HorizontalAlignment.Left, Width = 100 };
        countIn.SelectionChanged += (_, _) => { _midiSettings.CountInBeats = countIn.SelectedIndex switch { 0 => 0, 1 => 1, 2 => 2, 4 => 8, _ => 4 }; SaveMidiSettings(); };
        FormRow(rec, "Count-in", countIn);
        rec.Children.Add(MidiCheck("Metronome click", () => _midiSettings.Metronome, v => _midiSettings.Metronome = v, "Mix a click on every beat into the playback while recording"));
        var latency = new TextBox { Text = _midiSettings.LatencyMs.ToString(CultureInfo.InvariantCulture), Width = 60, HorizontalAlignment = HorizontalAlignment.Left, ToolTip = "Milliseconds subtracted from the played times (input and audio latency)" };
        latency.LostFocus += (_, _) => { if (int.TryParse(latency.Text, out var ms) && ms is >= 0 and <= 500) { _midiSettings.LatencyMs = ms; SaveMidiSettings(); } else { latency.Text = _midiSettings.LatencyMs.ToString(CultureInfo.InvariantCulture); } };
        FormRow(rec, "Latency (ms)", latency);
        rec.Children.Add(Muted("While recording you hear the song and the click; the keys are monitored again when the take ends. Pitch bend is not recorded."));
        RefreshMidiDevices();
    }

    private void SaveMidiSettings()
    {
        try { _midiSettings.Save(MidiInputSettings.DefaultPath()); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { /* the setting is simply not remembered */ }
    }

    private void SetMidiStatus(string text)
    {
        foreach (var block in _midiStatusTexts) { block.Text = text; block.ToolTip = text; }
    }

    /// <summary>Rescans the devices (hot-plug): refreshes the lists and opens or closes the keyboard as it appears or goes.</summary>
    private void RescanMidi()
    {
        if (_midi is null) { return; }
        var names = string.Join("|", _midi.GetDevices().Select(d => d.Name));
        if (names != _midiDeviceNames) { RefreshMidiDevices(); }
        if (!_musicActive) { return; }
        if (_midi.IsOpen && !_midi.GetDevices().Any(d => d.Name == _midi.OpenDeviceName))
        {
            _midi.Close();
            SetMidiStatus("The MIDI keyboard was unplugged.");
        }

        if (!_midi.IsOpen) { OpenMidi(); }
    }

    private void RefreshMidiDevices()
    {
        if (_midi is null) { return; }
        var devices = _midi.GetDevices();
        _midiDeviceNames = string.Join("|", devices.Select(d => d.Name));
        _midiUpdating = true;
        foreach (var box in _midiDeviceBoxes)
        {
            box.ItemsSource = devices.Select(d => d.Name).ToArray();
            box.IsEnabled = devices.Count > 0;
            box.ToolTip = devices.Count > 0 ? "MIDI input device" : "No MIDI input device found. Connect a MIDI keyboard and press Rescan.";
            box.SelectedItem = devices.Any(d => d.Name == _midiSettings.DeviceName) ? _midiSettings.DeviceName : devices.FirstOrDefault()?.Name;
        }

        _midiUpdating = false;
        foreach (var button in _midiRecButtons)
        {
            button.IsEnabled = devices.Count > 0 && _midiSettings.Enabled;
            button.ToolTip = devices.Count > 0 ? "Record from the MIDI keyboard: count-in, then the pattern (or song) plays and played notes are quantised into the rows. Undo removes the whole take." : "No MIDI input device found, recording is disabled.";
        }

        if (devices.Count == 0) { SetMidiStatus("No MIDI input device found."); }
    }

    private void SyncMidiBoxes(string name)
    {
        _midiUpdating = true;
        foreach (var box in _midiDeviceBoxes) { box.SelectedItem = name; }
        _midiUpdating = false;
    }

    private void OpenMidi()
    {
        if (_midi is null || !_midiSettings.Enabled || _midi.IsOpen) { return; }
        var devices = _midi.GetDevices();
        var device = devices.FirstOrDefault(d => d.Name == _midiSettings.DeviceName) ?? (_midiSettings.DeviceName.Length == 0 ? devices.FirstOrDefault() : null);
        if (device is null)
        {
            SetMidiStatus(devices.Count == 0 ? "No MIDI input device found." : $"'{_midiSettings.DeviceName}' is not connected.");
            return;
        }

        SetMidiStatus(_midi.Open(device.Index, out var error) ? $"Listening to {device.Name}." : error ?? "The device could not be opened.");
    }

    private void CloseMidi()
    {
        if (_midi is { IsOpen: true }) { _midi.Close(); SetMidiStatus("MIDI input is closed while another editor is active."); }
    }

    /// <summary>One incoming message (UI thread): monitoring, step entry, recording, program change and controllers.</summary>
    internal void HandleMidiMessage(MidiMessage message)
    {
        if (!_midiSettings.Enabled || !_midiSettings.Accepts(message)) { return; }
        SetMidiLeds(true);
        _midiLedTimer?.Stop();
        _midiLedTimer?.Start();

        if (_midiRecording && _midiRecorder is not null)
        {
            _midiRecorder.Feed(message with { TimestampMs = message.TimestampMs - _midiTakeStartMs });
            return; // the song plays through the preview player: no extra monitoring while recording
        }

        var pattern = CurrentSoundPattern();
        switch (message.Kind)
        {
            case MidiKind.NoteOn:
                var instrument = Math.Clamp(_soundInstrumentBox!.SelectedIndex, 0, Math.Max(0, _sound.Instruments.Count - 1));
                var volume = _midiSettings.VelocityToVolume ? MidiRecorder.VolumeOf(message.Data2) : 15;
                if (pattern is not null && _midiSettings.StepEntry && _sEntry && _soundTab is not null && ReferenceEquals(WorkspaceTabs.SelectedItem, _soundTab))
                {
                    if (_midiStep.HeldCount == 0) { PushSoundUndo(); }
                    var step = _midiStep.NoteOn(pattern, _sRow, _sChan, message.Data1, message.Data2, instrument, _midiSettings, _sound.ChannelCount);
                    if (step.Written)
                    {
                        UpdateCellText(pattern, step.Row, step.Channel);
                        if (step.Advance) { MoveSoundCursor(_sStep, 0, 0, false); }
                    }
                }

                PreviewNote(new SoundNote { Pitch = message.Data1, Instrument = instrument, Volume = volume });
                break;
            case MidiKind.NoteOff:
                if (pattern is not null && _midiSettings.StepEntry && _sEntry)
                {
                    var written = _midiStep.NoteOff(pattern, message.Data1, _sRow, _sChan, _midiSettings);
                    if (written is { } row && _sSeg is not null) { UpdateCellText(pattern, row, _sChan); }
                }

                break;
            case MidiKind.ProgramChange when _midiSettings.ProgramChangeSelectsInstrument && _sound.Instruments.Count > 0:
                _soundInstrumentBox!.SelectedIndex = message.Data1 % _sound.Instruments.Count;
                break;
            case MidiKind.ControlChange when _midiSettings.ControllerMixer:
                if (message.Data1 == 7) { SoundMixer.SetVolume(_sound, Math.Clamp(_sChan, 0, _sound.ChannelCount - 1), message.Data2 * 15 / 127); BuildMixer(); }
                else if (message.Data1 is >= 20 and <= 27 && message.Data1 - 20 < _sound.ChannelCount) { SoundMixer.SetMute(_sound, message.Data1 - 20, message.Data2 >= 64); BuildMixer(); UpdateChannelHeaders(); }
                break;
        }
    }

    /// <summary>Starts a take: count-in and click, then the pattern or song plays while the keyboard is recorded.</summary>
    private void StartMidiRecord()
    {
        if (_midiRecording) { StopSound(); return; }
        if (_midi is null || _midi.GetDevices().Count == 0 || !_midiSettings.Enabled) { _soundStatus!.Text = "No MIDI input device is available for recording."; return; }
        if (!_midi.IsOpen) { OpenMidi(); }
        if (!_midi.IsOpen) { _soundStatus!.Text = "The MIDI keyboard could not be opened."; return; }
        BeginMidiTake(_midi.NowMs);
    }

    /// <summary>Common part of a take; <paramref name="nowMs"/> is the clock of the incoming message timestamps.</summary>
    internal void BeginMidiTake(double nowMs)
    {
        ReadOrderBox();
        var wholeSong = _midiScopeBox?.SelectedIndex == 1;
        var project = wholeSong ? SoundProject.FromJson(_sound.ToJson()) : SinglePatternSong();
        if (project.Order.Count == 0) { _soundStatus!.Text = "The order list is empty."; return; }
        var (pcm, rate) = RenderSoundPreview(project);
        var msPerBeat = MidiRecorder.MsPerRow(_sound) * _sound.RowsPerBeat;
        var countIn = _midiSettings.CountInBeats;
        var mixed = MidiMetronome.Mix(pcm, rate, msPerBeat, countIn, _midiSettings.Metronome);
        _midiCountInMs = countIn * msPerBeat;
        _midiTakeDurationMs = pcm.Length * 1000.0 / rate;
        _midiTakePatterns = wholeSong ? _sound.Order.Select(i => _sound.Patterns[i]).ToList() : [_sound.Patterns[Math.Max(0, _soundPatternBox!.SelectedIndex)]];
        _midiRecorder = new MidiRecorder(_sound, _midiSettings, Math.Max(0, _soundInstrumentBox!.SelectedIndex));
        _midiTakeStartMs = nowMs + _midiCountInMs;
        _midiRecording = true;
        _soundPlayFrames = SoundSequencer.Run(project);
        _soundLastPatternOnly = !wholeSong;
        PlaySound(mixed, rate, null);
        _soundClock.Restart();
        _soundTimer!.Start();
        _soundStatus!.Text = $"Recording: {countIn}-beat count-in, then {_midiTakeDurationMs / 1000:0.0} s. Play the keyboard; Stop ends the take early.";
    }

    /// <summary>Commits the take as one undo step.</summary>
    private void FinishMidiRecord()
    {
        if (!_midiRecording || _midiRecorder is null || _midiTakePatterns is null) { return; }
        _midiRecording = false;
        var recorder = _midiRecorder;
        var patterns = _midiTakePatterns;
        _midiRecorder = null;
        _midiTakePatterns = null;
        recorder.Finish(_midiTakeDurationMs);
        if (recorder.NoteCount == 0) { _soundStatus!.Text = "Nothing was played."; return; }
        PushSoundUndo();
        var result = recorder.Commit(patterns);
        RefreshSoundLists(Math.Max(0, _soundPatternBox!.SelectedIndex));
        _soundStatus!.Text = result.Describe() + " Undo removes the take.";
    }

    // ---------------------------------------------------------------- self-test helpers

    /// <summary>Screenshot helper: loads the chip's test tune and picks the document view.</summary>
    internal void SmokePrepareMusicShot(bool tune, int view)
    {
        if (tune) { ApplyImportedSound(SoundDefaultTunes.Create(SoundChipId), keepEffects: true); }
        if (Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_MUSICWARN") == "1") { _soundGenericBox!.IsChecked = true; UpdatePlaybackWarning(); }
        _soundViews!.SelectedIndex = Math.Clamp(view, 0, 2);
        UpdateLayout();
        RefreshSoundView();
    }

    /// <summary>Smoke-test check of the Music designer shell: the ribbon tab and the panes follow the document and the mixer, recorder and MIDI paths work.</summary>
    internal string? SelfTestMusicDesigner()
    {
        if (_musicRibbonTab is null || _soundTab is null || !SoundEditorAvailability.IsVisible(AssetPlatformId)) { return "the Music designer is not available on this platform."; }
        WorkspaceTabs.SelectedItem = _soundTab;
        UpdateLayout();
        if (_musicRibbonTab.Visibility != Visibility.Visible) { return "the Music ribbon tab is not shown for the Sound document."; }
        foreach (var id in DockIds.MusicPanes)
        {
            if (!WorkspaceTabs.IsShown(id)) { return $"the {id} pane is not shown with the Sound document."; }
        }

        if (_mixerStrips!.Children.Count != _sound.ChannelCount) { return "the mixer has no strip per channel."; }
        if (_soundInstrumentBox!.Items.Count != _sound.Instruments.Count) { return "the instrument list does not list the instruments."; }

        // keyboard: step entry, chord, undo as one step, then a recording take
        var pattern = CurrentSoundPattern()!;
        var before = _sound.ToJson();
        _sRow = 0; _sChan = 0; _sField = 0; _sAnchorRow = 0; _sAnchorChan = 0;
        var settings = _midiSettings;
        var saved = (settings.Enabled, settings.StepEntry, settings.Channel);
        settings.Enabled = true; settings.StepEntry = true; settings.Channel = 0;
        try
        {
            HandleMidiMessage(MidiMessage.NoteOn(0, 0, 60, 100));
            HandleMidiMessage(MidiMessage.NoteOn(1, 0, 64, 100));
            HandleMidiMessage(MidiMessage.NoteOff(2, 0, 60));
            HandleMidiMessage(MidiMessage.NoteOff(3, 0, 64));
            if (pattern.Channels[0][0].Pitch != 60 || pattern.Channels[1][0].Pitch != 64) { return "MIDI step entry did not write the chord."; }
            SoundUndo();
            if (_sound.ToJson() != before) { return "undo did not take back the MIDI step entry."; }

            BeginMidiTake(0);
            if (!_midiRecording) { return "a MIDI take did not start."; }
            var msPerRow = MidiRecorder.MsPerRow(_sound);
            HandleMidiMessage(MidiMessage.NoteOn(_midiTakeStartMs + 2 * msPerRow, 0, 62, 110));
            HandleMidiMessage(MidiMessage.NoteOff(_midiTakeStartMs + 4 * msPerRow, 0, 62));
            StopSound();
            if (_midiRecording) { return "the MIDI take did not end."; }
            if (!_sound.Patterns.SelectMany(p => p.Channels).Any(c => c.Count > 2 && c[2].Pitch == 62)) { return "the recorded note is not in the pattern."; }
            SoundUndo();
            if (_sound.ToJson() != before) { return "undo did not remove the whole take."; }
        }
        finally
        {
            (settings.Enabled, settings.StepEntry, settings.Channel) = saved;
            StopSound();
        }

        foreach (var view in new[] { 1, 2, 0 })
        {
            _soundViews!.SelectedIndex = view;
            UpdateLayout();
        }

        var other = WorkspaceTabs.Items.First(tab => tab != _soundTab && tab.Visibility == Visibility.Visible);
        WorkspaceTabs.SelectedItem = other;
        UpdateLayout();
        if (_musicRibbonTab.Visibility == Visibility.Visible) { return "the Music ribbon tab stays after leaving the Sound document."; }
        foreach (var id in DockIds.MusicPanes)
        {
            if (WorkspaceTabs.IsShown(id)) { return $"the {id} pane stays after leaving the Sound document."; }
        }

        WorkspaceTabs.SelectedItem = _soundTab;
        return null;
    }
}
