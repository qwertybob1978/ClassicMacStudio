using System.Diagnostics;
using ClassicMacIde.Core.Sound;
using Xunit;

namespace ClassicMacIde.Core.Tests.Sound;

/// <summary>The N-SID tracker player: register writes of 1, 2, 4 and 8 SIDs, assembled with ca65/ld65 and run in VICE (skipped when a tool is missing).</summary>
public sealed class MultiSidPlayerTests
{
    private static string? ToolRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, ".local-tools", "cc65", "bin", "ca65.exe"))) { dir = dir.Parent; }
        return dir?.FullName;
    }

    /// <summary>A song with one distinct note on every voice at row 0 and a different one at row 8, so every SID register block is written.</summary>
    internal static SoundProject Song(int sids)
    {
        var channels = 3 * sids;
        var p = new SoundProject { Name = "multi", ChannelCount = channels, SidCount = sids, Speed = 6, ChipId = "sid6581", LoopIndex = 0 };
        p.Instruments.Add(new SoundInstrument { Name = "Lead", Sid = new SidInstrument { Waveform = 4, Attack = 0, Decay = 6, Sustain = 12, Release = 6, PulseWidth = 1024 } });
        var pat = SoundPattern.Create("a", 16, channels);
        for (var c = 0; c < channels; c++)
        {
            pat.Channels[c][0] = new SoundNote { Pitch = 36 + c, Instrument = 0 };
            pat.Channels[c][8] = new SoundNote { Pitch = 48 + c, Instrument = 0 };
        }

        p.Patterns.Add(pat);
        p.Order.Add(0);
        return p;
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    public void MultiSidExportUsesTheAddressMapAndTheNSidPlayer(int sids)
    {
        var files = SoundExporters.Export(Song(sids), SoundExportFormat.SidPlayer);
        Assert.Contains(files, f => f.FileName == "c64sidn.s");
        Assert.DoesNotContain(files, f => f.FileName == "c64sid.s");
        var inc = System.Text.Encoding.UTF8.GetString(files.First(f => f.FileName == "song.inc").Data);
        Assert.Contains($"SIDCOUNT = {sids}", inc);
        Assert.Contains($"NVOICES = {3 * sids}", inc);
        Assert.Contains($"ROWBYTES = {12 * sids}", inc);
        var voices = Enumerable.Range(0, 3 * sids).Select(v => SidLayout.VoiceBase(sids, v)).ToList();
        Assert.Equal(voices.Count, voices.Distinct().Count());
        Assert.Contains("voicelo: .byte " + string.Join(", ", voices.Select(a => "$" + (a & 0xFF).ToString("X2"))), inc);
        Assert.Contains("voicehi: .byte " + string.Join(", ", voices.Select(a => "$" + (a >> 8).ToString("X2"))), inc);
        Assert.Contains("verify on hardware", System.Text.Encoding.UTF8.GetString(files.First(f => f.FileName == "export-notes.txt").Data));
    }

    [Fact]
    public void TwoSidsGiveAVersion3PsidWithTheSecondSidAddress()
    {
        var root = ToolRoot();
        if (root is null) { return; }
        var project = Song(2);
        var (prg, sid) = SoundTrackerExporters.BuildSid(SoundExporters.Export(project, SoundExportFormat.SidPlayer), Path.Combine(root, ".local-tools", "cc65", "bin"), project);
        Assert.Equal(0x0801, prg[0] | prg[1] << 8);
        Assert.Equal("PSID", System.Text.Encoding.ASCII.GetString(sid, 0, 4));
        Assert.Equal(3, sid[5]);
        Assert.Equal(0x42, sid[0x7A]); // second SID at $D420
        var eight = Song(8);
        Assert.Empty(SoundTrackerExporters.BuildSid(SoundExporters.Export(eight, SoundExportFormat.SidPlayer), Path.Combine(root, ".local-tools", "cc65", "bin"), eight).Sid); // a PSID names at most three SIDs
    }

    [Fact]
    public void OneSidKeepsTheOriginalSmallPlayerAndItsSize()
    {
        var files = SoundExporters.Export(SoundPlayerTests.SidSong(), SoundExportFormat.SidPlayer);
        Assert.Contains(files, f => f.FileName == "c64sid.s");
        Assert.DoesNotContain(files, f => f.FileName == "c64sidn.s");
        var root = ToolRoot();
        if (root is null) { return; }
        var (prg, _) = SoundTrackerExporters.BuildSid(files, Path.Combine(root, ".local-tools", "cc65", "bin"), SoundPlayerTests.SidSong());
        Assert.InRange(prg.Length, 100, 1560); // the three-voice player stays as small as before (1542 bytes for this song)
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    public void TheSixFiveOhTwoTraceWritesEveryVoiceAtItsSidAddress(int sids)
    {
        var root = ToolRoot();
        if (root is null) { return; }
        var project = Song(sids);
        var files = SoundExporters.Export(project, SoundExportFormat.SidPlayer);
        var (_, image, count) = SoundTrackerExporters.BuildBinaries(files, Path.Combine(root, ".local-tools", "cc65", "bin"), project);
        Assert.Equal(sids, count);
        Assert.Equal(0x00, image[0]); Assert.Equal(0x10, image[1]);
        var cpu = new Mos6502();
        cpu.Load(image[2..], 0x1000);
        cpu.Call(0x1000); // init
        var initWrites = cpu.SidWrites.ToList();
        var bases = SidLayout.Addresses(sids);
        // every SID gets its master volume ($D418 + base) at init and nothing else outside the layout is written
        foreach (var b in bases) { Assert.Contains(initWrites, w => w.Address == b + 0x18 && (w.Value & 15) == 15); }
        Assert.All(cpu.SidWrites, w => Assert.Contains(bases, b => w.Address >= b && w.Address <= b + 0x18));
        cpu.SidWrites.Clear();
        for (var tick = 0; tick < 6 * 9; tick++) { cpu.Call(0x1003); } // rows 0..8 at speed 6
        for (var v = 0; v < 3 * sids; v++)
        {
            var at = SidLayout.VoiceBase(sids, v);
            ushort Freq(int midi) => (ushort)SoundTables.SidFrequency(SoundSynth.MidiToHz(midi));
            var freq = cpu.SidWrites.Where(w => w.Address is var a && (a == at || a == at + 1)).ToList();
            var lows = cpu.SidWrites.Where(w => w.Address == at).Select(w => (int)w.Value).ToList();
            var highs = cpu.SidWrites.Where(w => w.Address == at + 1).Select(w => (int)w.Value).ToList();
            Assert.Contains(lows.Zip(highs).Select(p => p.First | p.Second << 8), f => f == Freq(36 + v)); // row 0 note
            Assert.Contains(lows.Zip(highs).Select(p => p.First | p.Second << 8), f => f == Freq(48 + v)); // row 8 note
            Assert.Contains(cpu.SidWrites, w => w.Address == at + 4 && w.Value == 0x41);   // pulse, gate on
            Assert.Contains(cpu.SidWrites, w => w.Address == at + 5 && w.Value == 0x06);   // attack 0, decay 6
            Assert.Contains(cpu.SidWrites, w => w.Address == at + 6 && w.Value == 0xC6);   // sustain 12, release 6
        }

        Assert.All(cpu.SidWrites, w => Assert.Contains(bases, b => w.Address >= b && w.Address <= b + 0x18));
    }

    [Fact]
    public void TracksOnEffectReservedVoicesAreLeftSilentInTheTune()
    {
        var root = ToolRoot();
        if (root is null) { return; }
        var project = Song(4);
        project.ReserveEffectVoices = true; // 4 SIDs: voices 9..11 (SID 4) are for effects
        var files = SoundExporters.Export(project, SoundExportFormat.SidPlayer);
        Assert.Contains("reserved for sound effects", System.Text.Encoding.UTF8.GetString(files.First(f => f.FileName == "export-notes.txt").Data));
        var (_, image, _) = SoundTrackerExporters.BuildBinaries(files, Path.Combine(root, ".local-tools", "cc65", "bin"), project);
        var cpu = new Mos6502();
        cpu.Load(image[2..], 0x1000);
        cpu.Call(0x1000);
        cpu.SidWrites.Clear();
        for (var tick = 0; tick < 12; tick++) { cpu.Call(0x1003); }
        var reserved = SidLayout.Addresses(4)[3];
        Assert.DoesNotContain(cpu.SidWrites, w => w.Address >= reserved && w.Address < reserved + 0x15 && (w.Address - reserved) % 7 == 4 && (w.Value & 1) != 0);
        Assert.Contains(cpu.SidWrites, w => w.Address == SidLayout.Addresses(4)[0] + 4 && w.Value == 0x41);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    public void VicePlaysEverySidAtItsAddress(int sids)
    {
        var root = ToolRoot();
        var vice = root is null ? null : Directory.GetDirectories(Path.Combine(root, ".local-tools", "vice")).Select(d => Path.Combine(d, "x64sc.exe")).FirstOrDefault(File.Exists);
        if (root is null || vice is null) { return; }
        var project = Song(sids);
        var files = SoundExporters.Export(project, SoundExportFormat.SidPlayer);
        var (prg, _) = SoundTrackerExporters.BuildSid(files, Path.Combine(root, ".local-tools", "cc65", "bin"), project);
        var dir = Directory.CreateTempSubdirectory("cms-multisid").FullName;
        try
        {
            var prgPath = Path.Combine(dir, "song.prg");
            var dump = Path.Combine(dir, "sid.dump");
            File.WriteAllBytes(prgPath, prg);
            var arguments = new List<string> { "-default", "-warp", "-limitcycles", "30000000", "-sounddev", "dump", "-soundarg", dump, "-sidengine", "1", "-sidextra", (sids - 1).ToString() };
            var addresses = SidLayout.Addresses(sids);
            for (var i = 1; i < sids; i++) { arguments.Add($"-sid{i + 1}address"); arguments.Add("0x" + addresses[i].ToString("x4")); }
            arguments.Add("-autostart"); arguments.Add(prgPath);
            var info = new ProcessStartInfo(vice) { WorkingDirectory = dir, UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
            foreach (var a in arguments) { info.ArgumentList.Add(a); }
            using var process = Process.Start(info)!;
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            Assert.True(process.WaitForExit(120_000), "VICE did not stop");
            File.WriteAllText(Path.Combine(Path.GetTempPath(), $"multisid-{sids}.log"), output.Result + error.Result);
            Assert.True(File.Exists(dump), "VICE wrote no sound dump: " + output.Result + error.Result);
            // VICE merges the chips of the dump device; the traffic scales with the voice count: every voice writes its note registers on row 0 and row 8.
            var registers = File.ReadAllLines(dump).Select(l => l.Split(' ')).Where(f => f.Length == 3).Select(f => int.Parse(f[1])).ToList();
            Assert.True(registers.Count(r => r == 0) >= 3 * sids * 2, $"VICE saw {registers.Count(r => r == 0)} frequency writes for {sids} SIDs.");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}
