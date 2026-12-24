using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace ClassicMacIde.Core.Sound;

/// <summary>
/// Player-backed exporters: C64 SID (ca65 player + song.inc, buildable to .prg and .sid), OPL register stream (IMF) with a DOS player,
/// and a ProTracker module that honours patterns, effects and Paula samples.
/// </summary>
public static class SoundTrackerExporters
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string Resource(string name)
    {
        using var s = typeof(SoundTrackerExporters).Assembly.GetManifestResourceStream("ClassicMacIde.Players." + name) ?? throw new FileNotFoundException(name);
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }

    private static SoundExportFile Text(string name, string text) => new(name, new UTF8Encoding(false).GetBytes(text.Replace("\r\n", "\n").Replace("\n", "\r\n")));

    /// <summary>The cc65 bin directory: CC65_HOME\bin, or .local-tools\cc65\bin found by walking up from <paramref name="start"/>.</summary>
    public static string? LocateCc65(string? start = null)
    {
        if (ToolDirectories.Environment("CC65_HOME") is { Length: > 0 } home && File.Exists(Path.Combine(home, "bin", "ca65.exe"))) { return Path.Combine(home, "bin"); }
        for (var dir = new DirectoryInfo(start ?? AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, ".local-tools", "cc65", "bin");
            if (File.Exists(Path.Combine(candidate, "ca65.exe"))) { return candidate; }
        }

        return null;
    }

    // ------------------------------------------------------------------ C64 SID

    /// <summary>Effects the SID player routine implements (others are dropped with a note in the export).</summary>
    public static readonly IReadOnlyList<int> SidPlayerEffects = [SoundFx.Arpeggio, SoundFx.PortaUp, SoundFx.PortaDown, SoundFx.PositionJump, SoundFx.SetVolume, SoundFx.PatternBreak, SoundFx.SetSpeed, SoundFx.PulseSlide, SoundFx.Retrigger, SoundFx.NoteCut];

    /// <summary>
    /// The SID player of a song: three voices on one SID (c64sid.s, the original small player) or, when the song is written for
    /// several SIDs (<see cref="SoundProject.SidCount"/> or more than three tracks), the N-SID player (c64sidn.s) that writes
    /// every voice through the Commodore 64 Ultimate's multi-SID address map (<see cref="SidLayout"/>).
    /// </summary>
    public static IReadOnlyList<SoundExportFile> ExportSidPlayer(SoundProject project, string chipId = "sid6581")
    {
        var notes = new List<string>();
        if (project.Order.Count == 0) { throw new ArgumentException("Song has an empty order list."); }
        var sids = SidLayout.Normalize(Math.Max(project.SidCount, (project.ChannelCount + 2) / 3));
        var nv = 3 * sids;
        var multi = sids > 1;
        if (project.ChannelCount > nv) { notes.Add($"Channels {nv + 1}..{project.ChannelCount} are not exported (the {(multi ? sids + " SIDs have " : "SID has ")}{nv} voices)."); }
        var budget = VoiceBudgets.For(chipId, sids);
        var assignment = VoiceAssignment.Resolve(project, budget);
        // flat voice -> track: the voice a track plays on follows the voice budget when the song reserves effect voices, else track n on voice n
        var trackOf = Enumerable.Repeat(-1, nv).ToArray();
        for (var t = 0; t < project.ChannelCount; t++)
        {
            if (project.ReserveEffectVoices)
            {
                var voice = assignment[t];
                if (voice.IsEffectReserved) { notes.Add($"Track {t + 1} sits on a voice reserved for sound effects and is not part of the tune."); continue; }
                if (voice.Slot is { } slot && slot.Index < nv) { trackOf[slot.Index] = t; }
            }
            else if (t < nv) { trackOf[t] = t; }
        }

        var used = project.Order.Distinct().OrderBy(i => i).ToList();
        var ntsc = project.FrameHz == 60;
        var clock = ntsc ? SoundTables.SidClockNtsc : SoundTables.SidClockPal;
        var speed = project.Speed > 0 ? project.Speed : SoundSequencer.TicksPerRow(project, project.Tempo);
        var inc = new StringBuilder();
        var droppedFx = new SortedSet<int>();
        var route = new int[sids];
        SidInstrument? filter = null;
        // Instruments: the SID has no per-voice volume, so a track's balance level scales the sustain; every (instrument, level) pair is one entry.
        var variants = new List<(int Instrument, int Sustain)>();
        int Variant(int instrument, int track)
        {
            var count = Math.Max(1, project.Instruments.Count);
            instrument = Math.Min(instrument, count - 1);
            var ins = instrument < project.Instruments.Count ? project.Instruments[instrument] : new SoundInstrument();
            var sid = ins.Sid ?? SoundInstrumentConversion.SidFromShared(ins);
            var sustain = project.ReserveEffectVoices ? MixBalance.ScaleNibble(sid.Sustain, MixBalance.TrackGain(project, budget, track)) : sid.Sustain;
            var key = (instrument, sustain);
            var at = variants.IndexOf(key);
            if (at < 0) { variants.Add(key); at = variants.Count - 1; }
            return at;
        }

        var patterns = new StringBuilder();
        foreach (var p in used)
        {
            var pattern = project.Patterns[p];
            if (pattern.Rows > 64) { throw new ArgumentException($"Pattern {p} has more than 64 rows."); }
            patterns.AppendLine($"pat{p}:");
            for (var r = 0; r < pattern.Rows; r++)
            {
                var cells = new List<int>();
                for (var v = 0; v < nv; v++)
                {
                    var c = trackOf[v];
                    var n = c >= 0 && c < pattern.Channels.Count ? pattern.Channels[c][r] : new SoundNote();
                    var note = n.Pitch == SoundNote.Empty ? 0xFF : n.Pitch == SoundNote.Off ? 0xFE : Math.Clamp(n.Pitch - 12, 0, 95);
                    if (n.Pitch >= 0 && (n.Pitch < 12 || n.Pitch > 107)) { notes.Add($"Pattern {p} row {r}: note {SoundTables.NoteName(n.Pitch)} is outside the SID range and was clamped."); }
                    var fx = n.Effect;
                    var param = n.Param;
                    if (fx >= 0 && !SidPlayerEffects.Contains(fx)) { droppedFx.Add(fx); fx = -1; param = 0; }
                    if (fx == SoundFx.SetSpeed && param >= 0x20) { notes.Add($"Pattern {p} row {r}: tempo commands are not supported by the SID player (speed only)."); fx = -1; param = 0; }
                    if (fx == SoundFx.SetVolume) { param &= 15; }
                    if (n.Pitch >= 0 && n.Instrument < project.Instruments.Count && project.Instruments[n.Instrument].Sid is { FilterVoice: true } fv) { route[v / 3] |= 1 << (v % 3); filter ??= fv; }
                    cells.AddRange([note, n.Pitch >= 0 ? Variant(n.Instrument, c) : 0, fx < 0 ? 0xFF : fx, param]);
                }

                patterns.AppendLine("        .byte " + string.Join(", ", cells.Select(v => "$" + v.ToString("X2", Inv))));
            }
        }

        if (variants.Count == 0) { variants.Add((0, project.Instruments.Count > 0 ? (project.Instruments[0].Sid ?? SoundInstrumentConversion.SidFromShared(project.Instruments[0])).Sustain : 10)); }
        if (variants.Count > 32) { throw new ArgumentException($"The SID player supports up to 32 instrument entries; the song needs {variants.Count} (instruments times track levels). Use fewer instruments or levels."); }
        inc.AppendLine($"; song.inc - generated by ClassicStudio (Sound tab, C64 SID export, {sids} SID{(sids > 1 ? "s" : string.Empty)})");
        inc.AppendLine($"SONG_SPEED = {speed}");
        inc.AppendLine($"ORDER_LOOP = {Math.Max(0, project.LoopIndex)}");
        if (multi)
        {
            inc.AppendLine($"SIDCOUNT = {sids}");
            inc.AppendLine($"NVOICES = {nv}");
            inc.AppendLine($"ROWBYTES = {4 * nv}");
        }
        else { inc.AppendLine($"ROUTE = {route[0]}"); }
        inc.AppendLine($"FILTER_CUTOFF = {filter?.Cutoff ?? 0}");
        inc.AppendLine($"FILTER_RES = {filter?.Resonance ?? 0}");
        inc.AppendLine($"FILTER_MODE = {(filter?.FilterMode ?? 0) & 7}");
        if (multi)
        {
            var bases = SidLayout.Addresses(sids);
            inc.AppendLine("sidlo:   .byte " + string.Join(", ", bases.Select(a => "$" + (a & 0xFF).ToString("X2", Inv))));
            inc.AppendLine("sidhi:   .byte " + string.Join(", ", bases.Select(a => "$" + (a >> 8).ToString("X2", Inv))));
            inc.AppendLine("routetab: .byte " + string.Join(", ", route));
            var voiceBase = Enumerable.Range(0, nv).Select(v => SidLayout.VoiceBase(sids, v)).ToList();
            inc.AppendLine("voicelo: .byte " + string.Join(", ", voiceBase.Select(a => "$" + (a & 0xFF).ToString("X2", Inv))));
            inc.AppendLine("voicehi: .byte " + string.Join(", ", voiceBase.Select(a => "$" + (a >> 8).ToString("X2", Inv))));
        }

        inc.AppendLine("orderlist:");
        inc.AppendLine("        .byte " + string.Join(", ", project.Order.Select(o => "$" + o.ToString("X2", Inv)).Append("$FF")));
        var maxPat = used.Max() + 1;
        string Entry(int i) => used.Contains(i) ? $"pat{i}" : "0";
        inc.AppendLine("patlo:   .byte " + string.Join(", ", Enumerable.Range(0, maxPat).Select(i => $"<({Entry(i)})")));
        inc.AppendLine("patclo:  .byte " + string.Join(", ", Enumerable.Range(0, maxPat).Select(i => $">({Entry(i)})")));
        inc.AppendLine("patrows: .byte " + string.Join(", ", Enumerable.Range(0, maxPat).Select(i => used.Contains(i) ? project.Patterns[i].Rows : 0)));
        inc.AppendLine("insttab:");
        for (var i = 0; i < variants.Count; i++)
        {
            var (insIndex, sustain) = variants[i];
            inc.AppendLine(InstrumentLine(project, insIndex, sustain, notes));
        }

        AppendFrequencyTables(inc, clock);
        inc.Append(patterns);
        if (droppedFx.Count > 0) { notes.Add("Effects without SID player support were dropped: " + string.Join(", ", droppedFx.Select(SoundFx.Name)) + "."); }
        if (multi) { notes.Add($"{sids} SIDs at " + string.Join(", ", SidLayout.Addresses(sids).Select(a => "$" + a.ToString("X4", Inv))) + ". On the Commodore 64 Ultimate set: " + SidLayout.SplitSetting(sids) + " (verify on hardware); VICE needs -sidextra " + (sids - 1) + " and -sid2address ... -sid8address."); }

        var player = multi ? "c64sidn" : "c64sid";
        var files = new List<SoundExportFile>
        {
            Text(player + ".s", Resource(player + ".s")),
            Text("song.inc", inc.ToString()),
            Text("c64-prg.cfg", SidLinkerConfig(false)),
            Text("c64-sid.cfg", SidLinkerConfig(true)),
            Text("build-sid.cmd", $"@echo off\r\nrem Needs cc65 (ca65/ld65) on PATH.\r\nca65 -o {player}.o {player}.s && ld65 -C c64-prg.cfg -o song.prg {player}.o\r\nca65 -D SIDFILE=1 -o {player}f.o {player}.s && ld65 -C c64-sid.cfg -o song.bin {player}f.o\r\n"),
        };
        if (notes.Count > 0) { files.Add(Text("export-notes.txt", string.Join("\n", notes.Distinct()) + "\n")); }
        return files;
    }

    /// <summary>One <c>insttab</c> entry of the SID players: AD, SR, control of both wave steps, pulse width and its delta.</summary>
    internal static string InstrumentLine(SoundProject project, int insIndex, int sustain, List<string> notes)
    {
        var shared = insIndex < project.Instruments.Count ? project.Instruments[insIndex] : new SoundInstrument();
        var sid = shared.Sid ?? SoundInstrumentConversion.SidFromShared(shared);
        var wave0 = sid.WaveTable.Count > 0 && sid.WaveTable[0].Waveform != 0 ? sid.WaveTable[0].Waveform : sid.Waveform;
        var wave1 = sid.WaveTable.Count > 1 ? sid.WaveTable[1].Waveform : 0;
        if (sid.WaveTable.Count > 2 || sid.WaveTable.Any(s => s.Semitones != 0)) { notes.Add($"Instrument {insIndex}: only the first two wave table steps (waveform only) are played by the SID player."); }
        if (sid.PulseTable.Count > 1) { notes.Add($"Instrument {insIndex}: only the first pulse table step is played."); }
        if (sid.FilterTable.Count > 0) { notes.Add($"Instrument {insIndex}: filter tables are not played (static filter only)."); }
        var ctl = (wave0 << 4) | (sid.Sync ? 2 : 0) | (sid.Ring ? 4 : 0);
        var ctl1 = wave1 == 0 ? 0 : (wave1 << 4) | (sid.Sync ? 2 : 0) | (sid.Ring ? 4 : 0);
        var pwd = sid.PulseTable.Count > 0 ? sid.PulseTable[0].Delta : 0;
        var bytes = new[] { (sid.Attack << 4) | sid.Decay, (sustain << 4) | sid.Release, ctl, ctl1, sid.PulseWidth & 0xFF, sid.PulseWidth >> 8, pwd & 0xFF, 0 };
        return "        .byte " + string.Join(", ", bytes.Select(v => "$" + v.ToString("X2", Inv))) + $" ; {shared.Name}{(sustain != sid.Sustain ? $" (level: sustain {sustain})" : string.Empty)}";
    }

    /// <summary>The SID frequency registers of the 128 player notes (note 0 is MIDI 12).</summary>
    internal static void AppendFrequencyTables(StringBuilder inc, double clock, string suffix = "")
    {
        var lows = new List<int>(); var highs = new List<int>();
        for (var i = 0; i < 128; i++)
        {
            var reg = SoundTables.SidFrequency(SoundSynth.MidiToHz(Math.Min(i + 12, 107)), clock);
            lows.Add(reg & 0xFF); highs.Add(reg >> 8);
        }

        inc.AppendLine($"freqlo{suffix}:  .byte " + string.Join(", ", lows));
        inc.AppendLine($"freqhi{suffix}:  .byte " + string.Join(", ", highs));
    }

    private static string SidLinkerConfig(bool sid) =>
        $"MEMORY {{\n    LOADADDR: start = ${(sid ? "0FFE" : "07FF")}, size = 2, file = %O;\n    MAIN:     start = ${(sid ? "1000" : "0801")}, size = $6000, file = %O;\n    BSS:      start = $C000, size = $0200;\n}}\nSEGMENTS {{\n    LOADADDR: load = LOADADDR, type = ro;\n    CODE:     load = MAIN, type = ro;\n    BSS:      load = BSS, type = bss;\n}}\n";

    /// <summary>Assembles the exported player with ca65/ld65 from a cc65 bin directory; returns .prg and .sid bytes (the .sid is empty for more than two SIDs: PSID files describe at most three).</summary>
    public static (byte[] Prg, byte[] Sid) BuildSid(IReadOnlyList<SoundExportFile> files, string cc65Bin, SoundProject project, string chipId = "sid6581")
    {
        var (prg, bin, sids) = BuildBinaries(files, cc65Bin, project);
        return (prg, sids > 3 ? [] : MakePsid(bin, project.Name, "ClassicStudio", project.FrameHz == 60, chipId == "sid8580", sids));
    }

    /// <summary>The .prg and the raw player image (two bytes of load address, code at $1000, init at $1000, play at $1003) and the number of SIDs it drives.</summary>
    public static (byte[] Prg, byte[] Image, int Sids) BuildBinaries(IReadOnlyList<SoundExportFile> files, string cc65Bin, SoundProject project)
    {
        var dir = Path.Combine(Path.GetTempPath(), "cms-sid-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            foreach (var f in files) { File.WriteAllBytes(Path.Combine(dir, f.FileName), f.Data); }
            var player = files.Any(f => f.FileName == "c64sidn.s") ? "c64sidn" : "c64sid";
            Run(cc65Bin, "ca65", dir, "-o", player + ".o", player + ".s");
            Run(cc65Bin, "ld65", dir, "-C", "c64-prg.cfg", "-o", "song.prg", player + ".o");
            Run(cc65Bin, "ca65", dir, "-D", "SIDFILE=1", "-o", player + "f.o", player + ".s");
            Run(cc65Bin, "ld65", dir, "-C", "c64-sid.cfg", "-o", "song.bin", player + "f.o");
            var sids = player == "c64sidn" ? SidLayout.Normalize(Math.Max(project.SidCount, (project.ChannelCount + 2) / 3)) : 1;
            return (File.ReadAllBytes(Path.Combine(dir, "song.prg")), File.ReadAllBytes(Path.Combine(dir, "song.bin")), sids);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }

    private static void Run(string bin, string tool, string dir, params string[] args)
    {
        var start = new ProcessStartInfo(Path.Combine(bin, tool + (OperatingSystem.IsWindows() ? ".exe" : "")), args) { WorkingDirectory = dir, RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false };
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Cannot start " + tool);
        var err = process.StandardError.ReadToEnd() + process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0) { throw new InvalidOperationException($"{tool} failed: {err}"); }
    }

    /// <summary>PSID v2 file: header per the public PSID specification, load address taken from the first two data bytes, init at $1000, play at $1003.</summary>
    public static byte[] MakePsid(byte[] dataWithLoadAddress, string title, string author, bool ntsc, bool model8580, int sids = 1)
    {
        var header = new byte[0x7C];
        "PSID"u8.CopyTo(header);
        void Be16(int at, int v) { header[at] = (byte)(v >> 8); header[at + 1] = (byte)v; }
        Be16(4, sids > 1 ? 3 : 2); Be16(6, 0x7C); Be16(8, 0); Be16(0x0A, 0x1000); Be16(0x0C, 0x1003); Be16(0x0E, 1); Be16(0x10, 1);
        void Str(int at, string s) { var b = Encoding.Latin1.GetBytes(s.Length > 31 ? s[..31] : s); b.CopyTo(header, at); }
        Str(0x16, title); Str(0x36, author); Str(0x56, "2026");
        var flags = (ntsc ? 2 : 1) << 2 | (model8580 ? 2 : 1) << 4;
        if (sids > 1) { flags |= (model8580 ? 2 : 1) << 6; header[0x7A] = 0x42; } // second SID at $D420 (PSID v3: address byte $42)
        Be16(0x76, flags);
        return [.. header, .. dataWithLoadAddress];
    }

    // ------------------------------------------------------------------ OPL stream (IMF) and DOS player

    /// <summary>Tracks of a song that reserves effect voices which sit on effect-reserved voices of the chip (the tune exports leave them out).</summary>
    public static HashSet<int> ReservedTracks(SoundProject project, string chipId)
    {
        if (!project.ReserveEffectVoices) { return []; }
        var assignment = VoiceAssignment.Resolve(project, VoiceBudgets.For(chipId, project.SidCount));
        return [.. assignment.Where(t => t.IsEffectReserved).Select(t => t.Track)];
    }

    public static IReadOnlyList<SoundExportFile> ExportOplStream(SoundProject project, string chipId = "opl2")
    {
        var notes = new List<string>();
        var channels = Math.Min(project.ChannelCount, chipId == "opl3" ? 9 : 9);
        if (project.ChannelCount > channels) { notes.Add($"Channels {channels + 1}.. are not exported (the stream uses the 9 two-operator voices of the first OPL chip)."); }
        var reserved = ReservedTracks(project, chipId);
        if (reserved.Any(c => c < channels)) { notes.Add("Tracks " + string.Join(", ", reserved.Where(c => c < channels).Select(c => c + 1)) + " sit on voices reserved for sound effects and are not part of the tune."); }
        var frames = SoundSequencer.Run(project);
        var records = new List<(int Reg, int Val, int Delay)>();
        var delayPerTick = Math.Max(1, (int)Math.Round(700.0 / project.FrameHz));
        records.Add((0x01, 0x20, 0));
        if (chipId == "opl3") { records.Add((0x105, 0x01, 0)); }
        int[] slot = [0, 1, 2, 8, 9, 10, 16, 17, 18];
        var lastFreq = new int[channels]; var on = new bool[channels];
        foreach (var frame in frames)
        {
            for (var c = 0; c < channels; c++)
            {
                if (reserved.Contains(c)) { continue; }
                var ch = frame.Channels[c];
                var ins = SoundChipRenderer.Instrument(project, ch.Instrument);
                var opl = ins.Opl ?? SoundInstrumentConversion.OplFromShared(ins);
                if (opl.FourOp) { notes.Add($"Instrument '{ins.Name}': 4-operator voices are exported as their first two operators."); }
                var (fnum, block) = SoundTables.OplFrequency(SoundSynth.MidiToHz(ch.Note));
                var freq = (block << 10) | fnum;
                if (ch.Trigger || ch.Gate && !on[c])
                {
                    if (on[c]) { records.Add((0xB0 + c, (block << 2) | (fnum >> 8), 0)); }
                    foreach (var (reg, val) in OplVoiceRegisters(opl, c, slot[c], ch.Volume, chipId == "opl3")) { records.Add((reg, val, 0)); }
                    records.Add((0xA0 + c, fnum & 0xFF, 0));
                    records.Add((0xB0 + c, 0x20 | (block << 2) | (fnum >> 8), 0));
                    on[c] = true; lastFreq[c] = freq;
                }
                else if (ch.Gate && on[c] && freq != lastFreq[c])
                {
                    records.Add((0xA0 + c, fnum & 0xFF, 0));
                    records.Add((0xB0 + c, 0x20 | (block << 2) | (fnum >> 8), 0));
                    lastFreq[c] = freq;
                }
                else if (!ch.Gate && on[c])
                {
                    records.Add((0xB0 + c, ((lastFreq[c] >> 10) & 7) << 2 | ((lastFreq[c] >> 8) & 3), 0));
                    on[c] = false;
                }
            }

            var last = records[^1];
            records[^1] = (last.Reg, last.Val, last.Delay + delayPerTick);
        }

        var data = new List<byte>();
        foreach (var (reg, val, delay) in records)
        {
            // registers above 0xFF (OPL3 second bank) are written as the bank-2 address pair by the stream player and are omitted for plain IMF
            if (reg > 0xFF) { continue; }
            data.AddRange([(byte)reg, (byte)val, (byte)delay, (byte)(delay >> 8)]);
        }

        var imf = new List<byte> { (byte)data.Count, (byte)(data.Count >> 8) };
        imf.AddRange(data);
        var header = new StringBuilder();
        header.AppendLine("/* song.h - OPL register stream (IMF records: reg, value, delay lo, delay hi; 700 Hz ticks). Generated by ClassicStudio. */");
        header.AppendLine($"#define CM_SONG_RECORDS {data.Count / 4}UL");
        header.AppendLine("static const unsigned char cm_song[] = {");
        for (var i = 0; i < data.Count; i += 16)
        {
            header.AppendLine("    " + string.Join(", ", data.Skip(i).Take(16).Select(b => "0x" + b.ToString("X2", Inv))) + ",");
        }

        header.AppendLine("};");
        if (data.Count > 60000) { notes.Add("The register stream is larger than 60000 bytes: use a compact/streamed player (the C player keeps it in one array)."); }
        var files = new List<SoundExportFile>
        {
            new("song.imf", [.. imf]),
            Text("song.h", header.ToString()),
            Text("dosopl.c", Resource("dosopl.c")),
        };
        if (notes.Count > 0) { files.Add(Text("export-notes.txt", string.Join("\n", notes.Distinct()) + "\n")); }
        return files;
    }

    /// <summary>Operator and channel registers for one 2-op voice ($20/$40/$60/$80/$E0 per slot, $C0 per channel).</summary>
    public static IEnumerable<(int Reg, int Val)> OplVoiceRegisters(OplInstrument ins, int channel, int slotOffset, double volume, bool opl3)
    {
        for (var k = 0; k < 2; k++)
        {
            var o = ins.Operators[k];
            var off = slotOffset + 3 * k;
            var tl = o.Tl;
            if (k == 1 || ins.Connection == 1) { tl = Math.Min(63, tl + (int)Math.Round((15 - volume) * 2)); }
            yield return (0x20 + off, (o.Am ? 0x80 : 0) | (o.Vib ? 0x40 : 0) | (o.Eg ? 0x20 : 0) | (o.Ksr ? 0x10 : 0) | (o.Mult & 15));
            yield return (0x40 + off, (o.Ksl << 6) | (tl & 63));
            yield return (0x60 + off, (o.Ar << 4) | o.Dr);
            yield return (0x80 + off, (o.Sl << 4) | o.Rr);
            yield return (0xE0 + off, o.Wave & (opl3 ? 7 : 3));
        }

        yield return (0xC0 + channel, ((ins.Feedback & 7) << 1) | (ins.Connection & 1) | (opl3 ? 0x30 : 0));
    }

    // ------------------------------------------------------------------ ProTracker module with real patterns/effects

    /// <summary>
    /// Puts an F command on the first row of a module pattern unless one of its kind is there: on a free effect column, or
    /// else in place of a note's volume command (the note then has its sample's volume).
    /// </summary>
    private static void SetOnFirstRow(byte[] cells, int pattern, int value, bool tempo, HashSet<int> reserved)
    {
        var row = pattern * 64 * 16;
        var target = -1;
        for (var c = 0; c < 4; c++)
        {
            var at = row + c * 4;
            var fx = cells[at + 2] & 15;
            if (reserved.Contains(c)) { continue; }
            if (fx == 0xF && (cells[at + 3] >= 0x20) == tempo) { return; }
            if (target < 0 && fx == 0 && cells[at + 3] == 0) { target = at; }
        }

        // A note's volume is only given up for a command that changes something: speed 6 is ProTracker's own.
        for (var c = 3; target < 0 && (tempo || value != 6) && c >= 0; c--)
        {
            if (!reserved.Contains(c) && (cells[row + c * 4 + 2] & 15) == 0xC) { target = row + c * 4; }
        }

        if (target < 0) { return; }
        cells[target + 2] = (byte)((cells[target + 2] & 0xF0) | 0xF);
        cells[target + 3] = (byte)value;
    }

    public static bool NeedsTrackerMod(SoundProject project) =>
        project.Instruments.Any(i => i.Paula is not null) || project.Patterns.Any(p => p.Channels.Any(ch => ch.Any(n => n.Effect >= 0))) || project.Order.Count > 1;

    public static byte[] BuildTrackerMod(SoundProject project)
    {
        const int channels = 4;
        var reserved = ReservedTracks(project, "paula");
        if (project.Order.Count is 0 or > 128) { throw new ArgumentException("MOD order list must have 1..128 entries."); }
        var sampleCount = Math.Min(31, Math.Max(1, project.Instruments.Count));
        var patternIds = project.Order.Distinct().OrderBy(i => i).ToList();
        var map = patternIds.Select((id, index) => (id, index)).ToDictionary(x => x.id, x => x.index);
        var samples = new List<(string Name, byte[] Data, PaulaInstrument Ins)>();
        for (var s = 0; s < sampleCount; s++)
        {
            var shared = s < project.Instruments.Count ? project.Instruments[s] : new SoundInstrument();
            var paula = shared.Paula ?? PaulaInstrument.FromWaveform(shared);
            var data = paula.Sample.Length % 2 == 0 ? paula.Sample : [.. paula.Sample, (byte)0];
            samples.Add((shared.Name, data, paula));
        }

        var cells = new byte[patternIds.Count * 64 * channels * 4];
        var speed = project.Speed > 0 ? project.Speed : SoundSequencer.TicksPerRow(project, project.Tempo);
        foreach (var id in patternIds)
        {
            var pattern = project.Patterns[id];
            if (pattern.Rows > 64) { throw new ArgumentException($"Pattern {id} has more than 64 rows."); }
            for (var r = 0; r < 64; r++)
            {
                for (var c = 0; c < channels; c++)
                {
                    var n = r < pattern.Rows && c < pattern.Channels.Count && !reserved.Contains(c) ? pattern.Channels[c][r] : new SoundNote();
                    int period = 0, sample = 0, fx = 0, param = 0;
                    if (n.Pitch >= 0)
                    {
                        var p = samples[Math.Min(n.Instrument, sampleCount - 1)].Ins;
                        period = PaulaSynth.PeriodFor(n.Pitch, p.BaseNote, 0);
                        sample = Math.Min(n.Instrument, sampleCount - 1) + 1;
                        fx = 0xC; param = n.Volume * 64 / 15;
                    }
                    else if (n.Pitch == SoundNote.Off) { fx = 0xC; param = 0; }

                    if (n.Effect >= 0)
                    {
                        (fx, param) = n.Effect switch
                        {
                            SoundFx.Retrigger => (0xE, 0x90 | (n.Param & 15)),
                            SoundFx.NoteCut => (0xE, 0xC0 | (n.Param & 15)),
                            // The song holds the row number; a module stores it as two decimal digits.
                            SoundFx.PatternBreak => (0xD, ((Math.Min(n.Param, 63) / 10) << 4) | (Math.Min(n.Param, 63) % 10)),
                            SoundFx.PulseSlide or SoundFx.FilterSweep or SoundFx.SetFilterCutoff or SoundFx.SetPulse => (fx, param),
                            <= 0x0F => (n.Effect, n.Param),
                            _ => (fx, param),
                        };
                    }

                    if (r == pattern.Rows - 1 && pattern.Rows < 64 && c == channels - 1 && fx == 0 && param == 0) { fx = 0xD; param = 0; }
                    var offset = ((map[id] * 64 + r) * channels + c) * 4;
                    cells[offset] = (byte)((sample & 0xF0) | (period >> 8));
                    cells[offset + 1] = (byte)(period & 0xFF);
                    cells[offset + 2] = (byte)(((sample & 0x0F) << 4) | fx);
                    cells[offset + 3] = (byte)param;
                }
            }
        }

        // The starting speed (and, for a song timed at 60 Hz, the tempo of 60 ticks a second) on the first row played.
        // The voices kept for effects stay empty.
        if (map.Count > 0)
        {
            SetOnFirstRow(cells, map[project.Order[0]], speed, tempo: false, reserved);
            if (project.FrameHz == 60) { SetOnFirstRow(cells, map[project.Order[0]], 150, tempo: true, reserved); }
        }

        using var stream = new MemoryStream();
        var title = Encoding.ASCII.GetBytes(project.Name.Length > 20 ? project.Name[..20] : project.Name);
        stream.Write(title); stream.Write(new byte[20 - title.Length]);
        for (var s = 0; s < 31; s++)
        {
            var header = new byte[30];
            if (s < sampleCount)
            {
                var (nm, data, ins) = samples[s];
                var name = Encoding.ASCII.GetBytes(nm.Length > 22 ? nm[..22] : nm);
                Array.Copy(name, header, name.Length);
                var words = data.Length / 2;
                header[22] = (byte)(words >> 8); header[23] = (byte)words;
                header[24] = (byte)(ins.Finetune & 15);
                header[25] = (byte)Math.Clamp(ins.Volume, 0, 64);
                var loopStart = ins.Looped ? ins.LoopStart / 2 : 0;
                var loopLen = ins.Looped ? Math.Max(2, ins.LoopLength / 2) : 1;
                header[26] = (byte)(loopStart >> 8); header[27] = (byte)loopStart;
                header[28] = (byte)(loopLen >> 8); header[29] = (byte)loopLen;
            }

            stream.Write(header);
        }

        stream.WriteByte((byte)project.Order.Count);
        stream.WriteByte(127);
        for (var i = 0; i < 128; i++) { stream.WriteByte((byte)(i < project.Order.Count ? map[project.Order[i]] : 0)); }
        stream.Write("M.K."u8);
        stream.Write(cells);
        foreach (var (_, data, _) in samples) { stream.Write(data); }
        return stream.ToArray();
    }
}
