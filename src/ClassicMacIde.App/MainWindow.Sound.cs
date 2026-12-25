using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.App;

/// <summary>
/// The Sound tab: a chip-aware tracker. This file holds the toolbar, lists, playback, files and export; the pattern grid and keyboard
/// entry are in MainWindow.SoundTracker.cs and the per-chip instrument editors in MainWindow.SoundInstruments.cs.
/// </summary>
public partial class MainWindow
{
    private SoundProject _sound = SoundProject.CreateDefault();
    private TabItem? _soundTab;
    private ComboBox? _soundFormatBox;
    private ComboBox? _soundChipBox;
    private ComboBox? _soundCardBox;
    private ComboBox? _soundPatternBox;
    private ListBox? _soundInstrumentBox;
    private ComboBox? _soundEffectBox;
    private TextBox? _soundNameBox;
    private TextBox? _soundOrderBox;
    private TextBox? _soundTempoBox;
    private TextBox? _soundRowsBox;
    private TextBox? _soundSpeedBox;
    private TextBlock? _soundStatus;
    private TextBlock? _soundCardInfo;
    private CheckBox? _soundGenericBox;
    private StackPanel? _soundInstrumentPanel;
    private WrapPanel? _soundEffectPanel;
    private readonly WaveOutPlayer _soundOut = new();
    private readonly SoundTransport _soundTransport = new();
    private (short[] Pcm, int Rate)? _soundBuffer;
    private IReadOnlyList<AudioOutputDevice> _soundDevices = [];
    private ComboBox? _soundDeviceBox;
    private TextBlock? _soundTimeText;
    private Border? _soundWarningBanner;
    private TextBlock? _soundWarningText;
    private bool _soundUpdating;
    private string _soundPlatformId = string.Empty;
    private DispatcherTimer? _soundTimer;
    private IReadOnlyList<TickFrame>? _soundPlayFrames;
    /// <summary>Pattern numbers of the order list that is playing, so the grid can follow the song.</summary>
    private List<int>? _soundPlayOrder;
    private readonly Stopwatch _soundClock = new();

    private string SoundChipId => !string.IsNullOrEmpty(_sound.ChipId) && SoundChips.ById(_sound.ChipId) is not null
        ? _sound.ChipId
        : SoundChips.For(_soundPlatformId).FirstOrDefault()?.Id ?? string.Empty;

    /// <summary>The sound card chosen for the Sound tab (pass it as <c>EmulatorRunRequest.SoundCardId</c> when starting an emulator).</summary>
    internal string? SelectedSoundCardId => string.IsNullOrEmpty(_sound.SoundCardId) ? null : _sound.SoundCardId;

    private void InitializeSoundEditor()
    {
        _soundFormatBox = new ComboBox { MinWidth = 150, Margin = new Thickness(4) };
        _soundChipBox = new ComboBox { MinWidth = 200, Margin = new Thickness(4), DisplayMemberPath = "Name", ToolTip = "Sound chip the song is written for" };
        _soundCardBox = new ComboBox { MinWidth = 200, Margin = new Thickness(4), DisplayMemberPath = "Name", ToolTip = "Sound card presented to the emulator" };
        _soundPatternBox = new ComboBox { MinWidth = 100, Margin = new Thickness(4) };
        _soundInstrumentBox = new ListBox();
        _soundEffectBox = new ComboBox { MinWidth = 120, Margin = new Thickness(4) };
        _soundNameBox = new TextBox { Text = _sound.Name, Width = 110, Margin = new Thickness(4) };
        _soundOrderBox = new TextBox { Width = 140, Margin = new Thickness(4), ToolTip = "Order list: pattern numbers separated by spaces" };
        _soundTempoBox = new TextBox { Text = "120", Width = 40, Margin = new Thickness(4), ToolTip = "Tempo (BPM)" };
        _soundSpeedBox = new TextBox { Text = "0", Width = 30, Margin = new Thickness(4), ToolTip = "Ticks per row (0 = from tempo)" };
        _soundRowsBox = new TextBox { Text = "16", Width = 36, Margin = new Thickness(4), ToolTip = "Rows of the current pattern" };
        _soundStatus = new TextBlock { Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        _soundStatus.SetResourceReference(TextBlock.ForegroundProperty, "Theme.MutedText");
        _soundCardInfo = new TextBlock { Margin = new Thickness(8, 0, 8, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 900 };
        _soundCardInfo.SetResourceReference(TextBlock.ForegroundProperty, "Theme.MutedText");
        _soundGenericBox = new CheckBox { Content = "Generic synth", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4), ToolTip = "Preview with the generic synth instead of the chip model" };
        _soundDeviceBox = new ComboBox { MinWidth = 150, MaxWidth = 220, Margin = new Thickness(2, 1, 2, 1), DisplayMemberPath = "Name", ToolTip = "Audio output device used for the preview (saved in the settings)" };
        System.Windows.Automation.AutomationProperties.SetName(_soundDeviceBox, "Output device");
        _soundTimeText = new TextBlock { Text = _soundTransport.Display, MinWidth = 96, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0), FontFamily = new System.Windows.Media.FontFamily("Consolas"), ToolTip = "Position / length of the rendered preview" };
        _soundWarningText = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6, 3, 6, 3), Foreground = System.Windows.Media.Brushes.Black };
        _soundWarningBanner = new Border { Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xFF, 0xE0, 0x82)), BorderBrush = System.Windows.Media.Brushes.DarkOrange, BorderThickness = new Thickness(1), Margin = new Thickness(4, 2, 4, 2), Visibility = Visibility.Collapsed, Child = _soundWarningText };
        _soundInstrumentPanel = new StackPanel();
        _soundEffectPanel = new WrapPanel();
        InitializeSoundGrid();

        // The Music designer: document, Music ribbon tab and the Music Inspector / Instruments / Mixer panes.
        BuildMusicDesigner();
        var layout = BuildMusicDocument();

        _soundPatternBox.SelectionChanged += (_, _) => { if (!_soundUpdating) { BuildSoundGrid(); RefreshSoundView(); } };
        _soundEffectBox.SelectionChanged += (_, _) => { if (!_soundUpdating) { BuildEffectFields(); } };
        _soundChipBox.SelectionChanged += (_, _) => { if (!_soundUpdating && _soundChipBox.SelectedItem is SoundChip chip) { _sound.ChipId = chip.Id; RefreshCardList(); BuildInstrumentFields(); BuildSoundGrid(); UpdatePlaybackWarning(); } };
        _soundCardBox.SelectionChanged += (_, _) => { if (!_soundUpdating && _soundCardBox.SelectedItem is SoundCard card) { _sound.SoundCardId = card.Id; UpdateCardInfo(); UpdatePlaybackWarning(); } };
        _soundGenericBox.Click += (_, _) => UpdatePlaybackWarning();
        _soundDeviceBox.SelectionChanged += (_, _) =>
        {
            if (_soundUpdating || _soundDeviceBox.SelectedItem is not AudioOutputDevice device) { return; }
            _settings = _settings with { SoundOutputDevice = device.Index == AudioOutputDevice.DefaultIndex ? string.Empty : device.Name };
            PersistSettings();
            UpdatePlaybackWarning();
            if (_soundTransport.State == SoundTransportState.Playing && !_midiRecording) { StartSoundOutput(_soundTransport.Position); }
        };
        _soundOrderBox.LostFocus += (_, _) => ReadOrderBox();
        _soundTempoBox.LostFocus += (_, _) => { if (int.TryParse(_soundTempoBox.Text, out var bpm) && bpm is >= 20 and <= 400) { _sound.Tempo = bpm; } else { _soundTempoBox.Text = _sound.Tempo.ToString(CultureInfo.InvariantCulture); } };
        _soundSpeedBox.LostFocus += (_, _) => { if (int.TryParse(_soundSpeedBox.Text, out var s) && s is >= 0 and <= 31) { _sound.Speed = s; } else { _soundSpeedBox.Text = _sound.Speed.ToString(CultureInfo.InvariantCulture); } };
        _soundRowsBox.LostFocus += (_, _) => ResizePattern();
        _soundNameBox.LostFocus += (_, _) => _sound.Name = string.IsNullOrWhiteSpace(_soundNameBox.Text) ? "sound1" : _soundNameBox.Text.Trim();

        _soundTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(25) };
        _soundTimer.Tick += (_, _) => SoundPlayheadTick();
        RefreshSoundDevices();

        _soundTab = new TabItem { Header = "Sound", Content = layout, Visibility = Visibility.Collapsed };
        WorkspaceTabs.Items.Add(_soundTab);
        RefreshSoundLists();
    }

    private SoundInstrument NewInstrument()
    {
        var ins = new SoundInstrument { Name = "Instrument " + _sound.Instruments.Count };
        SoundInstrumentConversion.EnsureBlock(ins, SoundChipId);
        return ins;
    }

    /// <summary>Shows the Sound tab and the platform's export formats and chips; called from ApplyPlatformEditors.</summary>
    private void ApplySoundEditor()
    {
        if (_soundTab is null)
        {
            return;
        }

        _soundPlatformId = AssetPlatformId;
        var formats = SoundEditorAvailability.Formats(AssetPlatformId);
        _soundUpdating = true;
        _soundFormatBox!.ItemsSource = formats;
        _soundFormatBox.SelectedIndex = formats.Count > 0 ? 0 : -1;
        var chips = SoundChips.For(AssetPlatformId);
        _soundChipBox!.ItemsSource = chips;
        _soundChipBox.SelectedItem = chips.FirstOrDefault(c => c.Id == _sound.ChipId) ?? chips.FirstOrDefault();
        _soundUpdating = false;
        if (_soundChipBox.SelectedItem is SoundChip chip && _sound.ChipId != chip.Id) { _sound.ChipId = chip.Id; }
        RefreshCardList();
        _soundTab.Visibility = SoundEditorAvailability.IsVisible(AssetPlatformId) ? Visibility.Visible : Visibility.Collapsed;
        BuildInstrumentFields();
        BuildSoundGrid();
    }

    private void RefreshCardList()
    {
        _soundUpdating = true;
        var cards = SoundCardConfig.CardsFor(_soundPlatformId);
        _soundCardBox!.ItemsSource = cards;
        _soundCardBox.SelectedItem = cards.FirstOrDefault(c => c.Id == _sound.SoundCardId) ?? cards.FirstOrDefault(c => SoundChipId.Length > 0 && c.ChipIds.Split(',').Contains(SoundChipId)) ?? cards.FirstOrDefault();
        _soundUpdating = false;
        if (_soundCardBox.SelectedItem is SoundCard card) { _sound.SoundCardId = card.Id; }
        UpdateCardInfo();
    }

    private void UpdateCardInfo()
    {
        UpdatePlaybackWarning();
        var chip = SoundChips.ById(SoundChipId);
        var describe = string.IsNullOrEmpty(_sound.SoundCardId) ? "No sound card for this platform." : SoundCardConfig.Describe(_sound.SoundCardId);
        UpdateEffectHelp();
        _soundCardInfo!.Text = (chip is null ? string.Empty : $"{chip.Name}: {chip.Channels} channels, effects: {string.Join(", ", SoundFx.ForChip(chip.Id).Select(SoundFx.Letter))}. ") + describe;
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
        _soundSpeedBox!.Text = _sound.Speed.ToString(CultureInfo.InvariantCulture);
        _soundNameBox!.Text = _sound.Name;
        var chips = SoundChips.For(_soundPlatformId);
        _soundChipBox!.SelectedItem = chips.FirstOrDefault(c => c.Id == _sound.ChipId) ?? chips.FirstOrDefault();
        _soundUpdating = false;
        _soundRowsBox!.Text = _sound.Patterns.Count > 0 ? _sound.Patterns[Math.Min(Math.Max(0, _soundPatternBox.SelectedIndex), _sound.Patterns.Count - 1)].Rows.ToString(CultureInfo.InvariantCulture) : "16";
        if (chips.Count > 0 && _soundChipBox.SelectedItem is SoundChip chip) { _sound.ChipId = chip.Id; }
        RefreshCardList();
        BuildSoundGrid();
        BuildMixer();
        BuildInstrumentFields();
        BuildEffectFields();
        RefreshSoundView();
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

        if (!order.SequenceEqual(_sound.Order)) { PushSoundUndo(); }
        _sound.Order = order;
        _soundOrderBox.Text = string.Join(" ", order);
    }

    private void ClonePattern()
    {
        if (_soundPatternBox!.SelectedIndex < 0) { return; }
        PushSoundUndo();
        var copy = System.Text.Json.JsonSerializer.Deserialize<SoundPattern>(System.Text.Json.JsonSerializer.Serialize(_sound.Patterns[_soundPatternBox.SelectedIndex]))!;
        copy.Name = "Pattern " + _sound.Patterns.Count;
        _sound.Patterns.Add(copy);
        RefreshSoundLists(_sound.Patterns.Count - 1);
    }

    private void ResizePattern()
    {
        if (_soundPatternBox!.SelectedIndex < 0 || !int.TryParse(_soundRowsBox!.Text, out var rows) || rows is < 1 or > 64) { RefreshSoundLists(); return; }
        var pattern = _sound.Patterns[_soundPatternBox.SelectedIndex];
        if (pattern.Rows == rows) { return; }
        PushSoundUndo();
        SoundPatternOps.Resize(pattern, rows);
        BuildSoundGrid();
    }

    private void CopyInstrument()
    {
        if (_soundInstrumentBox!.SelectedIndex < 0) { return; }
        PushSoundUndo();
        var copy = System.Text.Json.JsonSerializer.Deserialize<SoundInstrument>(System.Text.Json.JsonSerializer.Serialize(_sound.Instruments[_soundInstrumentBox.SelectedIndex]))!;
        copy.Name += " copy";
        _sound.Instruments.Add(copy);
        RefreshSoundLists();
        _soundInstrumentBox.SelectedIndex = _sound.Instruments.Count - 1;
    }

    private void DeleteInstrument()
    {
        var index = _soundInstrumentBox!.SelectedIndex;
        if (index < 0 || _sound.Instruments.Count <= 1) { _soundStatus!.Text = "A song needs at least one instrument."; return; }
        PushSoundUndo();
        _sound.Instruments.RemoveAt(index);
        foreach (var note in _sound.Patterns.SelectMany(p => p.Channels).SelectMany(c => c))
        {
            if (note.Instrument == index) { note.Instrument = 0; }
            else if (note.Instrument > index) { note.Instrument--; }
        }

        RefreshSoundLists();
    }

    private void ConvertInstruments_Click(object sender, RoutedEventArgs e)
    {
        var chip = SoundChipId;
        if (chip.Length == 0) { return; }
        PushSoundUndo();
        foreach (var ins in _sound.Instruments)
        {
            SoundInstrumentConversion.Convert(ins, "shared", chip);
        }

        BuildInstrumentFields();
        _soundStatus!.Text = $"Rebuilt all instruments for {SoundChips.ById(chip)?.Name} from the shared waveform/ADSR fields (tables, filters and operator detail are replaced).";
    }

    // ---------------------------------------------------------------- playback

    private (short[] Pcm, int Rate) RenderSoundPreview(SoundProject project)
    {
        var chip = SoundChipId;
        if (_soundGenericBox!.IsChecked != true && chip.Length > 0 && SoundChipRenderer.HasChipSynth(chip))
        {
            project.ChipId = chip;
            return (SoundChipRenderer.RenderSong(project, chip), SoundChipRenderer.DefaultRate);
        }

        return (SoundSynth.RenderSong(project), SoundSynth.DefaultRate);
    }

    private void RefreshSoundDevices()
    {
        _soundDevices = WaveOutPlayer.EnumerateDevices();
        var items = new List<AudioOutputDevice> { AudioOutputDevice.Default };
        items.AddRange(_soundDevices);
        _soundUpdating = true;
        _soundDeviceBox!.ItemsSource = items;
        _soundDeviceBox.SelectedItem = SoundOutputSelection.Resolve(_soundDevices, _settings.SoundOutputDevice).Device;
        _soundUpdating = false;
    }

    private AudioOutputDevice SelectedSoundDevice => _soundDeviceBox?.SelectedItem as AudioOutputDevice ?? AudioOutputDevice.Default;

    /// <summary>Shows or hides the banner that names the intended device when the preview is not it.</summary>
    private void UpdatePlaybackWarning()
    {
        if (_soundWarningBanner is null) { return; }
        var (_, available) = SoundOutputSelection.Resolve(_soundDevices, _settings.SoundOutputDevice);
        var engine = _soundGenericBox?.IsChecked == true ? SoundPreviewEngine.GenericSynth : SoundPreviewEngine.ChipModel;
        var assessment = SoundPlaybackAdvisor.Assess(_soundPlatformId, _sound.SoundCardId, SoundChipId, engine, SelectedSoundDevice, available);
        _soundWarningText!.Text = "Warning: " + assessment.Banner;
        _soundWarningBanner.Visibility = assessment.IsIntendedDevice || _soundPlatformId.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void UpdateTransportDisplay() => _soundTimeText!.Text = _soundTransport.Display;

    /// <summary>Starts the audio output at <paramref name="seconds"/> in the rendered buffer.</summary>
    private void StartSoundOutput(double seconds)
    {
        if (_soundBuffer is not { } buffer) { return; }
        var error = _soundOut.Play(buffer.Pcm, buffer.Rate, SelectedSoundDevice.Index, seconds);
        if (error is not null) { _soundStatus!.Text = "Preview failed: " + error; }
        _soundTimer!.Start();
    }

    private void PlaySoundSong(bool patternOnly)
    {
        ReadOrderBox();
        var project = patternOnly ? SinglePatternSong() : SoundProject.FromJson(_sound.ToJson());
        if (project.Order.Count == 0) { _soundStatus!.Text = "The order list is empty."; return; }
        var (pcm, rate) = RenderSoundPreview(project);
        _soundPlayFrames = SoundSequencer.Run(project);
        _soundPlayOrder = [.. project.Order];
        _soundLastPatternOnly = patternOnly;
        _midiCountInMs = 0;
        _soundOut.Stop();
        _soundBuffer = (pcm, rate);
        _soundTransport.Load(pcm.Length / (double)rate);
        _soundTransport.Play();
        DescribeSoundPlayback(pcm, rate, patternOnly ? "pattern" : "song");
        StartSoundOutput(0);
        UpdateTransportDisplay();
    }

    /// <summary>Play: resumes a paused preview, otherwise renders and plays the song from the start.</summary>
    private void SoundTransportPlay()
    {
        if (_soundTransport.State == SoundTransportState.Paused && _soundBuffer is not null)
        {
            _soundTransport.Play();
            StartSoundOutput(_soundTransport.Position);
            UpdateTransportDisplay();
            return;
        }

        if (_soundTransport.State != SoundTransportState.Playing) { PlaySoundSong(false); }
    }

    private void SoundTransportPause()
    {
        if (_soundTransport.State != SoundTransportState.Playing || _midiRecording) { return; }
        _soundTransport.Update(_soundOut.Position);
        _soundOut.Stop();
        _soundTransport.Pause();
        _soundTimer?.Stop();
        UpdateTransportDisplay();
    }

    /// <summary>Space: pause, resume or start (Shift plays only the current pattern); stops a recording take.</summary>
    private void SoundTransportToggle(bool patternOnly)
    {
        if (_midiRecording) { StopSound(); return; }
        switch (_soundTransport.State)
        {
            case SoundTransportState.Playing: SoundTransportPause(); break;
            case SoundTransportState.Paused: SoundTransportPlay(); break;
            default: PlaySoundSong(patternOnly); break;
        }
    }

    private void SoundTransportRewind()
    {
        if (_midiRecording) { return; }
        _soundTransport.Rewind();
        if (_soundTransport.State == SoundTransportState.Playing) { StartSoundOutput(0); }
        else { SetSoundPlayhead(_soundPlayFrames is { Count: > 0 } frames ? frames[0].Row : -1); }
        UpdateTransportDisplay();
    }

    private void StopSound()
    {
        _soundOut.Stop();
        _soundTimer?.Stop();
        _soundTransport.Stop();
        _soundBuffer = null;
        _soundPlayFrames = null;
        SetSoundPlayhead(-1);
        UpdateTransportDisplay();
        FinishMidiRecord();
    }

    /// <summary>While the whole song plays, shows the pattern that is playing instead of staying on the selected one.</summary>
    private void FollowSoundPattern(int orderIndex)
    {
        if (_soundLastPatternOnly || _soundPlayOrder is not { } order || orderIndex < 0 || orderIndex >= order.Count) { return; }
        var pattern = order[orderIndex];
        if (_soundPatternBox is null || pattern < 0 || pattern >= _soundPatternBox.Items.Count || _soundPatternBox.SelectedIndex == pattern) { return; }
        _soundUpdating = true;
        try { _soundPatternBox.SelectedIndex = pattern; }
        finally { _soundUpdating = false; }
        BuildSoundGrid();
        RefreshSoundView();
        _sPlayRow = -2;
    }

    private void SoundPlayheadTick()
    {
        if (_soundPlayFrames is null) { _soundTimer?.Stop(); return; }
        if (_midiRecording)
        {
            // a take plays count-in + song through the same output and is timed by the wall clock
            var elapsedMs = _soundClock.Elapsed.TotalMilliseconds - _midiCountInMs;
            if (elapsedMs < 0) { SetSoundPlayhead(-1); return; }
            var recTick = (int)(elapsedMs / 1000.0 * _sound.FrameHz);
            if (recTick >= _soundPlayFrames.Count) { StopSound(); return; }
            SetSoundPlayhead(_soundPlayFrames[recTick].Row);
            return;
        }

        if (_soundTransport.State != SoundTransportState.Playing) { _soundTimer?.Stop(); return; }
        _soundTransport.Loop = _soundLoopBox?.IsChecked == true;
        var result = _soundTransport.Update(_soundOut.IsDone ? _soundTransport.Duration : _soundOut.Position);
        if (result == SoundTransportEvent.Finished) { StopSound(); return; }
        if (result == SoundTransportEvent.Looped) { StartSoundOutput(0); }
        var tick = Math.Min((int)(_soundTransport.Position * _sound.FrameHz), _soundPlayFrames.Count - 1);
        // frames carry the order position of the song that was rendered; a pattern-only render has a single order entry
        var frame = _soundPlayFrames[Math.Max(0, tick)];
        FollowSoundPattern(frame.OrderIndex);
        SetSoundPlayhead(frame.Row);
        UpdateTransportDisplay();
    }

    private void PreviewInstrument()
    {
        var index = Math.Max(0, _soundInstrumentBox!.SelectedIndex);
        PreviewNote(new SoundNote { Pitch = 60, Instrument = index, Volume = 15 });
    }

    private void PreviewNote(SoundNote note)
    {
        if (_sound.Instruments.Count == 0 || note.Instrument >= _sound.Instruments.Count) { return; }
        var one = new SoundProject { Tempo = 125, RowsPerBeat = 4, Speed = 6, ChannelCount = 1, FrameHz = _sound.FrameHz, ChipId = SoundChipId, Instruments = _sound.Instruments, Order = [0] };
        var pattern = SoundPattern.Create("p", 6, 1);
        pattern.Channels[0][0] = new SoundNote { Pitch = note.Pitch, Instrument = note.Instrument, Volume = 15 };
        pattern.Channels[0][4] = new SoundNote { Pitch = SoundNote.Off };
        one.Patterns.Add(pattern);
        var (pcm, rate) = RenderSoundPreview(one);
        PlaySound(pcm, rate, null);
    }

    /// <summary>One-shot preview (instrument, note, effect, recording take) on the same output; it replaces what the transport was playing.</summary>
    private void PlaySound(short[] pcm, int rate, string? what)
    {
        _soundOut.Stop();
        _soundTransport.Stop();
        _soundBuffer = null;
        UpdateTransportDisplay();
        var error = _soundOut.Play(pcm, rate, SelectedSoundDevice.Index, 0);
        if (error is not null) { _soundStatus!.Text = "Preview failed: " + error; return; }
        if (what is not null) { DescribeSoundPlayback(pcm, rate, what); }
    }

    private void DescribeSoundPlayback(short[] pcm, int rate, string what)
    {
        var chip = SoundChips.ById(SoundChipId);
        var model = _soundGenericBox!.IsChecked != true && chip is not null && SoundChipRenderer.HasChipSynth(chip.Id) ? chip.Name + " model" : "generic synth";
        _soundStatus!.Text = $"Playing {what}, {pcm.Length / (double)rate:0.0} s ({model}; behaviour-accurate, not a bit-exact emulation)";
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

    private static void AddSoundField(Panel panel, string label, string value, Action<string> apply)
    {
        panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(6, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center });
        var box = new TextBox { Text = value, MinWidth = 44, Margin = new Thickness(1) };
        box.LostFocus += (_, _) => apply(box.Text);
        panel.Children.Add(box);
    }

    private static void AddSoundCombo<T>(Panel panel, T[] values, T selected, Action<T> apply)
    {
        var combo = new ComboBox { ItemsSource = values, SelectedItem = selected, Margin = new Thickness(4, 1, 1, 1) };
        combo.SelectionChanged += (_, _) => { if (combo.SelectedItem is T value) { apply(value); } };
        panel.Children.Add(combo);
    }

    // ---------------------------------------------------------------- files and export

    private bool TryGetSoundPath(string extension, out string path)
    {
        path = string.Empty;
        if (AssetsDirectory is not { } directory)
        {
            _soundStatus!.Text = "Open or save a project first; assets are stored beside it.";
            return false;
        }

        Directory.CreateDirectory(directory);
        path = GameWorkspace.ResolveAssetPath(directory, _sound.Name + extension);
        return true;
    }

    private void ImportSoundFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Import MIDI or MOD",
            Filter = "MIDI and ProTracker files (*.mid;*.midi;*.mod)|*.mid;*.midi;*.mod|All files (*.*)|*.*",
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            var data = File.ReadAllBytes(dialog.FileName);
            var name = Path.GetFileNameWithoutExtension(dialog.FileName);
            var isMod = string.Equals(Path.GetExtension(dialog.FileName), ".mod", StringComparison.OrdinalIgnoreCase);
            var result = isMod ? SoundImporter.FromMod(data, SoundChipId, name) : SoundImporter.FromMidi(data, SoundChipId, name);
            ApplyImportedSound(result, keepEffects: true);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException)
        {
            _soundStatus!.Text = "Could not import: " + error.Message;
        }
    }

    private void OpenExample_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        foreach (var example in SoundExamples.All)
        {
            var item = new MenuItem { Header = example.Description, ToolTip = $"Source: {example.SourceUrl}" };
            item.Click += (_, _) => OpenSoundExample(example);
            menu.Items.Add(item);
        }

        if (sender is FrameworkElement owner)
        {
            menu.PlacementTarget = owner;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        }
    }

    internal bool OpenSoundExample(SoundExample example)
    {
        try
        {
            StopSound();
            // An original song is arranged for the voices at hand: the SIDs chosen for this song, else the machine's.
            var sids = UsesSidCount && _sound.SidCount > 1 ? _sound.SidCount : SidTrackerProject.SidCountFor(_soundPlatformId);
            ApplyImportedSound(SoundExamples.Import(example, SoundChipId, sids), keepEffects: true);
            _soundStatus!.Text += $" [{example.Title} by {example.Author}, {example.Licence}]";
            return true;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException)
        {
            _soundStatus!.Text = "Could not open the example: " + error.Message;
            return false;
        }
    }

    private void LoadTestTune_Click(object sender, RoutedEventArgs e) =>
        ApplyImportedSound(SoundDefaultTunes.Create(SoundChipId), keepEffects: true);

    private void ApplyImportedSound(SoundImportResult result, bool keepEffects)
    {
        PushSoundUndo();
        var imported = result.Project;
        imported.SoundCardId = _sound.SoundCardId;
        if (keepEffects) { imported.Effects = _sound.Effects; }
        _sound = imported;
        RefreshSoundLists(0);
        _soundStatus!.Text = $"Imported '{imported.Name}': {string.Join(" ", result.Notes)}";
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

        OpenSoundAsset(path);
    }

    private void OpenSoundAsset(string path)
    {
        try
        {
            var sound = SoundProject.FromJson(ReadWorkspaceAsset(path, EditorIds.Sound));
            PushSoundUndo();
            _sound = sound;
            TrackWorkspaceAsset(path, EditorIds.Sound, () => _sound.ToJson());
            WorkspaceTabs.SelectedItem = _soundTab;
            RefreshSoundLists(0);
            _soundStatus!.Text = "Loaded " + Path.GetFileName(path);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or System.Text.Json.JsonException)
        {
            if (_readingWorkspace) throw;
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
            // The game sound header belongs next to the game's code, where the build finds it.
            if (format == SoundExportFormat.GameSound && ProjectFolder is { } folder)
            {
                directory = Path.Combine(folder, _platform.SourceFolderName);
            }

            Directory.CreateDirectory(directory);
            var files = SoundExporters.Export(_sound, format);
            foreach (var file in files)
            {
                File.WriteAllBytes(Path.Combine(directory, file.FileName), file.Data);
            }

            if (format == SoundExportFormat.GameSound && files.FirstOrDefault(f => f.FileName == GameSoundExporter.FileName) is { } header)
            {
                // The platform backend must agree with the header about the multi-voice (full music) edition.
                var headerText = System.Text.Encoding.UTF8.GetString(header.Data);
                foreach (var backend in new[] { "retro_gfx_c64.c", "retro_gfx_amiga.c", "retro_gfx_atarist.c" })
                {
                    var path = Path.Combine(directory, backend);
                    if (!File.Exists(path)) { continue; }
                    var current = File.ReadAllText(path);
                    var updated = GameSoundExporter.ApplyBackendPrefix(current, headerText);
                    if (updated != current) { File.WriteAllText(path, updated); }
                }
            }

            _soundStatus!.Text = "Exported " + string.Join(", ", files.Select(f => f.FileName));
            RefreshProjectTree();
        }
        catch (ArgumentException error)
        {
            _soundStatus!.Text = error.Message;
        }
    }

    private void BuildSid_Click(object sender, RoutedEventArgs e)
    {
        ReadOrderBox();
        if (AssetsDirectory is not { } directory) { _soundStatus!.Text = "Open or save a project first; assets are stored beside it."; return; }
        try
        {
            var cc65 = SoundTrackerExporters.LocateCc65(FindRepositoryRoot());
            if (cc65 is null) { _soundStatus!.Text = "cc65 (ca65/ld65) was not found under .local-tools."; return; }
            var chip = _sound.ChipId == "sid8580" ? "sid8580" : "sid6581";
            var files = SoundExporters.Export(_sound, SoundExportFormat.SidPlayer);
            var (prg, sid) = SoundTrackerExporters.BuildSid(files, cc65, _sound, chip);
            Directory.CreateDirectory(directory);
            foreach (var file in files) { File.WriteAllBytes(Path.Combine(directory, file.FileName), file.Data); }
            File.WriteAllBytes(Path.Combine(directory, _sound.Name + ".prg"), prg);
            File.WriteAllBytes(Path.Combine(directory, _sound.Name + ".sid"), sid);
            _soundStatus!.Text = $"Built {_sound.Name}.prg ({prg.Length} bytes) and {_sound.Name}.sid ({sid.Length} bytes).";
            RefreshProjectTree();
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or IOException)
        {
            _soundStatus!.Text = "SID build failed: " + error.Message;
        }
    }

    /// <summary>Smoke-test check for tab visibility, instrument editing, cursor and undo.</summary>
    internal string? SelfTestSound(string? soundShot = null)
    {
        var original = _platform;
        var originalTab = WorkspaceTabs.SelectedItem;
        _editorsShowAll = true;
        try
        {
            foreach (var id in new[] { "c64", "c64u", "amiga", "apple2", "dos-x86", "cpm-z80", "mac", "atari-st", "msx", "nes", "sms", "gamegear", "lynx", "megadrive", "archimedes", "gameboy" })
            {
                ApplyPlatform(DesignerPlatforms.For(id));
                if ((_soundTab!.Visibility == Visibility.Visible) != SoundEditorAvailability.IsVisible(id))
                {
                    return $"{id}: wrong Sound tab visibility.";
                }

                if (_soundChipBox!.Items.Count != SoundChips.For(id).Count || _soundInstrumentPanel!.Children.Count == 0)
                {
                    return $"{id}: Sound tab has the wrong chips or no instrument editor.";
                }
            }

            ApplyPlatform(DesignerPlatforms.For("c64"));
            var before = _sound.ToJson();
            SoundTrackerSelfEdit();
            if (_sound.ToJson() == before) { return "Sound tracker edit changed nothing."; }
            SoundUndo();
            if (_sound.ToJson() != before) { return "Sound undo did not restore the song."; }
            if (SoundGridCellCount() == 0) { return "Sound grid is empty."; }
            foreach (var id in new[] { "c64", "amiga", "apple2", "dos-x86", "mac" })
            {
                ApplyPlatform(DesignerPlatforms.For(id));
                ApplyImportedSound(SoundDefaultTunes.ForPlatform(id), keepEffects: true);
                if (_sound.Validate().Count > 0 || _sound.ChipId != SoundImporter.DefaultChipFor(id) || SoundGridCellCount() == 0)
                {
                    return $"{id}: the test tune did not load into the Sound tab.";
                }
            }

            ApplyPlatform(DesignerPlatforms.For("c64"));
            ApplyImportedSound(SoundDefaultTunes.ForPlatform("c64"), keepEffects: true);
            foreach (var example in SoundExamples.All)
            {
                if (!OpenSoundExample(example) || SoundGridCellCount() == 0) { return $"Example '{example.Id}' did not open in the Sound tab."; }
            }

            _soundGenericBox!.IsChecked = true;
            UpdatePlaybackWarning();
            var warned = _soundWarningBanner!.Visibility == Visibility.Visible;
            _soundGenericBox.IsChecked = false;
            UpdatePlaybackWarning();
            if (!warned || _soundWarningBanner.Visibility == Visibility.Visible) { return "The playback-device warning did not follow the generic-synth switch."; }
            if (_soundDeviceBox!.Items.Count == 0) { return "The playback device list is empty."; }
            _soundTransport.Load(1);
            _soundTransport.Play();
            _soundTransport.Pause();
            _soundTransport.Rewind();
            if (_soundTransport.State != SoundTransportState.Paused || _soundTransport.Position != 0) { return "The Sound transport did not pause and rewind."; }
            StopSound();
            ApplyImportedSound(SoundDefaultTunes.ForPlatform("c64"), keepEffects: true);
            if (SelfTestMusicDesigner() is { } musicProblem) { return musicProblem; }
            if (Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_SID8_SHOT") is { Length: > 0 } sid8Shot)
            {
                // Documentation screenshot: the original example song arranged over eight SIDs on a Commodore 64 Ultimate.
                ApplyPlatform(DesignerPlatforms.For("c64u"));
                var song = SoundTutorialProject.Arrange(SoundExamples.All.Single(e => e.Id == "neon-horizon"));
                ApplyImportedSound(new SoundImportResult(song, []), keepEffects: false);
                _soundPatternBox!.SelectedIndex = Math.Min(3, _soundPatternBox.Items.Count - 1);
                BuildSoundGrid();
                RefreshSoundView();
                WorkspaceTabs.SelectedItem = _soundTab;
                Width = 2000;
                Height = 1000;
                UpdateLayout();
                SmokeTest.SaveScreenshot(this, sid8Shot);
            }

            if (soundShot is not null)
            {
                if (Environment.GetEnvironmentVariable("CLASSICSTUDIO_SMOKE_MUSICWARN") == "1") { _soundGenericBox!.IsChecked = true; UpdatePlaybackWarning(); }
                WorkspaceTabs.SelectedItem = _soundTab;
                UpdateLayout();
                SmokeTest.SaveScreenshot(this, soundShot);
            }

            return null;
        }
        finally
        {
            _editorsShowAll = false;
            ApplyPlatform(original);
            WorkspaceTabs.SelectedItem = originalTab;
        }
    }
}
