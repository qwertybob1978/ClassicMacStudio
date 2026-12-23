using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.App;

/// <summary>
/// The Music designer's voice budget: every voice of the chip (and, on the Commodore 64 Ultimate, of 1, 2, 4 or 8 SIDs) is a
/// track, marked as music, stealable or reserved for sound effects, with its balance level and a headroom meter. The rules
/// are in <see cref="VoiceBudgets"/> and <see cref="MixBalance"/>; this file is the UI for them.
/// </summary>
public partial class MainWindow
{
    private CheckBox? _voiceReserveBox;
    private ComboBox? _voiceSidBox;
    private TextBlock? _voiceInfo;
    private ProgressBar? _voiceMeter;
    private TextBlock? _voiceMeterText;

    private bool UsesSidCount => SoundEditorAvailability.SidCounts(_soundPlatformId).Count > 1 && SoundInstrumentConversion.ChipFamily(SoundChipId) == "sid";

    private VoiceBudget CurrentVoiceBudget => VoiceBudgets.For(SoundChipId.Length == 0 ? "sid6581" : SoundChipId, UsesSidCount ? _sound.SidCount : 1);

    private UIElement BuildVoicesRibbonGroup()
    {
        _voiceReserveBox = new CheckBox { Content = "Reserve effect voices", Margin = new Thickness(2, 1, 2, 1), ToolTip = "Keep the last voices of the chip free for sound effects: they are not part of the tune and the track levels follow the balance model" };
        _voiceReserveBox.Click += (_, _) => { PushSoundUndo(); _sound.ReserveEffectVoices = _voiceReserveBox.IsChecked == true; AfterVoiceChange(); };
        _voiceSidBox = new ComboBox { Width = 60, Margin = new Thickness(2, 1, 2, 1), ItemsSource = SidLayout.AllowedCounts, ToolTip = "Number of SIDs (Commodore 64 Ultimate: the UltiSID address layout is shown in the Voices summary)" };
        _voiceSidBox.SelectionChanged += (_, _) =>
        {
            if (_soundUpdating || _voiceSidBox.SelectedItem is not int count || count == _sound.SidCount) { return; }
            PushSoundUndo();
            _sound.SidCount = count;
            SetTrackCount(CurrentVoiceBudget.TotalVoices, announce: true);
        };
        _voiceInfo = Muted(string.Empty, 10);
        _voiceInfo.MaxWidth = 300;
        _voiceInfo.TextWrapping = TextWrapping.NoWrap;
        _voiceInfo.TextTrimming = TextTrimming.CharacterEllipsis;
        _voiceMeter = new ProgressBar { Minimum = 0, Maximum = 100, Height = 8, Width = 120, Margin = new Thickness(2, 1, 2, 1), ToolTip = "Level of the tune with every music track at its fader (100 percent is full scale; the effect voices keep the rest)" };
        _voiceMeterText = Muted(string.Empty, 10);
        var sidRow = new StackPanel { Orientation = Orientation.Horizontal };
        sidRow.Children.Add(Muted("SIDs"));
        sidRow.Children.Add(_voiceSidBox);
        return RibbonGroup("Voices",
            RibbonColumn(_voiceReserveBox, sidRow, _voiceInfo),
            RibbonButton("Tune", "All voices", () => { PushSoundUndo(); SetTrackCount(CurrentVoiceBudget.TotalVoices, announce: true); }, "Make every voice of the chip a track", 44),
            RibbonButton("MusicNote", "Arrange", ArrangeVoices, "Add bass, arpeggio, echo and percussion tracks around track 1 for the music voices (the lead is kept)", 44),
            RibbonButton("Equalizer", "Balance", BalanceVoices, "Reset the faders and the SID assignment: the budget's default levels apply", 44),
            RibbonColumn(Muted("Headroom"), _voiceMeter, _voiceMeterText));
    }

    private void AfterVoiceChange()
    {
        RefreshVoiceControls();
        BuildMixer();
        UpdateChannelHeaders();
    }

    private void ArrangeVoices()
    {
        PushSoundUndo();
        var budget = CurrentVoiceBudget;
        _sound.ReserveEffectVoices = true;
        var added = MusicArranger.Arrange(_sound, Math.Min(budget.TuneTracks, MusicArranger.MaxTracks));
        _soundStatus!.Text = added > 0
            ? $"Arranged {added} supporting track(s) around track 1 for {budget.Name}."
            : "The song already has a track for every music voice.";
        RefreshSoundLists();
    }

    private void BalanceVoices()
    {
        PushSoundUndo();
        _sound.ChannelVolumes.Clear();
        _sound.TrackSids.Clear();
        _soundStatus!.Text = "Faders and SID assignment reset: the voice budget's default levels apply.";
        AfterVoiceChange();
    }

    /// <summary>Gives the song exactly <paramref name="count"/> tracks: adds empty tracks, removes only empty ones from the end.</summary>
    private void SetTrackCount(int count, bool announce)
    {
        count = Math.Clamp(count, 1, SoundProject.MaxChannels);
        while (_sound.ChannelCount < count)
        {
            foreach (var pattern in _sound.Patterns) { pattern.Channels.Add(Enumerable.Range(0, pattern.Rows).Select(_ => new SoundNote()).ToList()); }
            _sound.ChannelCount++;
        }

        var kept = false;
        while (_sound.ChannelCount > count)
        {
            var last = _sound.ChannelCount - 1;
            if (_sound.Patterns.Any(p => p.Channels[last].Any(n => n.Pitch != SoundNote.Empty))) { kept = true; break; }
            foreach (var pattern in _sound.Patterns) { pattern.Channels.RemoveAt(last); }
            _sound.ChannelCount--;
        }

        _sound.MutedChannels.RemoveAll(c => c >= _sound.ChannelCount);
        _sound.SoloChannels.RemoveAll(c => c >= _sound.ChannelCount);
        if (announce) { _soundStatus!.Text = $"{_sound.ChannelCount} tracks." + (kept ? " Tracks with notes were kept." : string.Empty); }
        RefreshSoundLists();
    }

    /// <summary>Role, SID and level of one track, for the track header and the mixer strip.</summary>
    private (string Role, string Where, double Level, bool Reserved) TrackVoiceInfo(int track)
    {
        var budget = CurrentVoiceBudget;
        var voice = VoiceAssignment.Resolve(_sound, budget)[track];
        if (voice.Slot is null) { return ("no voice", string.Empty, 0, false); }
        var role = voice.IsEffectReserved ? "effects" : voice.Slot.Role == VoiceRole.Shared ? "music, stealable" : "music";
        var where = budget.ChipCount > 1 ? $"SID {voice.Sid + 1}.{voice.Voice + 1}" : string.Empty;
        return (_sound.ReserveEffectVoices ? role : "music", where, MixBalance.TrackGain(_sound, budget, track) * SoundMixer.Gain(_sound, track), voice.IsEffectReserved);
    }

    private string TrackTag(int track)
    {
        if (!_sound.ReserveEffectVoices && !(UsesSidCount && _sound.SidCount > 1)) { return $"Ch{track + 1}"; }
        var (_, where, _, reserved) = TrackVoiceInfo(track);
        return $"Ch{track + 1}" + (where.Length > 0 ? " " + where : string.Empty) + (reserved ? " FX" : string.Empty);
    }

    private void AddVoiceStripParts(StackPanel strip, int track)
    {
        if (!_sound.ReserveEffectVoices && !(UsesSidCount && _sound.SidCount > 1)) { return; }
        var (role, where, level, reserved) = TrackVoiceInfo(track);
        var text = new TextBlock { Text = $"{role}{(where.Length > 0 ? ", " + where : string.Empty)}", Width = 140, VerticalAlignment = VerticalAlignment.Center, FontSize = 10, Foreground = reserved ? Brushes.DarkOrange : Brushes.Gray, ToolTip = reserved ? "Reserved for sound effects: not part of the tune export" : "Plays a music track" };
        strip.Children.Add(text);
        if (UsesSidCount && _sound.SidCount > 1)
        {
            var sidBox = new ComboBox { Width = 64, Margin = new Thickness(2, 0, 2, 0), ToolTip = "SID this track plays on (Auto follows the voice budget)", ItemsSource = new[] { "Auto" }.Concat(Enumerable.Range(1, _sound.SidCount).Select(i => "SID " + i)).ToList() };
            sidBox.SelectedIndex = track < _sound.TrackSids.Count && _sound.TrackSids[track] >= 0 && _sound.TrackSids[track] < _sound.SidCount ? _sound.TrackSids[track] + 1 : 0;
            sidBox.SelectionChanged += (_, _) =>
            {
                if (_soundUpdating || sidBox.SelectedIndex < 0) { return; }
                PushSoundUndo();
                while (_sound.TrackSids.Count <= track) { _sound.TrackSids.Add(-1); }
                _sound.TrackSids[track] = sidBox.SelectedIndex - 1;
                while (_sound.TrackSids.Count > 0 && _sound.TrackSids[^1] < 0) { _sound.TrackSids.RemoveAt(_sound.TrackSids.Count - 1); }
                AfterVoiceChange();
            };
            strip.Children.Add(sidBox);
        }

        strip.Children.Add(new TextBlock { Text = $"{level * 100:0}%", Width = 36, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, FontFamily = SoundMono, ToolTip = "Track level: the budget's default level times the fader" });
    }

    private void RefreshVoiceControls()
    {
        if (_voiceReserveBox is null) { return; }
        var wasUpdating = _soundUpdating;
        _soundUpdating = true;
        _voiceReserveBox.IsChecked = _sound.ReserveEffectVoices;
        _voiceSidBox!.IsEnabled = UsesSidCount;
        _voiceSidBox.SelectedItem = UsesSidCount ? _sound.SidCount : 1;
        _soundUpdating = wasUpdating;
        var budget = CurrentVoiceBudget;
        var summary = $"{budget.Name}: {budget.MusicVoices} music, {budget.SharedVoices} stealable, {budget.EffectVoices} for effects.";
        var addresses = UsesSidCount && _sound.SidCount > 1 ? "SID addresses " + string.Join(" ", SidLayout.Addresses(_sound.SidCount).Select(a => "$" + a.ToString("X4", CultureInfo.InvariantCulture))) : string.Empty;
        _voiceInfo!.Text = summary;
        _voiceInfo.ToolTip = addresses.Length == 0 ? summary : summary + "\n" + addresses;
        UpdateHeadroomMeter();
    }

    private void UpdateHeadroomMeter()
    {
        if (_voiceMeter is null) { return; }
        var peak = MixBalance.TunePeak(_sound, CurrentVoiceBudget);
        var budget = CurrentVoiceBudget;
        var limit = budget.EffectVoices > 0 ? 1 - budget.EffectHeadroom : 1.0;
        _voiceMeter.Value = Math.Min(100, peak * 100);
        _voiceMeter.Foreground = peak > limit + 0.001 ? Brushes.IndianRed : peak > limit * 0.9 ? Brushes.Goldenrod : Brushes.SeaGreen;
        _voiceMeterText!.Text = _sound.ReserveEffectVoices
            ? $"{peak * 100:0}% of full scale ({MixBalance.HeadroomDb(Math.Max(peak, 1e-6)):0.0} dB headroom), effects keep {(1 - limit) * 100:0}%"
            : "Voice budget off";
    }
}
