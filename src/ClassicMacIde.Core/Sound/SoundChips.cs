namespace ClassicMacIde.Core.Sound;

/// <summary>What kind of voice a chip channel can play.</summary>
[Flags]
public enum SoundChannelKind { None = 0, Tone = 1, Noise = 2, Sample = 4, Fm = 8, Wave = 16, Midi = 32 }

/// <summary>
/// Chip-neutral description of a sound chip: channel layout, instrument parameters, note range maths,
/// supported effect commands and pattern limits. The tracker UI and exporters query this instead of hard-coding chips.
/// </summary>
public sealed record SoundChip(
    string Id,
    string Name,
    int Channels,
    SoundChannelKind Kinds,
    IReadOnlyList<string> InstrumentParameters,
    int LowestMidi,
    int HighestMidi,
    IReadOnlyList<string> Effects,
    int MaxPatternRows,
    SoundExportFormat? Export,
    string Notes)
{
    /// <summary>Frequency register / period value for a MIDI note on this chip, or -1 where the chip has no pitch register.</summary>
    public int PitchRegister(int midi) => Id switch
    {
        "sid6581" or "sid8580" => SoundTables.SidFrequency(SoundSynth.MidiToHz(midi)),
        "paula" => SoundExporters.ModPeriod(midi),
        "opl2" or "opl3" => SoundTables.OplFrequency(SoundSynth.MidiToHz(midi)).FNumber,
        "pcspeaker" => SoundTables.PcSpeakerDivisor(SoundSynth.MidiToHz(midi)),
        "ay8910" => SoundTables.PsgPeriod(SoundSynth.MidiToHz(midi)),
        "msxpsg" => SoundTables.PsgPeriod(SoundSynth.MidiToHz(midi), SoundTables.MsxPsgClock),
        "applespk" => SoundTables.AppleHalfPeriodCycles(SoundSynth.MidiToHz(midi)),
        "nesapu" => SoundTables.PsgPeriod(SoundSynth.MidiToHz(midi), 1789773) - 1,
        "sn76489" => SoundTables.PsgPeriod(SoundSynth.MidiToHz(midi), 3579545 / 2),
        // Half period of the square wave in microseconds (the timer of a Mikey audio channel).
        "mikey" => (int)Math.Round(500000 / SoundSynth.MidiToHz(midi)),
        "macsnd" => midi,
        "gbapu" => 2048 - (int)Math.Round(131072 / SoundSynth.MidiToHz(midi)),
        _ => -1,
    };

    public bool InRange(int midi) => midi >= LowestMidi && midi <= HighestMidi;
}

public static class SoundChips
{
    private static readonly string[] SidParams = ["Waveform", "Attack", "Decay", "Sustain", "Release", "Pulse width", "Ring mod", "Sync", "Filter mode", "Filter cutoff", "Resonance"];
    private static readonly string[] Common = ["Volume", "Arpeggio", "Slide up", "Slide down", "Vibrato", "Set speed"];

    public static readonly IReadOnlyList<SoundChip> All =
    [
        new("sid6581", "MOS 6581 SID (C64/C128)", 3, SoundChannelKind.Tone | SoundChannelKind.Noise, SidParams, 12, 107, Common, 128, SoundExportFormat.Sid, "Original SID; filter is strongly non-linear."),
        new("sid8580", "MOS 8580 SID (C64C/C128D)", 3, SoundChannelKind.Tone | SoundChannelKind.Noise, SidParams, 12, 107, Common, 128, SoundExportFormat.Sid, "Cleaner filter; same register set."),
        new("paula", "Amiga Paula", 4, SoundChannelKind.Sample, ["Sample", "Loop start", "Loop length", "Volume 0..64", "Finetune"], 36, 83, [.. Common, "Tone portamento", "Vibrato and volume slide", "Tremolo", "Volume slide", "Sample offset", "Position jump", "Pattern break", "MOD extended (Exx)"], 64, SoundExportFormat.Paula, "ProTracker MOD model: 4 DMA channels, 113..856 periods."),
        new("pcspeaker", "PC speaker (PIT channel 2)", 1, SoundChannelKind.Tone, ["Pitch"], 24, 108, ["Arpeggio", "Slide up", "Slide down"], 256, SoundExportFormat.PcSpeaker, "1-bit, one voice."),
        new("opl2", "Yamaha YM3812 OPL2 (AdLib)", 9, SoundChannelKind.Fm, ["Op1 mult", "Op1 level", "Op1 AR/DR", "Op1 SL/RR", "Op1 wave", "Op2 mult", "Op2 level", "Op2 AR/DR", "Op2 SL/RR", "Op2 wave", "Feedback", "Connection"], 12, 107, Common, 256, SoundExportFormat.AdLib, "9 two-operator voices; 4 waveforms."),
        new("opl3", "Yamaha YMF262 OPL3 (Sound Blaster Pro 2/16)", 18, SoundChannelKind.Fm, ["Op1..Op4 parameters", "Algorithm", "Wave 0..7", "Panning"], 12, 107, Common, 256, SoundExportFormat.AdLib, "18 voices, 4-op mode, 8 waveforms, stereo."),
        new("sbpcm", "Sound Blaster PCM (DSP, 8-bit DMA)", 1, SoundChannelKind.Sample, ["Sample", "Rate 4..44 kHz"], 0, 127, ["Volume"], 256, null, "Single DMA stream; software mixing needed for more voices."),
        new("gus", "Gravis UltraSound (GF1)", 32, SoundChannelKind.Sample | SoundChannelKind.Wave, ["Sample", "Loop", "Envelope", "Panning"], 0, 127, Common, 256, null, "Wavetable, 14..32 voices in hardware."),
        new("midi", "General MIDI / MPU-401 (Roland MT-32, SC-55, AWE32)", 16, SoundChannelKind.Midi, ["Program 0..127", "Bank", "Channel"], 0, 127, ["Volume", "Pan", "Program change"], 256, null, "Output is a MIDI stream; patches live in the synth."),
        new("ay8910", "General Instrument AY-3-8910 (Mockingboard, CP/M, MSX)", 3, SoundChannelKind.Tone | SoundChannelKind.Noise, ["Tone/Noise mixer", "Volume 0..15", "Envelope shape", "Envelope period"], 24, 108, Common, 128, SoundExportFormat.Psg, "Three tone channels, one noise generator."),
        new("pokey", "Atari POKEY", 4, SoundChannelKind.Tone | SoundChannelKind.Noise, ["Distortion", "Volume 0..15"], 36, 96, ["Volume"], 128, null, "Four channels; 8-bit dividers."),
        new("msxpsg", "MSX PSG (AY-3-8910 / YM2149, 3 voices)", 3, SoundChannelKind.Tone | SoundChannelKind.Noise, ["Tone/Noise mixer", "Volume 0..15", "Envelope shape", "Envelope period"], 24, 108, Common, 128, SoundExportFormat.Psg, "The built-in sound of every MSX: three tone channels, one noise generator."),
        new("nesapu", "NES APU (2 pulse voices and noise)", 3, SoundChannelKind.Tone | SoundChannelKind.Noise, ["Volume 0..15", "Pitch"], 33, 108, ["Arpeggio"], 128, null, "The games play the tune on pulse 1, effects on pulse 2 and hits on the noise channel; the preview is the generic synth."),
        new("sn76489", "Sega PSG (SN76489 family: 3 square voices and noise)", 4, SoundChannelKind.Tone | SoundChannelKind.Noise, ["Volume 0..15", "Noise mode"], 45, 108, ["Arpeggio"], 128, null, "The games play the tune on tone channel 1, effects on channel 2 and hits on the noise channel; the preview is the generic synth."),
        new("gbapu", "Game Boy sound unit (2 pulse, wave, noise)", 4, SoundChannelKind.Tone | SoundChannelKind.Noise | SoundChannelKind.Wave, ["Duty", "Volume 0..15", "Envelope", "Sweep"], 36, 96, ["Volume"], 128, null, "The games play the tune on pulse channel 1, effects on pulse channel 2 and noise; the preview is the generic synth."),
        new("mikey", "Atari Lynx Mikey (4 voices)", 4, SoundChannelKind.Tone | SoundChannelKind.Noise, ["Volume 0..127", "Pitch"], 36, 108, ["Arpeggio"], 128, null, "The games play the tune on channel A and effects on channel B; the preview is the generic synth."),
        new("applespk", "Apple II speaker ($C030)", 1, SoundChannelKind.Tone, ["Pitch"], 36, 96, ["Arpeggio"], 256, SoundExportFormat.AppleSpeaker, "1-bit; CPU is busy while playing."),
        new("vidc", "Acorn VIDC sound (RISC OS voices)", 2, SoundChannelKind.Tone, ["Pitch"], 36, 96, ["Arpeggio"], 256, null, "The games play tones on two of the RISC OS voices; the preview is the generic synth."),
        new("saa1099", "Philips SAA1099 x2 (Game Blaster / CMS)", 12, SoundChannelKind.Tone | SoundChannelKind.Noise, ["Volume 0..15", "Tone/Noise", "Panning"], 24, 107, Common, 256, null, "Two chips of six square-wave voices, stereo."),
        new("sn76496", "TI SN76496 (Tandy, PCjr, IBM PS/1)", 4, SoundChannelKind.Tone | SoundChannelKind.Noise, ["Volume 0..15", "Noise mode"], 45, 107, Common, 256, null, "Three square-wave voices and one noise generator."),
        new("lptdac", "Parallel port DAC (Covox, Disney Sound Source)", 1, SoundChannelKind.Sample, ["Sample", "Rate"], 0, 127, ["Volume"], 256, null, "8-bit samples mixed by the CPU; the Sound Source is fixed at 7 kHz."),
        new("macsnd", "Macintosh Sound Manager (snd)", 1, SoundChannelKind.Tone | SoundChannelKind.Sample, ["Synth", "Sample"], 0, 127, ["Volume"], 256, SoundExportFormat.MacSndNotes, "Format 1 note commands or format 2 sampled resource."),
    ];

    public static SoundChip? ById(string id) => All.FirstOrDefault(c => c.Id == id);

    /// <summary>Chips a project of the given platform can target.</summary>
    public static IReadOnlyList<SoundChip> For(string platformId)
    {
        string[] ids = Platforms.PlatformFamily.Base(platformId) switch
        {
            "c64" => ["sid6581", "sid8580"],
            "amiga" => ["paula"],
            "atari-st" => ["ay8910"],
            "apple2" => ["applespk", "ay8910"],
            "atari8" => ["pokey"],
            "zx-spectrum" => ["ay8910"],
            "dos-x86" or "dos-desktop" => ["pcspeaker", "opl2", "opl3", "sbpcm", "gus", "midi", "saa1099", "sn76496", "ay8910", "sid6581", "lptdac"],
            "mac" => ["macsnd"],
            "archimedes" => ["vidc"],
            "msx" => ["msxpsg"],
            "nes" => ["nesapu"],
            "sms" or "gamegear" => ["sn76489"],
            "megadrive" => ["sn76496"],
            "gameboy" => ["gbapu"],
            "lynx" => ["mikey"],
            _ => [],
        };
        return ids.Select(i => ById(i)!).ToArray();
    }
}

public enum SoundCardCapability { Fm = 1, Pcm = 2, Midi = 4, Wavetable = 8, Psg = 16, Speaker = 32 }

/// <summary>A sound device PCem or another emulator can present to the guest.</summary>
public sealed record SoundCard(string Id, string Name, string Emulator, SoundCardCapability Capabilities, string ChipIds)
{
    public bool Has(SoundCardCapability c) => (Capabilities & c) == c;
}

/// <summary>Sound hardware selectable per emulator (ids for PCem match its sound card configuration names).</summary>
public static class SoundCardCatalog
{
    private const SoundCardCapability F = SoundCardCapability.Fm, P = SoundCardCapability.Pcm, M = SoundCardCapability.Midi, W = SoundCardCapability.Wavetable, G = SoundCardCapability.Psg;

    public static readonly IReadOnlyList<SoundCard> All =
    [
        new("none", "None (PC speaker only)", "pcem", SoundCardCapability.Speaker, "pcspeaker"),
        new("adlib", "Adlib", "pcem", F, "opl2"),
        new("sb", "Sound Blaster 1.0", "pcem", F | P, "opl2,sbpcm"),
        new("sb1.5", "Sound Blaster 1.5", "pcem", F | P, "opl2,sbpcm"),
        new("sbmcv", "Sound Blaster MCV", "pcem", F | P, "opl2,sbpcm"),
        new("sb2.0", "Sound Blaster 2.0", "pcem", F | P, "opl2,sbpcm"),
        new("sbprov1", "Sound Blaster Pro v1", "pcem", F | P, "opl2,sbpcm"),
        new("sbprov2", "Sound Blaster Pro v2", "pcem", F | P, "opl3,sbpcm"),
        new("sbpromcv", "Sound Blaster Pro MCV", "pcem", F | P, "opl3,sbpcm"),
        new("sb16", "Sound Blaster 16", "pcem", F | P | M, "opl3,sbpcm,midi"),
        new("sbawe32", "Sound Blaster AWE32", "pcem", F | P | M | W, "opl3,sbpcm,midi"),
        new("adlibgold", "Adlib Gold", "pcem", F | P, "opl3,sbpcm"),
        new("wss", "Windows Sound System", "pcem", P, "sbpcm"),
        new("azt2316a", "Aztech Sound Galaxy Pro 16 AB (Washington)", "pcem", F | P | M, "opl3,sbpcm,midi"),
        new("azt1605", "Aztech Sound Galaxy Nova 16 Extra (Clinton)", "pcem", F | P | M, "opl3,sbpcm,midi"),
        new("pas16", "Pro Audio Spectrum 16", "pcem", F | P, "opl3,sbpcm"),
        new("es1371", "Ensoniq AudioPCI (ES1371)", "pcem", P | M | W, "sbpcm,midi"),
        new("sbpci128", "Sound Blaster PCI 128", "pcem", P | M | W, "sbpcm,midi"),
        new("gus", "Gravis UltraSound", "pcem", P | W, "gus"),
        new("cms", "Creative Music System / Game Blaster", "pcem", G, "saa1099"),
        new("ssi2001", "Innovation SSI-2001 (SID)", "pcem", G, "sid6581"),
        new("ps1", "IBM PS/1 Audio Card", "pcem", G | P, "sn76496,sbpcm"),
        new("pssj", "Tandy PSSJ", "pcem", G, "sn76496"),
        new("dss", "Disney Sound Source (LPT)", "pcem", P, "lptdac"),
        new("covox", "Covox Speech Thing (LPT DAC)", "pcem", P, "lptdac"),
        new("covox-stereo", "Stereo LPT DAC (Stereo-on-1)", "pcem", P, "lptdac"),
        new("mmb", "Mindscape Music Board (PicoMEM)", "picomem", G, "ay8910"),
        new("mpu401", "Roland MPU-401 / MT-32 / SC-55 (MIDI out)", "pcem", M, "midi"),
        new("vice-6581", "SID 6581 (reSID)", "vice", G, "sid6581"),
        new("vice-8580", "SID 8580 (reSID)", "vice", G, "sid8580"),
        new("vice-fastsid", "FastSID (low CPU)", "vice", G, "sid6581"),
        new("winuae-paula", "Paula (4-channel, filter option)", "winuae", P, "paula"),
        new("winuae-ahi", "AHI (CPU-mixed 16-bit sound)", "winuae", P, "sbpcm"),
        new("applewin-speaker", "Apple II speaker", "applewin", SoundCardCapability.Speaker, "applespk"),
        new("applewin-mockingboard", "Mockingboard (2x AY-3-8910)", "applewin", G, "ay8910"),
        new("applewin-phasor", "Phasor (4x AY-3-8910)", "applewin", G, "ay8910"),
        new("basilisk-sound", "Basilisk II / SheepShaver Sound Manager output", "basilisk", P, "macsnd"),
    ];

    public static IEnumerable<SoundCard> ForEmulator(string emulator) => All.Where(c => c.Emulator == emulator);

    public static IEnumerable<SoundCard> WithChip(string chipId) => All.Where(c => c.ChipIds.Split(',').Contains(chipId));
}
