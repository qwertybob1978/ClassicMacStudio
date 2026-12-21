using System.Globalization;
using System.IO;
using System.Media;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.App;

/// <summary>
/// The Sound tab: a chip-aware tracker (patterns x channels, order list, instruments, effects) with PCM preview
/// and per-target export (SID, Paula/MOD, PC speaker, AdLib, PSG, Apple II speaker, Mac snd).
/// </summary>
public partial class MainWindow
{
    private SoundProject _sound = SoundProject.CreateDefault();
    private TabItem? _soundTab;
    private ComboBox? _soundFormatBox;
    private ComboBox? _soundPatternBox;
    private ComboBox? _soundInstrumentBox;
    private ComboBox? _soundEffectBox;
    private TextBox? _soundNameBox;
    private TextBox? _soundOrderBox;
    private TextBox? _soundTempoBox;
    private TextBlock? _soundStatus;
    private Grid? _soundGrid;
    private StackPanel? _soundInstrumentPanel;
    private StackPanel? _soundEffectPanel;
    private SoundPlayer? _soundPlayer;
    private bool _soundUpdating;

    private static readonly Regex SoundNoteRegex = new(@"^([A-G][-#])(\d)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private void InitializeSoundEditor()
    {
        _soundFormatBox = new ComboBox { MinWidth = 160, Margin = new Thickness(4) };
        _soundPatternBox = new ComboBox { MinWidth = 100, Margin = new Thickness(4) };
        _soundInstrumentBox = new ComboBox { MinWidth = 120, Margin = new Thickness(4) };
        _soundEffectBox = new ComboBox { MinWidth = 120, Margin = new Thickness(4) };
        _soundNameBox = new TextBox { Text = _sound.Name, Width = 110, Margin = new Thickness(4) };
        _soundOrderBox = new TextBox { Width = 140, Margin = new Thickness(4), ToolTip = "Order list: pattern numbers separated by spaces" };
        _soundTempoBox = new TextBox { Text = "120", Width = 40, Margin = new Thickness(4), ToolTip = "Tempo (BPM)" };
        _soundStatus = new TextBlock { Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        _soundStatus.SetResourceReference(TextBlock.ForegroundProperty, "Theme.MutedText");
        _soundGrid = new Grid { Margin = new Thickness(8) };
        _soundInstrumentPanel = new StackPanel { Orientation = Orientation.Horizontal };
        _soundEffectPanel = new StackPanel { Orientation = Orientation.Horizontal };

        Button Make(string text, RoutedEventHandler handler)
        {
            var button = new Button { Content = text, Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2) };
            button.Click += handler;
            return button;
        }

        var toolbar = new WrapPanel { Margin = new Thickness(4) };
        foreach (UIElement element in new UIElement[]
        {
            _soundFormatBox, _soundNameBox, new TextBlock { Text = "BPM", VerticalAlignment = VerticalAlignment.Center }, _soundTempoBox,
            new TextBlock { Text = "Order", VerticalAlignment = VerticalAlignment.Center }, _soundOrderBox,
            Make("Play song", (_, _) => PlaySound(SoundSynth.RenderSong(_sound))),
            Make("Stop", (_, _) => _soundPlayer?.Stop()),
            Make("Save", SaveSound_Click), Make("Load", LoadSound_Click), Make("Export", ExportSound_Click),
            _soundStatus,
        })
        {
            toolbar.Children.Add(element);
        }

        var patternBar = new WrapPanel { Margin = new Thickness(4) };
        foreach (UIElement element in new UIElement[]
        {
            new TextBlock { Text = "Pattern", VerticalAlignment = VerticalAlignment.Center }, _soundPatternBox,
            Make("Add pattern", (_, _) => { _sound.Patterns.Add(SoundPattern.Create("Pattern " + _sound.Patterns.Count, 16, _sound.ChannelCount)); RefreshSoundLists(_sound.Patterns.Count - 1); }),
            Make("Play pattern", (_, _) => PlaySound(SoundSynth.RenderSong(SinglePatternSong()))),
        })
        {
            patternBar.Children.Add(element);
        }

        var instrumentBar = new WrapPanel { Margin = new Thickness(4) };
        instrumentBar.Children.Add(new TextBlock { Text = "Instrument", VerticalAlignment = VerticalAlignment.Center });
        instrumentBar.Children.Add(_soundInstrumentBox);
        instrumentBar.Children.Add(Make("Add", (_, _) => { _sound.Instruments.Add(new SoundInstrument { Name = "Instrument " + _sound.Instruments.Count }); RefreshSoundLists(); _soundInstrumentBox.SelectedIndex = _sound.Instruments.Count - 1; }));
        instrumentBar.Children.Add(_soundInstrumentPanel);

        var effectBar = new WrapPanel { Margin = new Thickness(4) };
        effectBar.Children.Add(new TextBlock { Text = "Effect", VerticalAlignment = VerticalAlignment.Center });
        effectBar.Children.Add(_soundEffectBox);
        effectBar.Children.Add(Make("Add", (_, _) => { _sound.Effects.Add(new SoundEffect { Name = "Effect " + _sound.Effects.Count }); RefreshSoundLists(); _soundEffectBox.SelectedIndex = _sound.Effects.Count - 1; }));
        effectBar.Children.Add(Make("Play", (_, _) => { if (_soundEffectBox.SelectedIndex >= 0) { PlaySound(SoundSynth.RenderEffect(_sound.Effects[_soundEffectBox.SelectedIndex])); } }));
        effectBar.Children.Add(_soundEffectPanel);

        var top = new StackPanel();
        top.Children.Add(toolbar);
        top.Children.Add(patternBar);
        top.Children.Add(instrumentBar);
        top.Children.Add(effectBar);
        var layout = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        layout.Children.Add(top);
        layout.Children.Add(new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _soundGrid });

        _soundPatternBox.SelectionChanged += (_, _) => { if (!_soundUpdating) { BuildSoundGrid(); } };
        _soundInstrumentBox.SelectionChanged += (_, _) => { if (!_soundUpdating) { BuildInstrumentFields(); } };
        _soundEffectBox.SelectionChanged += (_, _) => { if (!_soundUpdating) { BuildEffectFields(); } };
        _soundOrderBox.LostFocus += (_, _) => ReadOrderBox();
        _soundTempoBox.LostFocus += (_, _) => { if (int.TryParse(_soundTempoBox.Text, out var bpm) && bpm is >= 20 and <= 400) { _sound.Tempo = bpm; } else { _soundTempoBox.Text = _sound.Tempo.ToString(CultureInfo.InvariantCulture); } };
        _soundNameBox.LostFocus += (_, _) => _sound.Name = string.IsNullOrWhiteSpace(_soundNameBox.Text) ? "sound1" : _soundNameBox.Text.Trim();

        _soundTab = new TabItem { Header = "Sound", Content = layout, Visibility = Visibility.Collapsed };
        WorkspaceTabs.Items.Add(_soundTab);
        RefreshSoundLists();
    }

    /// <summary>Shows the Sound tab and the platform's export formats; called from ApplyPlatformEditors.</summary>
    private void ApplySoundEditor()
    {
        if (_soundTab is null)
        {
            return;
        }

        var formats = SoundEditorAvailability.Formats(_platform.Id);
        _soundFormatBox!.ItemsSource = formats;
        _soundFormatBox.SelectedIndex = formats.Count > 0 ? 0 : -1;
        _soundTab.Visibility = formats.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private SoundProject SinglePatternSong()
    {
        var json = SoundProject.FromJson(_sound.ToJson());
        json.Order = [Math.Max(0, _soundPatternBox!.SelectedIndex)];
        return json;
    }

    private void RefreshSoundLists(int pattern = -1)
    {
        _soundUpdating = true;
        var p = pattern >= 0 ? pattern : Math.Max(0, _soundPatternBox!.SelectedIndex);
        _soundPatternBox!.ItemsSource = _sound.Patterns.Select((x, i) => $"{i:00} {x.Name}").ToList();
        _soundPatternBox.SelectedIndex = Math.Min(p, _sound.Patterns.Count - 1);
        var ins = Math.Max(0, _soundInstrumentBox!.SelectedIndex);
        _soundInstrumentBox.ItemsSource = _sound.Instruments.Select((x, i) => $"{i:00} {x.Name}").ToList();
        _soundInstrumentBox.SelectedIndex = Math.Min(ins, _sound.Instruments.Count - 1);
        var fx = Math.Max(0, _soundEffectBox!.SelectedIndex);
        _soundEffectBox.ItemsSource = _sound.Effects.Select((x, i) => $"{i:00} {x.Name}").ToList();
        _soundEffectBox.SelectedIndex = Math.Min(fx, _sound.Effects.Count - 1);
        _soundOrderBox!.Text = string.Join(" ", _sound.Order);
        _soundTempoBox!.Text = _sound.Tempo.ToString(CultureInfo.InvariantCulture);
        _soundNameBox!.Text = _sound.Name;
        _soundUpdating = false;
        BuildSoundGrid();
        BuildInstrumentFields();
        BuildEffectFields();
    }

    private void ReadOrderBox()
    {
        var order = new List<int>();
        foreach (var part in _soundOrderBox!.Text.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries))
        {
            if (int.TryParse(part, out var value) && value >= 0 && value < _sound.Patterns.Count)
            {
                order.Add(value);
            }
        }

        _sound.Order = order;
        _soundOrderBox.Text = string.Join(" ", order);
    }

    internal static string FormatSoundNote(SoundNote note) => note.Pitch switch
    {
        SoundNote.Empty => "---",
        SoundNote.Off => "OFF",
        _ => $"{SoundTables.NoteName(note.Pitch)} {note.Instrument:X2} {note.Volume:X}",
    };

    /// <summary>Parses "C-4 01 F", "OFF" or "---" (instrument and volume optional); null when invalid.</summary>
    internal static SoundNote? ParseSoundNote(string text)
    {
        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || parts[0] == "---") { return new SoundNote(); }
        if (parts[0].Equals("OFF", StringComparison.OrdinalIgnoreCase)) { return new SoundNote { Pitch = SoundNote.Off }; }
        var match = SoundNoteRegex.Match(parts[0]);
        if (!match.Success) { return null; }
        var names = new[] { "C-", "C#", "D-", "D#", "E-", "F-", "F#", "G-", "G#", "A-", "A#", "B-" };
        var semitone = Array.IndexOf(names, match.Groups[1].Value.ToUpperInvariant());
        var pitch = (int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) + 1) * 12 + semitone;
        var note = new SoundNote { Pitch = pitch };
        if (parts.Length > 1 && int.TryParse(parts[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var ins)) { note.Instrument = ins; }
        if (parts.Length > 2 && int.TryParse(parts[2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var vol)) { note.Volume = vol; }
        return pitch is >= 0 and <= 127 && note.Instrument < Math.Max(1, _soundInstrumentCountForParse) && note.Volume is >= 0 and <= 15 ? note : null;
    }

    private static int _soundInstrumentCountForParse = 1;

    private void BuildSoundGrid()
    {
        _soundGrid!.Children.Clear();
        _soundGrid.RowDefinitions.Clear();
        _soundGrid.ColumnDefinitions.Clear();
        if (_soundPatternBox!.SelectedIndex < 0 || _soundPatternBox.SelectedIndex >= _sound.Patterns.Count)
        {
            return;
        }

        var pattern = _sound.Patterns[_soundPatternBox.SelectedIndex];
        _soundGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        for (var c = 0; c < pattern.Channels.Count; c++)
        {
            _soundGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        }

        for (var r = 0; r < pattern.Rows; r++)
        {
            _soundGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var label = new TextBlock { Text = r.ToString("X2", CultureInfo.InvariantCulture), Margin = new Thickness(2), FontFamily = new System.Windows.Media.FontFamily("Consolas") };
            Grid.SetRow(label, r);
            _soundGrid.Children.Add(label);
            for (var c = 0; c < pattern.Channels.Count; c++)
            {
                var row = r;
                var channel = pattern.Channels[c];
                var box = new TextBox { Text = FormatSoundNote(channel[r]), Width = 80, FontFamily = new System.Windows.Media.FontFamily("Consolas"), Margin = new Thickness(1) };
                box.LostFocus += (_, _) =>
                {
                    _soundInstrumentCountForParse = _sound.Instruments.Count;
                    var parsed = ParseSoundNote(box.Text);
                    if (parsed is not null)
                    {
                        channel[row] = parsed;
                        if (parsed.Pitch >= 0 && _soundFormatBox?.SelectedItem is SoundExportFormat) { PreviewNote(parsed); }
                    }

                    box.Text = FormatSoundNote(channel[row]);
                };
                Grid.SetRow(box, r);
                Grid.SetColumn(box, c + 1);
                _soundGrid.Children.Add(box);
            }
        }
    }

    private void PreviewNote(SoundNote note)
    {
        if (_sound.Instruments.Count == 0 || note.Instrument >= _sound.Instruments.Count) { return; }
        var one = new SoundProject { Tempo = 120, RowsPerBeat = 2, ChannelCount = 1, Instruments = _sound.Instruments, Order = [0] };
        var pattern = SoundPattern.Create("p", 2, 1);
        pattern.Channels[0][0] = note;
        one.Patterns.Add(pattern);
        PlaySound(SoundSynth.RenderSong(one));
    }

    private void BuildInstrumentFields()
    {
        _soundInstrumentPanel!.Children.Clear();
        if (_soundInstrumentBox!.SelectedIndex < 0 || _soundInstrumentBox.SelectedIndex >= _sound.Instruments.Count)
        {
            return;
        }

        var ins = _sound.Instruments[_soundInstrumentBox.SelectedIndex];
        AddSoundField(_soundInstrumentPanel, "Name", ins.Name, v => { ins.Name = v; });
        AddSoundCombo(_soundInstrumentPanel, Enum.GetValues<SoundWaveform>(), ins.Waveform, v => ins.Waveform = v);
        AddSoundField(_soundInstrumentPanel, "A ms", ins.AttackMs.ToString(CultureInfo.InvariantCulture), v => { if (int.TryParse(v, out var n) && n >= 0) { ins.AttackMs = n; } });
        AddSoundField(_soundInstrumentPanel, "D ms", ins.DecayMs.ToString(CultureInfo.InvariantCulture), v => { if (int.TryParse(v, out var n) && n >= 0) { ins.DecayMs = n; } });
        AddSoundField(_soundInstrumentPanel, "S 0-15", ins.Sustain.ToString(CultureInfo.InvariantCulture), v => { if (int.TryParse(v, out var n) && n is >= 0 and <= 15) { ins.Sustain = n; } });
        AddSoundField(_soundInstrumentPanel, "R ms", ins.ReleaseMs.ToString(CultureInfo.InvariantCulture), v => { if (int.TryParse(v, out var n) && n >= 0) { ins.ReleaseMs = n; } });
        AddSoundField(_soundInstrumentPanel, "Pulse", ins.PulseWidth.ToString("0.##", CultureInfo.InvariantCulture), v => { if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && n is >= 0 and <= 1) { ins.PulseWidth = n; } });
    }

    private void BuildEffectFields()
    {
        _soundEffectPanel!.Children.Clear();
        if (_soundEffectBox!.SelectedIndex < 0 || _soundEffectBox.SelectedIndex >= _sound.Effects.Count)
        {
            return;
        }

        var fx = _sound.Effects[_soundEffectBox.SelectedIndex];
        double D(string v, double fallback) => double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && n > 0 ? n : fallback;
        int I(string v, int fallback, int max) => int.TryParse(v, out var n) && n >= 0 && n <= max ? n : fallback;
        AddSoundField(_soundEffectPanel, "Name", fx.Name, v => fx.Name = v);
        AddSoundCombo(_soundEffectPanel, Enum.GetValues<SoundWaveform>(), fx.Waveform, v => fx.Waveform = v);
        AddSoundField(_soundEffectPanel, "Start Hz", fx.StartHz.ToString("0.##", CultureInfo.InvariantCulture), v => fx.StartHz = D(v, fx.StartHz));
        AddSoundField(_soundEffectPanel, "End Hz", fx.EndHz.ToString("0.##", CultureInfo.InvariantCulture), v => fx.EndHz = D(v, fx.EndHz));
        AddSoundField(_soundEffectPanel, "Length ms", fx.DurationMs.ToString(CultureInfo.InvariantCulture), v => { var n = I(v, fx.DurationMs, 20000); fx.DurationMs = Math.Max(1, n); });
        AddSoundField(_soundEffectPanel, "A ms", fx.AttackMs.ToString(CultureInfo.InvariantCulture), v => fx.AttackMs = I(v, fx.AttackMs, 20000));
        AddSoundField(_soundEffectPanel, "D ms", fx.DecayMs.ToString(CultureInfo.InvariantCulture), v => fx.DecayMs = I(v, fx.DecayMs, 20000));
        AddSoundField(_soundEffectPanel, "S 0-15", fx.Sustain.ToString(CultureInfo.InvariantCulture), v => fx.Sustain = I(v, fx.Sustain, 15));
        AddSoundField(_soundEffectPanel, "R ms", fx.ReleaseMs.ToString(CultureInfo.InvariantCulture), v => fx.ReleaseMs = I(v, fx.ReleaseMs, 20000));
        AddSoundField(_soundEffectPanel, "Vol 0-15", fx.Volume.ToString(CultureInfo.InvariantCulture), v => fx.Volume = I(v, fx.Volume, 15));
    }

    private static void AddSoundField(StackPanel panel, string label, string value, Action<string> apply)
    {
        panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(6, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center });
        var box = new TextBox { Text = value, MinWidth = 44, Margin = new Thickness(1) };
        box.LostFocus += (_, _) => apply(box.Text);
        panel.Children.Add(box);
    }

    private static void AddSoundCombo<T>(StackPanel panel, T[] values, T selected, Action<T> apply)
    {
        var combo = new ComboBox { ItemsSource = values, SelectedItem = selected, Margin = new Thickness(4, 1, 1, 1) };
        combo.SelectionChanged += (_, _) => { if (combo.SelectedItem is T value) { apply(value); } };
        panel.Children.Add(combo);
    }

    private void PlaySound(short[] pcm)
    {
        try
        {
            _soundPlayer?.Stop();
            var path = Path.Combine(Path.GetTempPath(), "cms-sound-preview.wav");
            File.WriteAllBytes(path, SoundSynth.ToWav(pcm));
            _soundPlayer = new SoundPlayer(path);
            _soundPlayer.Play();
            _soundStatus!.Text = $"Playing {pcm.Length / (double)SoundSynth.DefaultRate:0.0} s (host synth preview, not chip-exact)";
        }
        catch (Exception error) when (error is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            _soundStatus!.Text = "Preview failed: " + error.Message;
        }
    }

    private bool TryGetSoundPath(string extension, out string path)
    {
        path = string.Empty;
        if (AssetsDirectory is not { } directory)
        {
            _soundStatus!.Text = "Open or save a project first; assets are stored beside it.";
            return false;
        }

        Directory.CreateDirectory(directory);
        path = Path.Combine(directory, _sound.Name + extension);
        return true;
    }

    private void SaveSound_Click(object sender, RoutedEventArgs e)
    {
        ReadOrderBox();
        if (TryGetSoundPath(SoundProject.Extension, out var path))
        {
            _sound.Save(path);
            _soundStatus!.Text = "Saved " + Path.GetFileName(path);
            RefreshProjectTree();
        }
    }

    private void LoadSound_Click(object sender, RoutedEventArgs e)
    {
        _sound.Name = string.IsNullOrWhiteSpace(_soundNameBox!.Text) ? "sound1" : _soundNameBox.Text.Trim();
        if (!TryGetSoundPath(SoundProject.Extension, out var path))
        {
            return;
        }

        try
        {
            _sound = SoundProject.Load(path);
            RefreshSoundLists(0);
            _soundStatus!.Text = "Loaded " + Path.GetFileName(path);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or System.Text.Json.JsonException)
        {
            _soundStatus!.Text = "Could not load: " + error.Message;
        }
    }

    private void ExportSound_Click(object sender, RoutedEventArgs e)
    {
        ReadOrderBox();
        if (_soundFormatBox!.SelectedItem is not SoundExportFormat format || AssetsDirectory is not { } directory)
        {
            _soundStatus!.Text = "Open or save a project first; assets are stored beside it.";
            return;
        }

        try
        {
            Directory.CreateDirectory(directory);
            var files = SoundExporters.Export(_sound, format);
            foreach (var file in files)
            {
                File.WriteAllBytes(Path.Combine(directory, file.FileName), file.Data);
            }

            _soundStatus!.Text = "Exported " + string.Join(", ", files.Select(f => f.FileName));
            RefreshProjectTree();
        }
        catch (ArgumentException error)
        {
            _soundStatus!.Text = error.Message;
        }
    }

    /// <summary>Smoke-test check: the tab shows for platforms with a sound chip only and builds its grid.</summary>
    internal string? SelfTestSound()
    {
        var original = _platform;
        try
        {
            foreach (var id in new[] { "c64", "amiga", "apple2", "dos-x86", "cpm-z80", "mac" })
            {
                ApplyPlatform(DesignerPlatforms.For(id));
                if ((_soundTab!.Visibility == Visibility.Visible) != SoundEditorAvailability.IsVisible(id))
                {
                    return $"{id}: wrong Sound tab visibility.";
                }
            }

            return _soundGrid!.Children.Count == 0 ? "Sound grid is empty." : null;
        }
        finally
        {
            ApplyPlatform(original);
        }
    }
}
