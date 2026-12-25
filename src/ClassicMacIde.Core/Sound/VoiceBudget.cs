namespace ClassicMacIde.Core.Sound;

/// <summary>What a hardware voice is used for in a game or tune.</summary>
public enum VoiceRole
{
    /// <summary>Plays a music track; sound effects never take it.</summary>
    Music,
    /// <summary>Reserved for sound effects; music tracks are never written to it.</summary>
    Effect,
    /// <summary>Plays the lowest-importance music track until an effect needs a voice (the effect steals it, the track resumes at its next note).</summary>
    Shared,
}

/// <summary>One hardware voice of a platform profile: its role, its SID (0-based, 0 for chips without several copies) and its default level.</summary>
public sealed record VoiceSlot(int Index, VoiceRole Role, int Chip, int ChipVoice, string Label, double Level);

/// <summary>
/// The voices a platform profile offers and how a tune and the sound effects share them: music voices, voices reserved
/// for effects, an optional stealable voice, and the default level of every voice (see <see cref="MixBalance"/>).
/// </summary>
public sealed record VoiceBudget(string Id, string Name, string ChipId, int ChipCount, IReadOnlyList<VoiceSlot> Slots, double EffectHeadroom, string Notes)
{
    public int TotalVoices => Slots.Count;
    public int MusicVoices => Slots.Count(s => s.Role == VoiceRole.Music);
    public int EffectVoices => Slots.Count(s => s.Role == VoiceRole.Effect);
    public int SharedVoices => Slots.Count(s => s.Role == VoiceRole.Shared);

    /// <summary>Voices a tune may use: music voices first, then the stealable ones.</summary>
    public IReadOnlyList<VoiceSlot> TuneSlots => [.. Slots.Where(s => s.Role == VoiceRole.Music), .. Slots.Where(s => s.Role == VoiceRole.Shared)];

    /// <summary>Number of tracks the tune of this profile has.</summary>
    public int TuneTracks => MusicVoices + SharedVoices;
}

/// <summary>
/// The SID address layout of the Commodore 64 Ultimate (UltiSID address editor): which $Dxxx base each SID answers on.
/// The table follows the Ultimate documentation (4 and 8 UltiSIDs by splitting the two UltiSID ranges on address lines
/// A6, A7 and A8); the setting names and the mapping are to be confirmed on the hardware (see docs/hardware-checklist-c64u.md).
/// </summary>
public static class SidLayout
{
    public static readonly IReadOnlyList<int> AllowedCounts = [1, 2, 4, 8];

    public static int Normalize(int count) => count >= 8 ? 8 : count >= 4 ? 4 : count >= 2 ? 2 : 1;

    /// <summary>Base addresses of SID 1..count. SID 1 is the C64's own address; further SIDs follow the Ultimate's UltiSID mapping.</summary>
    public static IReadOnlyList<int> Addresses(int count) => Normalize(count) switch
    {
        1 => [0xD400],
        2 => [0xD400, 0xD420],
        4 => [0xD400, 0xD420, 0xD440, 0xD460],
        _ => [0xD400, 0xD420, 0xD480, 0xD4A0, 0xD500, 0xD520, 0xD580, 0xD5A0],
    };

    /// <summary>The "UltiSID Range Split" setting that gives the layout of <paramref name="count"/> SIDs.</summary>
    public static string SplitSetting(int count) => Normalize(count) switch
    {
        1 => "UltiSID 1 at $D400, no split (UltiSID 2 unmapped or at $D420)",
        2 => "UltiSID 1 at $D400, UltiSID 2 at $D420, no split",
        4 => "UltiSID 1 at $D400, UltiSID 2 at $D420, range split on A6",
        _ => "UltiSID 1 at $D400, UltiSID 2 at $D420, range split on A7 and A8, auto address mirroring off",
    };

    /// <summary>Which SID and which voice of it a flat voice index (0-based) is.</summary>
    public static (int Sid, int Voice) Split(int voiceIndex) => (voiceIndex / 3, voiceIndex % 3);

    /// <summary>Register base of voice <paramref name="voiceIndex"/> (frequency low register).</summary>
    public static int VoiceBase(int count, int voiceIndex)
    {
        var (sid, voice) = Split(voiceIndex);
        return Addresses(count)[sid] + 7 * voice;
    }
}

public static class VoiceBudgets
{
    private static VoiceSlot S(int i, VoiceRole role, int chip, int chipVoice, string label, double level = 0) => new(i, role, chip, chipVoice, label, level);

    /// <summary>The voice budget of a chip; <paramref name="sidCount"/> applies to the SID of the Commodore 64 Ultimate (1, 2, 4 or 8).</summary>
    public static VoiceBudget For(string chipId, int sidCount = 1)
    {
        sidCount = SidLayout.Normalize(sidCount);
        var roles = chipId switch
        {
            "sid6581" or "sid8580" => SidRoles(sidCount),
            "paula" => [VoiceRole.Music, VoiceRole.Music, VoiceRole.Music, VoiceRole.Effect],
            "opl2" => Repeat(VoiceRole.Music, 7).Concat(Repeat(VoiceRole.Effect, 2)).ToArray(),
            "opl3" => Repeat(VoiceRole.Music, 15).Concat(Repeat(VoiceRole.Effect, 3)).ToArray(),
            "gus" => Repeat(VoiceRole.Music, 11).Concat(Repeat(VoiceRole.Effect, 3)).ToArray(),
            "midi" => Repeat(VoiceRole.Music, 13).Concat(Repeat(VoiceRole.Effect, 3)).ToArray(),
            "msxpsg" => [VoiceRole.Music, VoiceRole.Shared, VoiceRole.Effect],
            "nesapu" => [VoiceRole.Music, VoiceRole.Effect, VoiceRole.Effect],
            "sn76489" => [VoiceRole.Music, VoiceRole.Effect, VoiceRole.Effect, VoiceRole.Effect],
            "gbapu" => [VoiceRole.Music, VoiceRole.Effect, VoiceRole.Shared, VoiceRole.Effect],
            "mikey" => [VoiceRole.Music, VoiceRole.Effect, VoiceRole.Effect, VoiceRole.Effect],
            "ay8910" => [VoiceRole.Music, VoiceRole.Music, VoiceRole.Music, VoiceRole.Music, VoiceRole.Shared, VoiceRole.Effect],
            "macsnd" => [VoiceRole.Music, VoiceRole.Music, VoiceRole.Music, VoiceRole.Effect],
            "vidc" => [VoiceRole.Music, VoiceRole.Effect],
            "pcspeaker" or "applespk" or "sbpcm" => [VoiceRole.Shared],
            _ => [VoiceRole.Music, VoiceRole.Music, VoiceRole.Shared],
        };

        var perChip = chipId switch { "sid6581" or "sid8580" => 3, "ay8910" or "msxpsg" => 3, _ => roles.Length };
        var chipCount = chipId switch { "sid6581" or "sid8580" => sidCount, _ => 1 };
        var headroom = roles.Contains(VoiceRole.Effect) ? 0.25 : 0.0;
        var name = chipId switch
        {
            "sid6581" or "sid8580" => sidCount == 1 ? "SID (1 chip, 3 voices)" : $"{sidCount} SIDs ({sidCount * 3} voices)",
            "paula" => "Paula (4 channels)",
            "opl2" => "OPL2 (9 voices)",
            "opl3" => "OPL3 (18 voices)",
            "gus" => "Gravis UltraSound (14 active voices)",
            "midi" => "General MIDI (16 channels)",
            "msxpsg" => "MSX PSG (3 voices)",
            "nesapu" => "NES APU (2 pulse voices and noise)",
            "sn76489" => "Sega PSG (3 square voices and noise)",
            "gbapu" => "Game Boy sound unit (4 channels)",
            "mikey" => "Atari Lynx Mikey (4 voices)",
            "ay8910" => "Mockingboard (2 x AY-3-8910, 6 voices)",
            "macsnd" => "Mac Sound Manager (4 mixed channels)",
            "pcspeaker" => "PC speaker (1 voice)",
            "applespk" => "Apple II speaker (1 voice)",
            "sbpcm" => "Sound Blaster PCM (1 stream)",
            _ => chipId,
        };

        var musicIndex = 0; var effectIndex = 0;
        var provisional = new List<VoiceSlot>();
        for (var i = 0; i < roles.Length; i++)
        {
            var label = roles[i] switch
            {
                VoiceRole.Music => $"Music {++musicIndex}",
                VoiceRole.Effect => $"Effect {++effectIndex}",
                _ => "Music (stealable)",
            };
            provisional.Add(S(i, roles[i], i / perChip, i % perChip, label));
        }

        var slots = MixBalance.WithDefaultLevels(provisional, headroom);
        return new VoiceBudget(chipId + (sidCount > 1 ? "-" + sidCount : string.Empty), name, chipId, chipCount, slots, headroom, Notes(chipId, sidCount));
    }

    private static VoiceRole[] Repeat(VoiceRole role, int count) => Enumerable.Repeat(role, count).ToArray();

    /// <summary>1 SID: two music voices and a stealable third; 2 SIDs: SID 1 and a music voice, a stealable voice and an effect voice on SID 2; 4 SIDs: the last SID is for effects; 8 SIDs: the last two.</summary>
    private static VoiceRole[] SidRoles(int sidCount) => sidCount switch
    {
        1 => [VoiceRole.Music, VoiceRole.Music, VoiceRole.Shared],
        2 => [VoiceRole.Music, VoiceRole.Music, VoiceRole.Music, VoiceRole.Music, VoiceRole.Shared, VoiceRole.Effect],
        4 => [.. Repeat(VoiceRole.Music, 9), .. Repeat(VoiceRole.Effect, 3)],
        _ => [.. Repeat(VoiceRole.Music, 18), .. Repeat(VoiceRole.Effect, 6)],
    };

    private static string Notes(string chipId, int sidCount) => chipId switch
    {
        "sid6581" or "sid8580" when sidCount == 1 => "The SID has no per-voice volume: the level of a voice is its sustain level. Effects take voice 3 (the music track on it pauses).",
        "sid6581" or "sid8580" => $"{sidCount} SIDs on the Commodore 64 Ultimate; the last SID(s) are reserved for effects. Address layout: " + string.Join(", ", SidLayout.Addresses(sidCount).Select(a => "$" + a.ToString("X4"))) + " (verify on hardware).",
        "paula" => "Four DMA channels, 64 volume steps each. Channel 4 is the effect channel; channels pair left/right.",
        "opl2" or "opl3" => "FM voices; a note's level is the operator output level. The last voices are reserved for effects.",
        "pcspeaker" or "applespk" => "One 1-bit voice: no mixing. An effect interrupts the tune; the tune resumes after it.",
        _ => string.Empty,
    };
}

/// <summary>
/// Level model: every voice has a default level so that all voices sounding at full volume together stay at or below
/// full scale (the sum of the levels is 1), with a fixed share of that headroom kept for the effect voices.
/// </summary>
public static class MixBalance
{
    /// <summary>Sets the default level of every voice: music and stealable voices share <c>1 - headroom</c>, effect voices the headroom.</summary>
    public static IReadOnlyList<VoiceSlot> WithDefaultLevels(IReadOnlyList<VoiceSlot> slots, double effectHeadroom)
    {
        var tune = slots.Count(s => s.Role != VoiceRole.Effect);
        var effects = slots.Count - tune;
        var tuneShare = effects == 0 || tune == 0 ? 1.0 : 1.0 - effectHeadroom;
        return [.. slots.Select(s => s with { Level = s.Role == VoiceRole.Effect ? effectHeadroom / effects : tuneShare / tune })];
    }

    /// <summary>Sum of the levels of all voices (never above 1 for a budget's defaults).</summary>
    public static double PeakSum(VoiceBudget budget) => budget.Slots.Sum(s => s.Level);

    /// <summary>Headroom of the voices playing at full level, in dB below full scale (0 when they exactly fill it).</summary>
    public static double HeadroomDb(double peak) => peak <= 0 ? double.PositiveInfinity : -20 * Math.Log10(Math.Max(peak, 1e-9));

    /// <summary>Peak of the tune alone with every music track at its fader.</summary>
    public static double TunePeak(SoundProject project, VoiceBudget budget)
    {
        var assignment = VoiceAssignment.Resolve(project, budget);
        var peak = 0.0;
        for (var track = 0; track < project.ChannelCount; track++)
        {
            if (assignment[track].Slot is { } slot && !assignment[track].IsEffectReserved && SoundMixer.IsAudible(project, track))
            {
                peak += slot.Level * SoundMixer.Gain(project, track);
            }
        }

        return peak;
    }

    /// <summary>
    /// Gain of a track relative to the loudest voice (0..1), the factor that scales a track's volume in the preview and the
    /// exporters. Chips that already divide their output by the voice count therefore stay peak safe.
    /// </summary>
    public static double TrackGain(SoundProject project, VoiceBudget budget, int track)
    {
        if (!project.ReserveEffectVoices) { return 1; }
        var assignment = VoiceAssignment.Resolve(project, budget);
        if (track < 0 || track >= assignment.Count || assignment[track].Slot is not { } slot) { return 1; }
        var max = budget.Slots.Max(s => s.Level);
        return max <= 0 ? 1 : Math.Clamp(slot.Level / max, 0, 1);
    }

    /// <summary>Scales a 0..15 SID sustain nibble by the voice gain (the SID has no per-voice volume).</summary>
    public static int ScaleNibble(int nibble, double gain) => Math.Clamp((int)Math.Round(nibble * gain), 0, 15);
}

/// <summary>Where a project track plays: the voice slot of the budget, the SID and the voice on it.</summary>
public sealed record TrackVoice(int Track, VoiceSlot? Slot, int Sid, int Voice, bool Reserving = true)
{
    public bool HasVoice => Slot is not null;
    /// <summary>True when the track sits on an effect-reserved voice of a song that reserves effect voices (the tune export skips it).</summary>
    public bool IsEffectReserved => Reserving && Slot?.Role == VoiceRole.Effect;
}

public static class VoiceAssignment
{
    /// <summary>
    /// Maps every track of the project to a voice: track <i>n</i> takes the <i>n</i>th tune voice (music voices, then the stealable
    /// ones); tracks past those take the effect-reserved voices (marked reserved: the tune export skips them); an explicit
    /// <see cref="SoundProject.TrackSids"/> entry puts the track on the next free voice of that SID instead.
    /// </summary>
    public static IReadOnlyList<TrackVoice> Resolve(SoundProject project, VoiceBudget budget)
    {
        var tune = budget.TuneSlots;
        var reserved = budget.Slots.Where(s => s.Role == VoiceRole.Effect).ToList();
        var result = new TrackVoice[project.ChannelCount];
        var taken = new HashSet<int>();
        for (var t = 0; t < project.ChannelCount; t++)
        {
            var sid = t < project.TrackSids.Count ? project.TrackSids[t] : -1;
            if (sid >= 0 && sid < budget.ChipCount)
            {
                var slot = budget.Slots.FirstOrDefault(s => s.Chip == sid && !taken.Contains(s.Index) && s.Role != VoiceRole.Effect)
                           ?? budget.Slots.FirstOrDefault(s => s.Chip == sid && !taken.Contains(s.Index));
                if (slot is not null) { taken.Add(slot.Index); result[t] = new TrackVoice(t, slot, slot.Chip, slot.ChipVoice, project.ReserveEffectVoices); }
            }
        }

        var nextTune = 0; var nextReserved = 0;
        for (var t = 0; t < project.ChannelCount; t++)
        {
            if (result[t] is not null) { continue; }
            VoiceSlot? slot = null;
            while (nextTune < tune.Count && taken.Contains(tune[nextTune].Index)) { nextTune++; }
            if (nextTune < tune.Count) { slot = tune[nextTune++]; }
            else
            {
                while (nextReserved < reserved.Count && taken.Contains(reserved[nextReserved].Index)) { nextReserved++; }
                if (nextReserved < reserved.Count) { slot = reserved[nextReserved++]; }
            }

            if (slot is not null) { taken.Add(slot.Index); }
            result[t] = new TrackVoice(t, slot, slot?.Chip ?? 0, slot?.ChipVoice ?? 0, project.ReserveEffectVoices);
        }

        return result;
    }

    /// <summary>The voice budget a project uses: its chip (platform default when empty) and SID count.</summary>
    public static VoiceBudget BudgetOf(SoundProject project) =>
        VoiceBudgets.For(string.IsNullOrEmpty(project.ChipId) ? "sid6581" : project.ChipId, project.SidCount);
}

/// <summary>
/// Run-time sharing of the voices between the tune and sound effects, the same rules the C player (retro_sound.h, the SID
/// players) follows: an effect takes a free reserved voice; when all are busy it replaces the reserved voice with the lowest
/// priority (the oldest on a tie) if its own priority is at least as high; failing that it takes a stealable voice (the music
/// track on it pauses until its next note). Music-only voices are never stolen. A taken voice is released for
/// <see cref="StealGapFrames"/> frame first so the change does not click.
/// </summary>
public sealed class VoiceAllocator
{
    public const int StealGapFrames = 1;

    private readonly VoiceBudget _budget;
    private readonly int[] _until;
    private readonly int[] _priority;
    private readonly int[] _started;
    private readonly int[] _effectId;
    private int _frame;

    public VoiceAllocator(VoiceBudget budget)
    {
        _budget = budget;
        var n = budget.TotalVoices;
        _until = new int[n]; _priority = new int[n]; _started = new int[n]; _effectId = new int[n];
        Array.Fill(_effectId, -1);
    }

    public int Frame => _frame;
    public int Steals { get; private set; }
    public int Dropped { get; private set; }

    /// <summary>True while an effect holds the voice.</summary>
    public bool IsEffectActive(int slot) => _effectId[slot] >= 0 && _frame < _until[slot];

    /// <summary>Whether the music track on <paramref name="slot"/> sounds (not taken by an effect).</summary>
    public bool MusicAudible(int slot) => _budget.Slots[slot].Role != VoiceRole.Effect && !IsEffectActive(slot);

    public int ActiveEffects => Enumerable.Range(0, _budget.TotalVoices).Count(IsEffectActive);

    public void Advance(int frames = 1)
    {
        _frame += frames;
        for (var i = 0; i < _effectId.Length; i++)
        {
            if (_effectId[i] >= 0 && _frame >= _until[i]) { _effectId[i] = -1; }
        }
    }

    /// <summary>Starts an effect of <paramref name="frames"/> frames; returns the voice slot, or -1 when it was dropped (every voice it may take is busy with a more important effect).</summary>
    public int StartEffect(int effectId, int priority, int frames)
    {
        var reserved = _budget.Slots.Where(s => s.Role == VoiceRole.Effect).Select(s => s.Index).ToList();
        var shared = _budget.Slots.Where(s => s.Role == VoiceRole.Shared).Select(s => s.Index).ToList();
        var pick = reserved.Where(i => !IsEffectActive(i)).Cast<int?>().FirstOrDefault()
                   ?? shared.Where(i => !IsEffectActive(i)).Cast<int?>().FirstOrDefault();
        var stolen = false;
        if (pick is null)
        {
            var victim = reserved.Concat(shared).Where(IsEffectActive)
                .OrderBy(i => _priority[i]).ThenBy(i => _started[i]).Cast<int?>().FirstOrDefault();
            if (victim is { } v && _priority[v] <= priority) { pick = v; stolen = true; }
        }

        if (pick is not { } slot) { Dropped++; return -1; }
        if (stolen || _budget.Slots[slot].Role == VoiceRole.Shared) { Steals++; }
        _effectId[slot] = effectId;
        _priority[slot] = priority;
        _started[slot] = _frame;
        _until[slot] = _frame + StealGapFrames + Math.Max(1, frames);
        return slot;
    }
}
