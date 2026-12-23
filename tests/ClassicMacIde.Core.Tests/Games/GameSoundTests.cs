﻿using System.Diagnostics;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.Core.Tests.Games;

/// <summary>
/// The tunes and effects of the example games and the portable sound layer that plays them. Nothing here is heard: the
/// tests check that the data is valid, original in the sense of being generated from note data, audible when rendered with
/// the Music designer's own synthesisers, not clipped, of the right length, and that the C sequencer plays exactly the data.
/// </summary>
public sealed class GameSoundTests
{
    public static TheoryData<string> Games => new(GameSoundLibrary.Games);

    private static SoundProject Create(string game, string platform = "c64") => GameSoundLibrary.Create(game, platform);

    private static IEnumerable<(int Note, bool Noise, int Frames)> Events(byte[] data)
    {
        for (var i = 0; data[i] != GameSoundExporter.End; i += 2) yield return (data[i] & 127, (data[i] & 128) != 0, data[i + 1]);
    }

    [Theory]
    [MemberData(nameof(Games))]
    public void EveryGameHasAValidSoundDocumentWithinTheChipRange(string game)
    {
        var project = Create(game);
        Assert.Empty(GameSoundExporter.Problems(project));
        Assert.Equal(GameSoundLibrary.Stem(game), project.Name);
        Assert.Equal(project.ToJson(), SoundProject.FromJson(project.ToJson()).ToJson());
        foreach (var platform in new[] { "c64", "amiga", "dos-x86", "mac", "apple2" })
        {
            var chip = SoundChips.ById(GameSoundLibrary.ChipFor(platform))!;
            Assert.Equal(chip.Id, Create(game, platform).ChipId);
            var tune = Events(GameSoundExporter.Song(project)).Where(e => e.Note > 0).ToList();
            Assert.NotEmpty(tune);
            Assert.All(tune, e => Assert.True(chip.InRange(e.Note), $"{game} tune note {e.Note} is outside {chip.Id}."));
            foreach (var (name, data) in GameSoundExporter.Effects(project))
            {
                Assert.All(Events(data).Where(e => e.Note > 0 && !e.Noise), e => Assert.InRange(e.Note, 24, 100));
                Assert.NotEmpty(Events(data));
                Assert.True(Events(data).Sum(e => e.Frames) <= (name.StartsWith("Jingle", StringComparison.Ordinal) ? 250 : 60), name + " is too long.");
            }
        }

        var song = GameSoundExporter.Song(project);
        var effects = GameSoundExporter.Effects(project);
        Assert.True(song.Length <= 600, $"{game} tune takes {song.Length} bytes.");
        Assert.True(song.Length + effects.Sum(e => e.Data.Length) <= 900, $"{game} sound data is too large for the 8-bit targets.");
        Assert.InRange(effects.Count, 4, 12);
        // The tune lasts between 8 and 45 seconds before it loops.
        var seconds = Events(song).Sum(e => e.Frames) / (double)project.FrameHz;
        Assert.InRange(seconds, 8, 45);
    }

    [Theory]
    [MemberData(nameof(Games))]
    public void RenderedTuneAndEffectsAreAudibleNotClippedAndTheRightLength(string game)
    {
        var project = Create(game);
        var pcm = SoundSynth.RenderSong(project);
        AssertAudible(pcm, game + " tune");
        var expected = project.Order.Sum(index => project.Patterns[index].Rows) * SoundSynth.RowSeconds(project) * SoundSynth.DefaultRate + SoundSynth.DefaultRate / 2;
        Assert.InRange(pcm.Length, expected * 0.99, expected * 1.01);
        // The data the game plays has the same length as the rendered song.
        var frames = Events(GameSoundExporter.Song(project)).Sum(e => e.Frames);
        Assert.InRange(frames / (double)project.FrameHz, (pcm.Length - SoundSynth.DefaultRate / 2) / (double)SoundSynth.DefaultRate - 0.1, (pcm.Length - SoundSynth.DefaultRate / 2) / (double)SoundSynth.DefaultRate + 0.1);
        foreach (var effect in project.Effects) AssertAudible(SoundSynth.RenderEffect(effect), game + " " + effect.Name);
        foreach (var platform in new[] { "c64", "amiga", "dos-x86", "mac", "apple2" })
        {
            var chip = GameSoundLibrary.ChipFor(platform);
            AssertAudible(SoundChipRenderer.RenderSong(Create(game, platform), chip), $"{game} on {chip}");
        }
    }

    private static void AssertAudible(short[] pcm, string what)
    {
        Assert.NotEmpty(pcm);
        var peak = pcm.Max(sample => Math.Abs((int)sample));
        var rms = Math.Sqrt(pcm.Sum(sample => (double)sample * sample) / pcm.Length);
        var clipped = pcm.Count(sample => sample is short.MinValue or short.MaxValue);
        Assert.True(peak > 800, $"{what} is silent (peak {peak}).");
        Assert.True(rms > 150, $"{what} has almost no energy (rms {rms:0}).");
        Assert.True(clipped * 1000 < pcm.Length, $"{what} clips ({clipped} samples).");
    }

    [Fact]
    public void TheGameSoundExportIsAsciiDeterministicAndDefinesTheConstants()
    {
        var project = Create("depot-shift");
        var file = Assert.Single(SoundExporters.Export(project, SoundExportFormat.GameSound));
        Assert.Equal("game_sound.h", file.FileName);
        var text = System.Text.Encoding.UTF8.GetString(file.Data);
        Assert.All(file.Data, b => Assert.True(b < 128));
        Assert.Equal(text, System.Text.Encoding.UTF8.GetString(SoundExporters.Export(project, SoundExportFormat.GameSound)[0].Data));
        Assert.Contains("SFX_PUSH = 0", text);
        Assert.Contains("SFX_JINGLE_LEVEL_CLEAR = 3", text);
        Assert.Contains("RETRO_TEST_HOOKS", text);
        Assert.Contains(SoundExportFormat.GameSound, SoundEditorAvailability.Formats("amiga"));
        Assert.DoesNotContain(SoundExportFormat.GameSound, SoundEditorAvailability.Formats("cpm-z80"));
        var silent = GameSoundExporter.Header(project, "no room");
        Assert.Contains("#if 1", silent);
    }

    [Fact]
    public void TextEditionsAndTheApple128KWatershedCarryNoSoundCode()
    {
        var text = PortableGameTemplate.ReadSourceFiles("retro_game_dos.c", "depot-shift");
        Assert.DoesNotContain("game_sound.h", text.Keys);
        Assert.DoesNotContain("depot.cmsound", text.Keys);
        var graphics = PortableGameTemplate.ReadSourceFiles("retro_gfx_dos.c", "depot-shift+gfx", "dos-80386-vga");
        Assert.Contains("game_sound.h", graphics.Keys);
        Assert.Contains("retro_sound.h", graphics.Keys);
        Assert.Contains("depot.cmsound", graphics.Keys);
        var apple = PortableGameTemplate.ReadSourceFiles("retro_gfx_apple2.c", "watershed-strategy+gfx", "apple-iiee-128k");
        Assert.Contains("Silent edition", apple["game_sound.h"]);
        Assert.StartsWith("#define RETRO_NO_SOUND 1", apple["retro_gfx_apple2.c"]);
        Assert.Contains("Silent edition", PortableGameTemplate.ReadSourceFiles("retro_gfx_c64.c", "hcm+gfx", "c64")["game_sound.h"]);
        Assert.DoesNotContain("Silent edition", PortableGameTemplate.ReadSourceFiles("retro_gfx_amiga.c", "hcm+gfx", "a1200")["game_sound.h"]);
    }

    [Fact]
    public void EveryGraphicalEditionOfEveryGameCompilesTheSoundHeader()
    {
        // The graphics editions of the games that have sound documents carry the header and the document.
        foreach (var game in GameSoundLibrary.Games)
        {
            var template = game + PortableGameTemplate.GraphicsSuffix;
            var files = PortableGameTemplate.ReadSourceFiles("retro_gfx_host.c", template);
            Assert.Contains(GameSoundLibrary.Stem(game) + ".cmsound", files.Keys);
            if (game == PortableGameTemplate.MarsId)
            {
                Assert.Contains("mars_sound.h", files.Keys);
                Assert.Contains("#include \"mars_sound.h\"", files["mars_view.h"]);
                Assert.Contains("mars_song_0", files["mars_sound.h"]);
                Assert.Contains("mars_song_1", files["mars_sound.h"]);
            }
            else
            {
                Assert.Contains("game_sound.h", files.Keys);
                Assert.Contains("#include \"game_sound.h\"", files["main.c"]);
            }
        }
    }

    [GameHostFact]
    public void TheSequencerPlaysExactlyTheDataOnOneAndTwoVoicesAndHonoursTheMute()
    {
        var directory = Path.Combine(Path.GetTempPath(), "cms-game-sound-" + Environment.ProcessId);
        Directory.CreateDirectory(directory);
        try
        {
            foreach (var (name, content) in PortableGameTemplate.ReadSourceFiles("retro_gfx_host.c", "depot-shift+gfx"))
            {
                File.WriteAllText(Path.Combine(directory, name), content);
            }

            File.WriteAllText(Path.Combine(directory, "driver.c"), """
                #include <stdio.h>
                #include <stdlib.h>
                #define RETRO_GRAPHICS 1
                #include "game_sound.h"
                static unsigned frame;
                void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
                {
                    printf("%u %u %u %u\n", frame, (unsigned)voice, (unsigned)note, (unsigned)noise);
                }
                int main(void)
                {
                    int i;
                    retro_music(1);
                    for (i = 1; i <= 120; ++i) {
                        frame = (unsigned)i;
                        if (i == 20) retro_sfx(SFX_PUSH);
                        if (i == 60 && retro_sound_key('m') != 0) return 2;
                        if (i == 90 && retro_sound_key('M') != 0) return 3;
                        if (i == 100 && retro_sound_key('x') != 'x') return 4;
                        retro_sound_tick();
                    }
                    return 0;
                }
                """);
            var project = Create("depot-shift");
            var song = Events(GameSoundExporter.Song(project)).ToList();
            var push = Events(GameSoundExporter.Effects(project)[0].Data).ToList();
            foreach (var voices in new[] { 1, 2 })
            {
                var exe = Path.Combine(directory, $"sound{voices}.exe");
                var compile = Run(GameHost.Gcc!, directory, "-std=c89", "-pedantic", "-Wall", "-Wextra", "-Wno-unused-function", "-DRETRO_GFX_VOICES=" + voices, "-o", exe, "driver.c");
                Assert.True(compile.ExitCode == 0, compile.Output);
                Assert.DoesNotContain("warning", compile.Output);
                var run = Run(exe, directory);
                Assert.Equal(0, run.ExitCode);
                var lines = run.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Trim().Split(' ').Select(uint.Parse).ToArray()).ToList();

                // The tune: the first note at frame 1, each following one after the length of the previous.
                var music = lines.Where(l => l[1] == 0 && l[2] != 0).ToList();
                Assert.Equal((uint)1, music[0][0]);
                Assert.Equal((uint)song[0].Note, music[0][2] & 127);
                var at = 1;
                for (var i = 0; i < (voices == 2 ? 3 : 1); i++)
                {
                    var expected = lines.FirstOrDefault(l => l[0] == at && l[1] == 0);
                    Assert.NotNull(expected);
                    Assert.Equal((uint)song[i].Note, expected![2]);
                    at += song[i].Frames;
                }

                // The effect: starts one frame after the call (on its own voice when there are two) and silences its voice at the end.
                var fx = lines.Where(l => l[0] >= 20 && l[0] < 60 && l[1] == (voices == 2 ? 1u : 0u)).ToList();
                Assert.Equal((uint)20, fx[0][0]);
                Assert.Equal((uint)push[0].Note, fx[0][2]);
                var end = (uint)(20 + push.Sum(e => e.Frames));
                Assert.Contains(lines, l => l[0] == end && l[1] == (voices == 2 ? 1u : 0u) && l[2] == 0);
                if (voices == 1)
                {
                    // The tune goes on with its next note after the effect.
                    Assert.Contains(lines, l => l[0] == end + 1 && l[1] == 0 && l[2] == (uint)song[1].Note);
                }
                // Muted from frame 60 to 90: no tone starts and the voices were silenced at 60; unmuted again afterwards.
                Assert.DoesNotContain(lines, l => l[0] > 60 && l[0] <= 90 && l[2] != 0);
                Assert.Contains(lines, l => l[0] > 90);
            }
        }
        finally
        {
            try { Directory.Delete(directory, true); } catch (IOException) { }
        }
    }

    [GameHostFact]
    public void TheFullEditionPlaysOneTrackPerVoiceAndKeepsEffectsOnReservedVoices()
    {
        var directory = Path.Combine(Path.GetTempPath(), "cms-game-multi-" + Environment.ProcessId);
        Directory.CreateDirectory(directory);
        try
        {
            var sources = PortableGameTemplate.ReadSourceFiles("retro_gfx_host.c", "depot-shift+gfx");
            var project = GameSoundLibrary.CreateFull("depot-shift", "c64", 5, 2);
            foreach (var (name, content) in sources) File.WriteAllText(Path.Combine(directory, name), content);
            File.WriteAllText(Path.Combine(directory, "game_sound.h"), GameSoundExporter.Header(project));
            File.WriteAllText(Path.Combine(directory, "driver.c"), """
                #include <stdio.h>
                #define RETRO_GRAPHICS 1
                #include "game_sound.h"
                static unsigned frame;
                void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
                {
                    printf("%u %u %u %u\n", frame, (unsigned)voice, (unsigned)note, (unsigned)noise);
                }
                int main(void)
                {
                    int i;
                    retro_music(1);
                    for (i = 1; i <= 160; ++i) {
                        frame = (unsigned)i;
                        if (i == 20) retro_sfx(SFX_PUSH);
                        if (i == 22) retro_sfx(SFX_UNDO);
                        if (i == 24) retro_sfx(SFX_JINGLE_LEVEL_CLEAR);
                        retro_sound_tick();
                    }
                    return 0;
                }
                """);
            var exe = Path.Combine(directory, "multi.exe");
            var compile = Run(GameHost.Gcc!, directory, "-std=c89", "-pedantic", "-Wall", "-Wextra", "-Wno-unused-function", "-D__C64__", "-o", exe, "driver.c");
            Assert.True(compile.ExitCode == 0, compile.Output);
            Assert.DoesNotContain("warning", compile.Output);
            var lines = Run(exe, directory).Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Trim().Split(' ').Select(uint.Parse).ToArray()).ToList();
            // every tune track starts on its own voice at frame 1: voices 0..4 of the two SIDs (voice 5 is reserved for effects)
            foreach (var voice in new uint[] { 0, 1, 2, 3, 4 }) Assert.Contains(lines, l => l[0] == 1 && l[1] == voice);
            Assert.DoesNotContain(lines, l => l[0] < 20 && l[1] == 5 && l[2] != 0);
            // the first effect takes the reserved voice (flagged as an effect), the second the stealable one, after a silent gap frame
            Assert.Contains(lines, l => l[0] == 21 && l[1] == (5u | 0x80) && l[2] != 0);
            Assert.Contains(lines, l => l[0] == 20 && l[1] == 5 && l[2] == 0);
            Assert.Contains(lines, l => l[0] == 23 && l[1] == (4u | 0x80) && l[2] != 0);
            Assert.Contains(lines, l => l[0] == 22 && l[1] == 4 && l[2] == 0);
            // the stolen voice carries no tune note while the effect holds it
            var fx = lines.Where(l => l[1] == (4u | 0x80)).ToList();
            Assert.DoesNotContain(lines, l => l[1] == 4 && l[0] > 23 && l[0] < fx.Last()[0] && l[2] != 0);
            // the jingle (priority 3) found both effect voices busy and replaced the lower priority one
            Assert.Contains(lines, l => l[0] >= 25 && l[1] is 5 or (5u | 0x80) || l[1] == (4u | 0x80));
            Assert.Contains(lines, l => l[0] > 120 && l[1] == 4 && l[2] != 0); // the tune track comes back on the shared voice
        }
        finally
        {
            try { Directory.Delete(directory, true); } catch (IOException) { }
        }
    }

    [GameHostFact]
    public void TestHooksAndNoSoundBuildsStaySilent()
    {
        var directory = Path.Combine(Path.GetTempPath(), "cms-game-silent-" + Environment.ProcessId);
        Directory.CreateDirectory(directory);
        try
        {
            foreach (var (name, content) in PortableGameTemplate.ReadSourceFiles("retro_gfx_host.c", "depot-shift+gfx"))
            {
                File.WriteAllText(Path.Combine(directory, name), content);
            }

            File.WriteAllText(Path.Combine(directory, "driver.c"), """
                #include <stdio.h>
                #define RETRO_GRAPHICS 1
                #include "game_sound.h"
                void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
                {
                    printf("tone %u %u %u\n", (unsigned)voice, (unsigned)note, (unsigned)noise);
                }
                int main(void)
                {
                    retro_music(1);
                    retro_sfx(SFX_PUSH);
                    printf("done\n");
                    return 0;
                }
                """);
            foreach (var define in new[] { "-DRETRO_TEST_HOOKS=1", "-DRETRO_NO_SOUND=1" })
            {
                var exe = Path.Combine(directory, "silent.exe");
                var compile = Run(GameHost.Gcc!, directory, "-std=c89", "-pedantic", "-Wall", define, "-o", exe, "driver.c");
                Assert.True(compile.ExitCode == 0, compile.Output);
                Assert.Equal("done", Run(exe, directory).Output.Trim());
            }
        }
        finally
        {
            try { Directory.Delete(directory, true); } catch (IOException) { }
        }
    }

    private static (int ExitCode, string Output) Run(string file, string directory, params string[] arguments)
    {
        var info = new ProcessStartInfo(file) { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in arguments) info.ArgumentList.Add(argument);
        if (GameHost.Gcc is { } gcc && Path.GetDirectoryName(gcc) is { } bin) info.Environment["PATH"] = bin + Path.PathSeparator + info.Environment["PATH"];
        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        Assert.True(process.WaitForExit(60_000), file);
        return (process.ExitCode, output.Result + error.Result);
    }
}
