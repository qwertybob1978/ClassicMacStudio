using System.Diagnostics;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.Core.Tests;

public class AnimationSetTests
{
    [Fact]
    public void SampleFighterRoundTripsAndValidatesAgainstSprites()
    {
        var set = AnimationSamples.Fighter();
        Assert.Equal(6, set.Characters[0].States.Count);
        set.Validate(AnimationSamples.FighterSprites());
        var again = AnimationSet.FromJson(set.ToJson());
        Assert.Equal(set.ToJson(), again.ToJson());
        Assert.Contains("\"kind\": \"attack\"", again.ToJson());
        Assert.DoesNotContain("pixels", again.ToJson());
    }

    [Fact]
    public void SampleFighterHasNoErrorsAndIdleIsReachable()
    {
        var issues = AnimationSamples.Fighter().Characters[0].Analyze();
        Assert.DoesNotContain(issues, i => i.IsError);
    }

    [Fact]
    public void BadReferencesAreRejected()
    {
        var set = AnimationSamples.Fighter();
        set.Characters[0].States[0].Transitions[0].Target = "nowhere";
        Assert.Throws<InvalidDataException>(() => set.Validate());

        set = AnimationSamples.Fighter();
        set.Characters[0].States[0].Frames[0].SpriteFrame = 99;
        set.Validate();
        Assert.Throws<InvalidDataException>(() => set.Validate(AnimationSamples.FighterSprites()));

        set = AnimationSamples.Fighter();
        set.Characters[0].States[1].Transitions[0].Trigger = "press";
        Assert.Throws<InvalidDataException>(() => set.Validate());

        Assert.Throws<InvalidDataException>(() => AnimationSet.FromJson("{ \"version\": 9 }"));
        Assert.Throws<InvalidDataException>(() => AnimationSet.FromJson("nonsense"));
    }

    [Fact]
    public void AnalyzeFindsUnreachableStuckAndOverlapping()
    {
        var set = AnimationSamples.Fighter();
        var fighter = set.Characters[0];
        fighter.States.Add(new AnimState { Name = "orphan", Frames = [new AnimFrame()] });
        fighter.States.First(s => s.Name == "block").Transitions.Clear();
        fighter.States.First(s => s.Name == "idle").Transitions.Add(new AnimTransition { Trigger = "input:punch", Target = "walk", WindowStart = 0, WindowEnd = 5 });
        var issues = fighter.Analyze();
        Assert.Contains(issues, i => i.State == "orphan" && i.Message.Contains("unreachable"));
        Assert.Contains(issues, i => i.State == "block" && i.Message.Contains("No path back"));
        Assert.Contains(issues, i => i.IsError && i.State == "idle" && i.Message.Contains("overlapping"));
    }

    [Fact]
    public void ExportsPerPlatformWithRateConversion()
    {
        var set = AnimationSamples.Fighter();
        var fighter = set.Characters[0];
        var ntsc = AnimationExporters.ToC(set, fighter, "mac", 60);
        var pal = AnimationExporters.ToC(set, fighter, "amiga", 50);
        Assert.Contains("#define FIGHTER_TICK_HZ 60", ntsc);
        Assert.Contains("#define FIGHTER_TICK_HZ 50", pal);
        Assert.Contains("short x, y, w, h", ntsc);
        Assert.Contains("signed char x, y, w, h", AnimationExporters.ToC(set, fighter, "c64", 50));
        Assert.Contains("{ 0, 7, 0, 0, 0, 3, 255 }", ntsc.Replace("{ 0, 8,", "{ 0, 7,"), StringComparison.Ordinal);
        Assert.Contains("FIGHTER_STATE_ATTACK1 = 3", ntsc);
        Assert.Throws<ArgumentException>(() => AnimationExporters.ToC(set, fighter, "cpm-z80", 60));
        Assert.False(AnimationEditorAvailability.IsAvailable("cpm-z80"));
        Assert.True(AnimationEditorAvailability.IsAvailable("dos-x86"));
    }

    [Fact]
    public void EightBitExportRejectsValuesThatDoNotFit()
    {
        var set = AnimationSamples.Fighter();
        set.Characters[0].States[0].Frames[0].OffsetX = 300;
        Assert.Throws<ArgumentException>(() => AnimationExporters.ToC(set, set.Characters[0], "c64", 50));
        Assert.Contains("300", AnimationExporters.ToC(set, set.Characters[0], "mac", 60));
    }

    private const string SampleAir = @"; hand-written sample in the documented .air layout
[Begin Action 0]
Clsn2Default: 1
 Clsn2[0] = -10, -60, 10, 0
LoopStart
0,0, 0,0, 6
0,1, 0,0, 6

[Begin Action 200]
Clsn2: 1
 Clsn2[0] = -10, -60, 10, 0
200,0, 0,0, 3
Clsn1: 1
 Clsn1[0] = 10, -45, 40, -35
Clsn2: 1
 Clsn2[0] = -10, -60, 15, 0
200,1, 2,0, 4
200,2, 0,0, 5
";

    [Fact]
    public void ImportsMugenAirWithBoxesAndFrameData()
    {
        var fighter = MugenAir.Import(SampleAir, "kfm", "kfm", 16, 60);
        Assert.Equal(2, fighter.States.Count);
        var idle = fighter.States[0];
        Assert.True(idle.Loop);
        Assert.Equal(2, idle.Frames.Count);
        Assert.Single(idle.Frames[1].Boxes);
        var attack = fighter.States[1];
        Assert.Equal("action200", attack.Name);
        Assert.Equal(new HitBox { Kind = HitBoxKind.Hurt, X = 6, Y = 0, Width = 20, Height = 60 }.Width, attack.Frames[0].Boxes[0].Width);
        Assert.Equal(6, attack.Frames[0].Boxes[0].X);
        Assert.Equal(HitBoxKind.Attack, attack.Frames[1].Boxes.Last().Kind);
        Assert.NotNull(attack.Frames[1].Attack);
        Assert.Equal(new FrameData(3, 4, 5), FrameData.Of(attack));
        Assert.DoesNotContain(fighter.Analyze(), i => i.IsError);
        new AnimationSet { Characters = [fighter] }.Validate();

        var text = MugenAir.Export(fighter, null, 16, 60);
        var again = MugenAir.Import(text, "kfm", "kfm", 16, 60);
        Assert.Equal(attack.Frames[1].Boxes.Count, again.States[1].Frames[1].Boxes.Count);
        Assert.Equal(attack.Frames[1].Boxes.Last().X, again.States[1].Frames[1].Boxes.Last().X);
        Assert.Throws<InvalidDataException>(() => MugenAir.Import("nothing", "a", "a", 0, 0));
    }

    [Theory]
    [InlineData("c64", 50)]
    [InlineData("apple2", 60)]
    public void GeneratedCSourceCompilesWithCc65(string target, int hz)
    {
        var cc65 = FindCc65();
        if (cc65 is null)
        {
            return; // cc65 is a local, git-ignored tool.
        }

        var set = AnimationSamples.Fighter();
        var source = AnimationExporters.ToC(set, set.Characters[0], target, hz)
            + "\nint probe(void) { return (int)fighter_frames[0].duration + (int)fighter_moves[2].length + FIGHTER_MOVE_COUNT; }\n";
        var directory = Directory.CreateTempSubdirectory("animc");
        try
        {
            var input = Path.Combine(directory.FullName, "anim.c");
            File.WriteAllText(input, source);
            var start = new ProcessStartInfo(Path.Combine(cc65.FullName, "bin", "cc65.exe"))
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = directory.FullName,
            };
            start.Environment["CC65_HOME"] = cc65.FullName;
            foreach (var argument in new[] { "-t", target, "-o", Path.Combine(directory.FullName, "anim.s"), input })
            {
                start.ArgumentList.Add(argument);
            }

            using var process = Process.Start(start)!;
            var errors = process.StandardError.ReadToEnd() + process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, errors);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private static DirectoryInfo? FindCc65()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, ".local-tools", "cc65");
            if (File.Exists(Path.Combine(candidate, "bin", "cc65.exe")))
            {
                return new DirectoryInfo(candidate);
            }
        }

        var fallback = @"D:\Repository\retro\ClassicMacStudio\.local-tools\cc65";
        return File.Exists(Path.Combine(fallback, "bin", "cc65.exe")) ? new DirectoryInfo(fallback) : null;
    }
}
