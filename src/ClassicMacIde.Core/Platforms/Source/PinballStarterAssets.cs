using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The sound project that ships with Orbit Pinball (<c>pinball.cmsound</c>): one short effect per table event and a bouncy
/// looping chip tune (lead, bass and a noise hi-hat), written for the Sound editor so a user can change them. The
/// effects are named after the events the engine reports (<c>PIN_SFX_*</c> in pinball_engine.h).
/// </summary>
internal static class PinballStarterAssets
{
    /// <summary>The effect names in the order of the engine's sound events 1..9.</summary>
    internal static readonly string[] EffectNames = ["flipper", "bumper", "sling", "target", "lane", "launch", "drain", "bonus", "tilt", "skill"];

    internal static SoundProject CreateSound()
    {
        var sound = new SoundProject { Name = "pinball", Tempo = 150, RowsPerBeat = 4, ChannelCount = 3, FrameHz = 50, LoopIndex = 0 };
        sound.Instruments.Add(new SoundInstrument { Name = "Bounce lead", Waveform = SoundWaveform.Pulse, PulseWidth = 0.25, AttackMs = 2, DecayMs = 90, Sustain = 8, ReleaseMs = 60 });
        sound.Instruments.Add(new SoundInstrument { Name = "Rubber bass", Waveform = SoundWaveform.Triangle, AttackMs = 2, DecayMs = 120, Sustain = 12, ReleaseMs = 80 });
        sound.Instruments.Add(new SoundInstrument { Name = "Hat", Waveform = SoundWaveform.Noise, AttackMs = 1, DecayMs = 40, Sustain = 0, ReleaseMs = 20 });

        sound.Effects.Add(new SoundEffect { Name = "flipper", Waveform = SoundWaveform.Pulse, StartHz = 240, EndHz = 110, DurationMs = 70, DecayMs = 40, Sustain = 4, ReleaseMs = 20, PulseWidth = 0.5 });
        sound.Effects.Add(new SoundEffect { Name = "bumper", Waveform = SoundWaveform.Pulse, StartHz = 700, EndHz = 1900, DurationMs = 110, DecayMs = 60, Sustain = 6, ReleaseMs = 30, PulseWidth = 0.25 });
        sound.Effects.Add(new SoundEffect { Name = "sling", Waveform = SoundWaveform.Saw, StartHz = 420, EndHz = 160, DurationMs = 90, DecayMs = 50, Sustain = 5, ReleaseMs = 20 });
        sound.Effects.Add(new SoundEffect { Name = "target", Waveform = SoundWaveform.Pulse, StartHz = 1320, EndHz = 1320, DurationMs = 60, DecayMs = 40, Sustain = 6, ReleaseMs = 20, PulseWidth = 0.125 });
        sound.Effects.Add(new SoundEffect { Name = "lane", Waveform = SoundWaveform.Pulse, StartHz = 988, EndHz = 1319, DurationMs = 130, DecayMs = 70, Sustain = 6, ReleaseMs = 40, PulseWidth = 0.5 });
        sound.Effects.Add(new SoundEffect { Name = "launch", Waveform = SoundWaveform.Saw, StartHz = 140, EndHz = 1200, DurationMs = 420, AttackMs = 10, DecayMs = 200, Sustain = 8, ReleaseMs = 100 });
        sound.Effects.Add(new SoundEffect { Name = "drain", Waveform = SoundWaveform.Triangle, StartHz = 640, EndHz = 70, DurationMs = 800, AttackMs = 5, DecayMs = 400, Sustain = 6, ReleaseMs = 250 });
        sound.Effects.Add(new SoundEffect { Name = "bonus", Waveform = SoundWaveform.Pulse, StartHz = 523, EndHz = 1047, DurationMs = 320, DecayMs = 160, Sustain = 8, ReleaseMs = 80, PulseWidth = 0.25 });
        sound.Effects.Add(new SoundEffect { Name = "tilt", Waveform = SoundWaveform.Noise, StartHz = 220, EndHz = 90, DurationMs = 520, DecayMs = 300, Sustain = 6, ReleaseMs = 150 });
        sound.Effects.Add(new SoundEffect { Name = "skill", Waveform = SoundWaveform.Pulse, StartHz = 659, EndHz = 1319, DurationMs = 260, DecayMs = 120, Sustain = 8, ReleaseMs = 60, PulseWidth = 0.25 });

        // Two 32 row patterns (two bars each): the bright theme, then an answer in A minor. Staccato lead (note, release).
        int[] leadA = [72, 76, 79, 76, 74, 77, 81, 77, 72, 76, 79, 81, 83, 79, 76, 74];
        int[] leadB = [81, 79, 76, 72, 77, 76, 74, 71, 76, 79, 83, 79, 81, 76, 72, 69];
        int[] bassA = [48, 43, 41, 45, 48, 43, 47, 43];
        int[] bassB = [45, 40, 41, 43, 45, 40, 38, 43];
        sound.Patterns.Add(Pattern("Theme", leadA, bassA));
        sound.Patterns.Add(Pattern("Answer", leadB, bassB));
        sound.Order.AddRange([0, 0, 1, 1, 0, 1]);
        return sound;
    }

    private static SoundPattern Pattern(string name, int[] lead, int[] bass)
    {
        var pattern = SoundPattern.Create(name, 32, 3);
        for (var i = 0; i < lead.Length; i++)
        {
            pattern.Channels[0][i * 2] = new SoundNote { Pitch = lead[i], Instrument = 0, Volume = 13 };
            pattern.Channels[0][i * 2 + 1] = new SoundNote { Pitch = SoundNote.Off };
        }

        for (var i = 0; i < bass.Length; i++)
        {
            pattern.Channels[1][i * 4] = new SoundNote { Pitch = bass[i], Instrument = 1, Volume = 12 };
            pattern.Channels[1][i * 4 + 2] = new SoundNote { Pitch = bass[i] + 12, Instrument = 1, Volume = 9 };
        }

        for (var row = 0; row < 32; row += 2)
        {
            pattern.Channels[2][row] = new SoundNote { Pitch = 60, Instrument = 2, Volume = row % 4 == 0 ? 8 : 4 };
        }

        return pattern;
    }
}
