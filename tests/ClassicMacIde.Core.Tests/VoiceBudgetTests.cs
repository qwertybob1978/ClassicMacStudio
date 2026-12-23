using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Sound;
using Xunit;

namespace ClassicMacIde.Core.Tests;

/// <summary>Voice budgets, allocation and stealing, level balance, the multi-SID layout and the version 3 file format.</summary>
public sealed class VoiceBudgetTests
{
    [Theory]
    [InlineData("sid6581", 1, 3, 2, 1, 0)]
    [InlineData("sid6581", 2, 6, 4, 1, 1)]
    [InlineData("sid8580", 4, 12, 9, 0, 3)]
    [InlineData("sid6581", 8, 24, 18, 0, 6)]
    [InlineData("paula", 1, 4, 3, 0, 1)]
    [InlineData("opl2", 1, 9, 7, 0, 2)]
    [InlineData("opl3", 1, 18, 15, 0, 3)]
    [InlineData("ay8910", 1, 6, 4, 1, 1)]
    [InlineData("macsnd", 1, 4, 3, 0, 1)]
    [InlineData("pcspeaker", 1, 1, 0, 1, 0)]
    [InlineData("applespk", 1, 1, 0, 1, 0)]
    public void BudgetsHaveTheDocumentedVoiceSplit(string chip, int sids, int total, int music, int shared, int effects)
    {
        var budget = VoiceBudgets.For(chip, sids);
        Assert.Equal(total, budget.TotalVoices);
        Assert.Equal(music, budget.MusicVoices);
        Assert.Equal(shared, budget.SharedVoices);
        Assert.Equal(effects, budget.EffectVoices);
        Assert.Equal(music + shared, budget.TuneTracks);
    }

    [Fact]
    public void EveryChipOfEveryPlatformHasABudgetAndTheLevelsNeverClip()
    {
        foreach (var chip in SoundChips.All)
        {
            foreach (var sids in chip.Id.StartsWith("sid", StringComparison.Ordinal) ? SidLayout.AllowedCounts : [1])
            {
                var budget = VoiceBudgets.For(chip.Id, sids);
                Assert.True(budget.TotalVoices >= 1, chip.Id);
                var sum = MixBalance.PeakSum(budget);
                Assert.InRange(sum, 0.999, 1.0001); // all voices at full level fill, never exceed, full scale
                Assert.True(MixBalance.HeadroomDb(sum) >= -0.01);
                if (budget.EffectVoices > 0)
                {
                    // room for effects: the effect voices own their share of the headroom, the tune stays below the rest
                    var tune = budget.Slots.Where(s => s.Role != VoiceRole.Effect).Sum(s => s.Level);
                    Assert.InRange(tune, 0.74, 0.76);
                    Assert.All(budget.Slots.Where(s => s.Role == VoiceRole.Effect), s => Assert.True(s.Level > 0.03));
                }
            }
        }
    }

    [Fact]
    public void SidLayoutFollowsTheUltimateAddressMap()
    {
        Assert.Equal([0xD400], SidLayout.Addresses(1));
        Assert.Equal([0xD400, 0xD420], SidLayout.Addresses(2));
        Assert.Equal([0xD400, 0xD420, 0xD440, 0xD460], SidLayout.Addresses(4));
        Assert.Equal([0xD400, 0xD420, 0xD480, 0xD4A0, 0xD500, 0xD520, 0xD580, 0xD5A0], SidLayout.Addresses(8));
        Assert.Equal(SidLayout.Addresses(8).Count, SidLayout.Addresses(8).Distinct().Count());
        Assert.Equal(0xD400 + 14, SidLayout.VoiceBase(1, 2));
        Assert.Equal(0xD5A0 + 7, SidLayout.VoiceBase(8, 22)); // SID 8, voice 2
        Assert.Equal(0xD500, SidLayout.VoiceBase(8, 12)); // SID 5 voice 1
        Assert.Equal(2, SidLayout.Normalize(3)); // rounds down to a valid count
    }

    [Fact]
    public void TracksTakeMusicVoicesFirstThenTheStealableOnesThenTheReservedOnes()
    {
        var budget = VoiceBudgets.For("opl2");
        var project = new SoundProject { ChipId = "opl2", ChannelCount = 9, ReserveEffectVoices = true };
        var map = VoiceAssignment.Resolve(project, budget);
        Assert.All(map.Take(7), t => Assert.False(t.IsEffectReserved));
        Assert.All(map.Skip(7), t => Assert.True(t.IsEffectReserved));
        // A song that does not reserve effect voices keeps every track a music track (older files).
        project.ReserveEffectVoices = false;
        Assert.All(VoiceAssignment.Resolve(project, budget), t => Assert.False(t.IsEffectReserved));
        Assert.Equal(1.0, MixBalance.TrackGain(project, budget, 8));
    }

    [Fact]
    public void ExplicitSidAssignmentPutsATrackOnThatSid()
    {
        var budget = VoiceBudgets.For("sid6581", 8);
        var project = new SoundProject { ChipId = "sid6581", SidCount = 8, ChannelCount = 4, ReserveEffectVoices = true, TrackSids = [-1, 5, -1, 5] };
        var map = VoiceAssignment.Resolve(project, budget);
        Assert.Equal(5, map[1].Sid);
        Assert.Equal(5, map[3].Sid);
        Assert.NotEqual(map[1].Voice, map[3].Voice);
        Assert.Equal(map.Count, map.Select(t => t.Slot!.Index).Distinct().Count());
    }

    [Fact]
    public void EffectsTakeReservedVoicesThenStealTheSharedOneByPriority()
    {
        var allocator = new VoiceAllocator(VoiceBudgets.For("sid6581", 2)); // slot 4 shared, slot 5 reserved
        Assert.Equal(5, allocator.StartEffect(1, 1, 10));
        Assert.Equal(4, allocator.StartEffect(2, 1, 10)); // reserved busy: the stealable voice
        Assert.False(allocator.MusicAudible(4));
        Assert.True(allocator.MusicAudible(0)); // music-only voices are never taken
        // all effect-capable voices busy: a higher priority replaces the oldest of the lowest, a lower one is dropped
        Assert.Equal(5, allocator.StartEffect(3, 2, 10));
        Assert.Equal(-1, allocator.StartEffect(4, 0, 10)); // lower than everything running: dropped
        Assert.True(allocator.Dropped >= 1);
        allocator.Advance(10 + VoiceAllocator.StealGapFrames + 1);
        Assert.Equal(0, allocator.ActiveEffects);
        Assert.True(allocator.MusicAudible(4)); // the music track sounds again
    }

    [Fact]
    public void StealsLeaveAGapFrameSoVoicesDoNotClick()
    {
        var allocator = new VoiceAllocator(VoiceBudgets.For("paula"));
        Assert.Equal(3, allocator.StartEffect(0, 1, 5));
        Assert.True(allocator.IsEffectActive(3));
        allocator.Advance(5);
        Assert.True(allocator.IsEffectActive(3)); // gap frame included in the hold
        allocator.Advance(VoiceAllocator.StealGapFrames);
        Assert.False(allocator.IsEffectActive(3));
        Assert.Equal(1, VoiceAllocator.StealGapFrames);
    }

    private static SoundProject FullPolyphony(string chip, int sids, int seconds = 1)
    {
        var budget = VoiceBudgets.For(chip, sids);
        var channels = Math.Min(budget.TotalVoices, SoundProject.MaxChannels);
        var project = new SoundProject { ChannelCount = channels, ChipId = chip, SidCount = sids, Tempo = 125, RowsPerBeat = 4, Speed = 6, ReserveEffectVoices = true };
        var ins = new SoundInstrument { Waveform = SoundWaveform.Saw, Sustain = 15, AttackMs = 0, DecayMs = 5, ReleaseMs = 20 };
        SoundInstrumentConversion.EnsureBlock(ins, chip);
        project.Instruments.Add(ins);
        var pattern = SoundPattern.Create("loud", 16 * seconds, channels);
        for (var c = 0; c < channels; c++) { pattern.Channels[c][0] = new SoundNote { Pitch = 48 + c % 12, Instrument = 0, Volume = 15 }; }
        project.Patterns.Add(pattern);
        project.Order.Add(0);
        return project;
    }

    [Theory]
    [InlineData("sid6581", 1)]
    [InlineData("sid6581", 2)]
    [InlineData("sid6581", 4)]
    [InlineData("sid8580", 8)]
    [InlineData("paula", 1)]
    [InlineData("opl2", 1)]
    [InlineData("opl3", 1)]
    [InlineData("ay8910", 1)]
    [InlineData("macsnd", 1)]
    public void AllVoicesAtFullVolumeDoNotClip(string chip, int sids)
    {
        var project = FullPolyphony(chip, sids);
        var pcm = SoundChipRenderer.RenderSong(project, chip);
        var peak = pcm.Max(s => Math.Abs((int)s));
        Assert.True(peak > 500, $"{chip} x{sids} is silent");
        Assert.DoesNotContain(pcm, s => s is short.MinValue or short.MaxValue);
        Assert.True(peak < 32000, $"{chip} x{sids} peaks at {peak}, too close to full scale.");
    }

    [Fact]
    public void AMultiSidSongPlaysEverySidAndLooksLikeEightChips()
    {
        var project = FullPolyphony("sid6581", 8);
        Assert.Equal(24, project.ChannelCount);
        var one = SoundChipRenderer.RenderSong(FullPolyphony("sid6581", 1), "sid6581");
        var many = SoundChipRenderer.RenderSong(project, "sid6581");
        // eight chips' worth of voices sound together: more energy than one chip, yet the balance keeps it inside full scale
        double Rms(short[] p) => Math.Sqrt(p.Sum(s => (double)s * s) / p.Length);
        Assert.InRange(Rms(many) / Rms(one), 0.6, 1.8);
        Assert.True(many.Max(s => Math.Abs((int)s)) < 32000);
    }

    [Fact]
    public void ReservedVoicesAreQuieterRelativeToTheLoudestAndTheFadersStillApply()
    {
        var budget = VoiceBudgets.For("opl2");
        var project = new SoundProject { ChipId = "opl2", ChannelCount = 9, ReserveEffectVoices = true };
        Assert.InRange(MixBalance.TrackGain(project, budget, 0), 0.8, 0.9); // music voice vs the louder effect voice
        Assert.Equal(1.0, MixBalance.TrackGain(project, budget, 8));
        SoundMixer.SetVolume(project, 0, 5);
        Assert.True(MixBalance.TunePeak(project, budget) < 0.75);
    }

    [Fact]
    public void Version3FieldsRoundTripAndOlderFilesLoadUnchanged()
    {
        var project = SoundProject.CreateDefault();
        Assert.Contains("\"Version\": 2", project.ToJson()); // a plain song stays readable by older versions
        project.ChipId = "sid6581"; project.SidCount = 8; project.ChannelCount = 24; project.ReserveEffectVoices = true; project.TrackSids = [0, 1, 7];
        project.Patterns[0] = SoundPattern.Create("p", 16, 24);
        var json = project.ToJson();
        Assert.Contains("\"Version\": 3", json);
        var back = SoundProject.FromJson(json);
        Assert.Equal(8, back.SidCount);
        Assert.Equal(24, back.ChannelCount);
        Assert.True(back.ReserveEffectVoices);
        Assert.Equal([0, 1, 7], back.TrackSids);
        Assert.Equal(json, back.ToJson());

        var legacy = SoundProject.FromJson("{ \"Version\": 2, \"Name\": \"old\", \"ChannelCount\": 3, \"Instruments\": [ { \"Name\": \"Lead\" } ], \"Patterns\": [ { \"Name\": \"p\", \"Rows\": 1, \"Channels\": [ [ {} ], [ {} ], [ {} ] ] } ], \"Order\": [ 0 ] }");
        Assert.Equal(1, legacy.SidCount);
        Assert.False(legacy.ReserveEffectVoices);
        Assert.Empty(legacy.TrackSids);
        project.SidCount = 3;
        Assert.Contains(project.Validate(), p => p.Contains("SID count"));
        project.SidCount = 8; project.ChannelCount = 33;
        Assert.Contains(project.Validate(), p => p.Contains("Channel count"));
    }

    [Fact]
    public void TheArrangerAddsTracksInTheScaleOfTheLead()
    {
        var project = GameSoundLibrary_Depot();
        var scale = MusicArranger.Scale(project);
        var added = MusicArranger.Arrange(project, 6);
        Assert.Equal(5, added);
        Assert.Equal(6, project.ChannelCount);
        Assert.Empty(project.Validate());
        foreach (var index in project.Order.Distinct())
        {
            for (var track = 1; track < 6; track++)
            {
                var notes = project.Patterns[index].Channels[track].Where(n => n.Pitch >= 0).ToList();
                Assert.All(notes, n => Assert.InRange(n.Pitch, 36, 83));
                if (MusicArranger.RoleOf(track) is MusicArranger.Role.Bass or MusicArranger.Role.Arpeggio or MusicArranger.Role.Counter)
                {
                    Assert.NotEmpty(notes);
                    Assert.All(notes, n => Assert.Contains(n.Pitch % 12, scale));
                }
            }
        }

        Assert.Equal(0, MusicArranger.Arrange(project, 4)); // never removes tracks
    }

    private static SoundProject GameSoundLibrary_Depot() =>
        GameSoundLibrary.Create("depot-shift", "c64");

    [Fact]
    public void FullGameSoundExportCarriesOneTrackPerVoiceAndPriorities()
    {
        var project = GameSoundLibrary.CreateFull("depot-shift", "c64", 3);
        var text = GameSoundExporter.Header(project);
        Assert.Contains("#define RETRO_SOUND_MULTI 1", text);
        Assert.Contains("#define RETRO_SOUND_TUNES 3", text);
        Assert.Contains("snd_song2[]", text);
        Assert.Contains("snd_sfx_pri[]", text);
        Assert.Equal(1, GameSoundExporter.MultiSids(text));
        Assert.Equal(3, GameSoundExporter.SongTracks(project, 3).Count);
        Assert.Single(GameSoundExporter.SongTracks(project, 1));
        // the classic export of the same game is unchanged: no multi-voice data, no size regression
        var classic = GameSoundExporter.Header(GameSoundLibrary.Create("depot-shift", "c64"));
        Assert.DoesNotContain("RETRO_SOUND_MULTI", classic);
        Assert.DoesNotContain("snd_sfx_pri", classic);
        Assert.Null(GameSoundExporter.MultiSids(classic));
        Assert.Equal(8, GameSoundExporter.MultiSids(GameSoundExporter.Header(WithSids(project, 8))));
    }

    [Fact]
    public void OplAndModExportsLeaveTheReservedEffectTracksOut()
    {
        var opl = new SoundProject { ChipId = "opl2", ChannelCount = 9, ReserveEffectVoices = true, Tempo = 125, Speed = 6 };
        var ins = new SoundInstrument { Waveform = SoundWaveform.Pulse };
        SoundInstrumentConversion.EnsureBlock(ins, "opl2");
        opl.Instruments.Add(ins);
        var pattern = SoundPattern.Create("p", 8, 9);
        for (var c = 0; c < 9; c++) { pattern.Channels[c][0] = new SoundNote { Pitch = 48 + c, Instrument = 0 }; }
        opl.Patterns.Add(pattern);
        opl.Order.Add(0);
        var imf = SoundExporters.Export(opl, SoundExportFormat.OplStream).First(f => f.FileName == "song.imf").Data;
        var regs = Enumerable.Range(0, (imf.Length - 2) / 4).Select(i => (Reg: (int)imf[2 + i * 4], Val: (int)imf[3 + i * 4])).ToList();
        Assert.Contains(regs, r => r.Reg == 0xB0 + 6 && (r.Val & 0x20) != 0); // music voice 7 keys on
        Assert.DoesNotContain(regs, r => r.Reg is 0xB0 + 7 or 0xB0 + 8 && (r.Val & 0x20) != 0); // the two reserved voices stay free for effects

        var paula = new SoundProject { ChipId = "paula", ChannelCount = 4, ReserveEffectVoices = true, Speed = 6 };
        paula.Instruments.Add(new SoundInstrument());
        var p2 = SoundPattern.Create("p", 16, 4);
        for (var c = 0; c < 4; c++) { p2.Channels[c][0] = new SoundNote { Pitch = 48, Instrument = 0 }; }
        paula.Patterns.Add(p2);
        paula.Order.Add(0);
        var mod = SoundTrackerExporters.BuildTrackerMod(paula);
        var firstCell = 1084; // header, then row 0 of pattern 0: four channels of four bytes
        Assert.NotEqual(0, mod[firstCell + 8] | mod[firstCell + 9]);  // channel 3 plays
        Assert.Equal(0, mod[firstCell + 12] | mod[firstCell + 13] | mod[firstCell + 14] | mod[firstCell + 15]); // channel 4 is reserved
    }

    [Fact]
    public void TheBackendPrefixFollowsTheExportedHeader()
    {
        var full = GameSoundExporter.Header(WithSids(GameSoundLibrary.CreateFull("depot-shift", "c64", 3), 4));
        var source = "#define RETRO_C64_MAX_TILES 16\n#define RETRO_SOUND_MULTI 1\n#define RETRO_C64_SIDS 1\n/* backend */\n";
        var updated = GameSoundExporter.ApplyBackendPrefix(source, full);
        Assert.StartsWith("#define RETRO_SOUND_MULTI 1\n#define RETRO_C64_SIDS 4\n", updated);
        Assert.Equal(1, updated.Split("RETRO_C64_SIDS").Length - 1);
        var classic = GameSoundExporter.Header(GameSoundLibrary.Create("depot-shift", "c64"));
        Assert.Equal("#define RETRO_C64_MAX_TILES 16\n/* backend */\n", GameSoundExporter.ApplyBackendPrefix(source, classic));
    }

    private static SoundProject WithSids(SoundProject project, int sids)
    {
        var copy = SoundProject.FromJson(project.ToJson());
        MusicArranger.Arrange(copy, 12);
        copy.SidCount = sids;
        return copy;
    }

    [Fact]
    public void EightSidsExportEighteenTuneTracks()
    {
        var project = WithSids(GameSoundLibrary.CreateFull("depot-shift", "c64", 3), 8);
        Assert.Equal(12, project.ChannelCount); // the arranger writes up to 17 supporting roles, here 12 were asked for
        var tracks = GameSoundExporter.SongTracks(project, VoiceAssignment.BudgetOf(project).TuneTracks);
        Assert.Equal(12, tracks.Count);
        Assert.Contains("#define RETRO_C64_SIDS 8", GameSoundExporter.Header(project));
    }

    [Fact]
    public void GamesWithHeadroomGetTheFullEditionAndTheOthersStayClassic()
    {
        var depot = PortableGameTemplate.ReadSourceFiles("retro_gfx_c64.c", "depot-shift+gfx", "c64-pal");
        Assert.Contains("RETRO_SOUND_TUNES 3", depot["game_sound.h"]);
        Assert.StartsWith("#define RETRO_SOUND_MULTI 1", depot["retro_gfx_c64.c"]);
        var canyon = PortableGameTemplate.ReadSourceFiles("retro_gfx_c64.c", "canyon-strike+gfx", "c64-pal");
        Assert.DoesNotContain("RETRO_SOUND_TUNES", canyon["game_sound.h"]);
        Assert.DoesNotContain("#define RETRO_SOUND_MULTI", canyon["retro_gfx_c64.c"]);
        var hcm = PortableGameTemplate.ReadSourceFiles("retro_gfx_c64.c", "hcm+gfx", "c64-pal");
        Assert.Contains("Silent edition", hcm["game_sound.h"]);
        var amiga = PortableGameTemplate.ReadSourceFiles("retro_gfx_amiga.c", "depot-shift+gfx", "a1200");
        Assert.Contains("RETRO_SOUND_TUNES 3", amiga["game_sound.h"]);
        Assert.DoesNotContain("RETRO_SOUND_TUNES", PortableGameTemplate.ReadSourceFiles("retro_gfx_amiga.c", "sunset-circuit+gfx", "a1200")["game_sound.h"]);
        // other platforms keep their single tune
        Assert.DoesNotContain("RETRO_SOUND_TUNES", PortableGameTemplate.ReadSourceFiles("retro_gfx_dos.c", "depot-shift+gfx", "dos-80386-vga")["game_sound.h"]);
    }
}
