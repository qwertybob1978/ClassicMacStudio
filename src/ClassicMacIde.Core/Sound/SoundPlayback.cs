namespace ClassicMacIde.Core.Sound;

/// <summary>Which model renders the preview: the emulation of the song's chip, or the chip-neutral synth.</summary>
public enum SoundPreviewEngine { ChipModel, GenericSynth }

/// <summary>An audio output the preview can play through (Windows waveOut device).</summary>
public sealed record AudioOutputDevice(int Index, string Name)
{
    /// <summary>The system default output (the waveOut mapper).</summary>
    public const int DefaultIndex = -1;

    public static AudioOutputDevice Default { get; } = new(DefaultIndex, "Default output device");
}

/// <summary>Result of comparing the preview setup with the device the game is made for.</summary>
public sealed record SoundPlaybackAssessment(string IntendedDevice, string PreviewDevice, IReadOnlyList<string> Warnings)
{
    /// <summary>True when the preview uses the hardware model the project targets and nothing else is amiss.</summary>
    public bool IsIntendedDevice => Warnings.Count == 0;

    /// <summary>One line for a banner, or empty when there is nothing to warn about.</summary>
    public string Banner => Warnings.Count == 0 ? string.Empty : $"Preview is not the intended device ({IntendedDevice}). " + string.Join(" ", Warnings);
}

/// <summary>Decides whether the preview matches the sound hardware a project's platform and sound card are made for.</summary>
public static class SoundPlaybackAdvisor
{
    private static string PlatformName(string platformId) => Platforms.PlatformFamily.Base(platformId) switch
    {
        "c64" or "c128" => "Commodore 64/128",
        "amiga" => "Amiga",
        "atari-st" => "Atari ST",
        "apple2" => "Apple II",
        "dos-x86" => "DOS PC",
        "mac" => "Macintosh",
        "cpm-z80" => "CP/M",
        "archimedes" => "Acorn RISC OS",
        "msx" => "MSX",
        "nes" => "Nintendo NES",
        "sms" => "Sega Master System",
        "gamegear" => "Sega Game Gear",
        "megadrive" => "Sega Mega Drive",
        "gameboy" => "Game Boy",
        "lynx" => "Atari Lynx",
        _ => platformId,
    };

    /// <summary>The sound hardware the game is made for: the chosen card (or chip) on the platform, named for the user.</summary>
    public static string IntendedDevice(string platformId, string? soundCardId, string? chipId)
    {
        var platform = PlatformName(platformId);
        if (SoundChips.For(platformId).Count == 0) { return $"{platform}: no sound hardware"; }
        var card = string.IsNullOrEmpty(soundCardId) ? null : SoundCardCatalog.All.FirstOrDefault(c => c.Id == soundCardId);
        var chip = string.IsNullOrEmpty(chipId) ? null : SoundChips.ById(chipId);
        if (chip is null) { chip = SoundChips.For(platformId)[0]; }
        return card is null ? $"{platform}: {chip.Name}" : $"{platform}: {chip.Name} on {card.Name}";
    }

    /// <summary>Compares the preview setup with the intended device. An empty warning list means the preview is the intended device.</summary>
    public static SoundPlaybackAssessment Assess(
        string platformId,
        string? soundCardId,
        string? chipId,
        SoundPreviewEngine engine,
        AudioOutputDevice? output = null,
        bool outputAvailable = true)
    {
        var intended = IntendedDevice(platformId, soundCardId, chipId);
        var warnings = new List<string>();
        var platformChips = SoundChips.For(platformId);
        var chip = string.IsNullOrEmpty(chipId) ? null : SoundChips.ById(chipId);
        var hasModel = chip is not null && SoundChipRenderer.HasChipSynth(chip.Id);
        string preview;

        if (platformChips.Count == 0)
        {
            preview = "generic synth";
            warnings.Add("This platform has no sound hardware; the preview is only an approximation.");
        }
        else if (engine == SoundPreviewEngine.GenericSynth)
        {
            preview = "generic synth";
            warnings.Add($"The generic synth is playing, not a model of {chip?.Name ?? platformChips[0].Name}.");
        }
        else if (!hasModel)
        {
            preview = "generic synth";
            warnings.Add($"There is no emulation model for {chip?.Name ?? "this chip"}; the generic synth is playing instead.");
        }
        else
        {
            preview = chip!.Name + " model";
        }

        if (chip is not null && platformChips.Count > 0 && platformChips.All(c => c.Id != chip.Id))
        {
            warnings.Add($"{chip.Name} is not a chip of this platform.");
        }

        var card = string.IsNullOrEmpty(soundCardId) ? null : SoundCardCatalog.All.FirstOrDefault(c => c.Id == soundCardId);
        if (card is not null && chip is not null && !card.ChipIds.Split(',').Contains(chip.Id))
        {
            warnings.Add($"The song targets {chip.Name} but the selected sound card ({card.Name}) does not provide it.");
        }

        if (output is not null && !outputAvailable)
        {
            warnings.Add($"The chosen audio output '{output.Name}' is not available; the default output is used.");
        }

        return new SoundPlaybackAssessment(intended, preview, warnings);
    }
}

/// <summary>Picks the audio output for a saved device name.</summary>
public static class SoundOutputSelection
{
    /// <summary>Finds the saved device by name; <c>Available</c> is false when a named device is no longer present (the default is returned).</summary>
    public static (AudioOutputDevice Device, bool Available) Resolve(IReadOnlyList<AudioOutputDevice> devices, string? savedName)
    {
        if (string.IsNullOrWhiteSpace(savedName) || savedName == AudioOutputDevice.Default.Name) { return (AudioOutputDevice.Default, true); }
        var found = devices.FirstOrDefault(d => string.Equals(d.Name, savedName, StringComparison.OrdinalIgnoreCase));
        return found is null ? (AudioOutputDevice.Default, false) : (found, true);
    }
}

public enum SoundTransportState { Stopped, Playing, Paused }

/// <summary>What <see cref="SoundTransport.Update"/> observed.</summary>
public enum SoundTransportEvent { None, Looped, Finished }

/// <summary>
/// The play/pause/stop/rewind state of the preview, independent of the audio device. The device reports its position through
/// <see cref="Update"/>; the UI asks for the state to show the buttons and the time.
/// </summary>
public sealed class SoundTransport
{
    public SoundTransportState State { get; private set; } = SoundTransportState.Stopped;

    public double Position { get; private set; }

    public double Duration { get; private set; }

    public bool Loop { get; set; }

    /// <summary>Sets the length of the rendered song and returns to the start.</summary>
    public void Load(double durationSeconds)
    {
        Duration = Math.Max(0, durationSeconds);
        Position = 0;
        State = SoundTransportState.Stopped;
    }

    /// <summary>Starts or resumes; a finished song starts again from the beginning. Returns false when nothing is loaded.</summary>
    public bool Play()
    {
        if (Duration <= 0) { return false; }
        if (Position >= Duration) { Position = 0; }
        State = SoundTransportState.Playing;
        return true;
    }

    public void Pause()
    {
        if (State == SoundTransportState.Playing) { State = SoundTransportState.Paused; }
    }

    public void TogglePlayPause()
    {
        if (State == SoundTransportState.Playing) { Pause(); } else { Play(); }
    }

    public void Stop()
    {
        State = SoundTransportState.Stopped;
        Position = 0;
    }

    /// <summary>Back to the start; keeps playing when it was playing.</summary>
    public void Rewind() => Position = 0;

    public void Seek(double seconds) => Position = Math.Clamp(seconds, 0, Duration);

    /// <summary>Takes the position the audio device reports while playing; wraps or finishes at the end.</summary>
    public SoundTransportEvent Update(double positionSeconds)
    {
        if (State != SoundTransportState.Playing) { return SoundTransportEvent.None; }
        if (positionSeconds < Duration)
        {
            Position = Math.Max(0, positionSeconds);
            return SoundTransportEvent.None;
        }

        if (Loop)
        {
            Position = 0;
            return SoundTransportEvent.Looped;
        }

        Stop();
        return SoundTransportEvent.Finished;
    }

    /// <summary>"m:ss.t" for the time display.</summary>
    public static string FormatTime(double seconds)
    {
        var s = Math.Max(0, seconds);
        var minutes = (int)(s / 60);
        return $"{minutes}:{s - minutes * 60:00.0}".Replace(',', '.');
    }

    public string Display => $"{FormatTime(Position)} / {FormatTime(Duration)}";
}
