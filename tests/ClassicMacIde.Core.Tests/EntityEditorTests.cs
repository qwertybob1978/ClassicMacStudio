using System.Diagnostics;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.Core.Tests;

public sealed class EntityEditorTests
{
    [Fact]
    public void SamplesAreValidAndRoundTripThroughJson()
    {
        foreach (var sample in new[] { EntityDocument.SampleShmup(), EntityDocument.SampleStealth() })
        {
            Assert.Empty(sample.Validate());
            var copy = EntityDocument.FromJson(sample.ToJson());
            Assert.Equal(sample.ToJson(), copy.ToJson());
            Assert.Equal(EntityDocument.CurrentVersion, copy.Version);
        }
    }

    [Fact]
    public void SaveAndLoadUseTheFile()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + EntityDocument.FileExtension);
        try
        {
            EntityDocument.SampleShmup().Save(path);
            Assert.Equal("shmup", EntityDocument.Load(path).Name);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void FutureVersionAndGarbageAreRejected()
    {
        Assert.Throws<InvalidDataException>(() => EntityDocument.FromJson("{\"Version\":99}"));
        Assert.Throws<InvalidDataException>(() => EntityDocument.FromJson("not json"));
    }

    [Fact]
    public void ValidationFindsBrokenReferences()
    {
        var document = EntityDocument.SampleShmup();
        document.Waves[0].Spawns[0].Type = "ghost";
        document.Waves[2].Spawns[0].Path = "nowhere";
        document.Paths[0].Points.RemoveRange(1, 2);
        document.Types.Add(new EntityType { Name = "scout" });
        var errors = document.Validate();
        Assert.Contains(errors, e => e.Contains("ghost"));
        Assert.Contains(errors, e => e.Contains("nowhere"));
        Assert.Contains(errors, e => e.Contains("at least two points"));
        Assert.Contains(errors, e => e.Contains("Duplicate"));
    }

    [Fact]
    public void LevelSizeIsReadFromTilesDocument()
    {
        var tiles = new TileSet(8, 8, 2, 2);
        var json = System.Text.Json.JsonSerializer.Serialize(new { Format = "x", Tiles = tiles.ToJson(), Map = new TileMap(40, 25).ToJson() });
        Assert.Equal((320, 200), EntityDocument.LevelSizeFromTilesJson(json));
        Assert.Null(EntityDocument.LevelSizeFromTilesJson("{}"));
    }

    [Fact]
    public void BezierFlattenEndsOnTheLastPoint()
    {
        var path = EntityPresets.Path("arc_left")!;
        var flat = path.Flatten();
        Assert.Equal(13, flat.Count);
        Assert.Equal(20, flat[^1].X, 6);
        Assert.Equal(216, flat[^1].Y, 6);
    }

    [Fact]
    public void SimulatorIsDeterministic()
    {
        string Run()
        {
            var sim = new EntitySimulator(EntityDocument.SampleShmup());
            sim.Run(400);
            return string.Join(";", sim.Entities.Select(e => $"{e.Id}:{e.X:F4},{e.Y:F4},{e.HitPoints}")) + "|" + sim.Bullets.Count;
        }

        Assert.Equal(Run(), Run());
    }

    [Fact]
    public void TimeWaveSpawnsInVeeFormationAtItsTick()
    {
        var sim = new EntitySimulator(EntityDocument.SampleShmup());
        sim.Run(29);
        Assert.Empty(sim.Entities);
        sim.Step();
        Assert.Equal(5, sim.Entities.Count);
        var middle = sim.Entities.OrderBy(e => e.Id).ElementAt(2);
        Assert.True(middle.Y > sim.Entities.Min(e => e.Y) - 0.001);
        Assert.True(sim.Entities.Select(e => Math.Round(e.X)).Distinct().Count() >= 3);
    }

    [Fact]
    public void WaveRepeatsAndScrollTriggerFire()
    {
        var sim = new EntitySimulator(EntityDocument.SampleShmup());
        sim.Run(31 + 150);
        Assert.True(sim.Entities.Count >= 5);
        var swoopers = new EntitySimulator(EntityDocument.SampleShmup());
        swoopers.Run(239); // scroll 119.5 < 120
        Assert.DoesNotContain(swoopers.Entities, e => e.Type.Name == "swooper");
        swoopers.Run(2);
        Assert.Contains(swoopers.Entities, e => e.Type.Name == "swooper");
    }

    [Fact]
    public void SineEntityOscillatesAroundItsLine()
    {
        var document = new EntityDocument
        {
            Types = [new EntityType { Name = "w", Behaviour = EntityBehaviour.Sine, Direction = 90, Speed = 1, Amplitude = 30, Period = 40 }],
            Waves = [new SpawnWave { Name = "a", Spawns = [new WaveSpawn { Type = "w", X = 100, Y = 0 }] }],
        };
        var sim = new EntitySimulator(document);
        var xs = new List<double>();
        for (var i = 0; i < 40; i++)
        {
            sim.Step();
            xs.Add(sim.Entities.Single().X);
        }

        Assert.InRange(xs.Max(), 125, 131);
        Assert.InRange(xs.Min(), 69, 75);
    }

    [Fact]
    public void ChaseApproachesFleeRecedesBounceStaysInside()
    {
        double Distance(EntityBehaviour behaviour, int ticks)
        {
            var document = new EntityDocument
            {
                Types = [new EntityType { Name = "t", Behaviour = behaviour, Speed = 1, Direction = 30 }],
                Waves = [new SpawnWave { Name = "a", Spawns = [new WaveSpawn { Type = "t", X = 50, Y = 50 }] }],
            };
            var sim = new EntitySimulator(document) { TargetX = 150, TargetY = 50 };
            sim.Run(ticks);
            var e = sim.Entities.Single();
            return Math.Abs(e.X - 150) + Math.Abs(e.Y - 50);
        }

        Assert.True(Distance(EntityBehaviour.Chase, 20) < 100 - 15);
        Assert.True(Distance(EntityBehaviour.Flee, 20) > 100 + 15);
        Assert.True(Distance(EntityBehaviour.Homing, 60) < 100);
        var bounce = new EntitySimulator(new EntityDocument
        {
            Types = [new EntityType { Name = "t", Behaviour = EntityBehaviour.Bounce, Speed = 3, Direction = 30 }],
            Waves = [new SpawnWave { Name = "a", Spawns = [new WaveSpawn { Type = "t", X = 50, Y = 50 }] }],
        });
        for (var i = 0; i < 2000; i++)
        {
            bounce.Step();
            Assert.InRange(bounce.Entities.Single().X, 0, 320);
            Assert.InRange(bounce.Entities.Single().Y, 0, 200);
        }
    }

    [Fact]
    public void TurretFiresAimedShots()
    {
        var sim = new EntitySimulator(new EntityDocument
        {
            Types = [new EntityType { Name = "t", Behaviour = EntityBehaviour.Turret, Speed = 0, FireInterval = 10 }],
            Waves = [new SpawnWave { Name = "a", Spawns = [new WaveSpawn { Type = "t", X = 100, Y = 50 }] }],
        })
        { TargetX = 100, TargetY = 150 };
        sim.Run(11);
        Assert.Single(sim.Bullets);
        Assert.True(sim.Bullets[0].VY > 1.9 && Math.Abs(sim.Bullets[0].VX) < 0.001);
    }

    [Fact]
    public void BossEntersPhasesWhenHurt()
    {
        var sim = new EntitySimulator(EntityDocument.SampleShmup());
        sim.Run(901);
        var boss = sim.Entities.Single(e => e.Type.Name == "boss");
        Assert.Equal(EntityBehaviour.Sine, boss.Behaviour);
        boss.HitPoints = 15;
        sim.Step();
        Assert.Equal(EntityBehaviour.Homing, boss.Behaviour);
        Assert.Equal(25, boss.FireInterval);
        sim.Step();
        Assert.True(sim.Entities.Count(e => e.Type.Name == "scout") >= 6);
    }

    [Fact]
    public void PatrolWalksLoopWaitsAndSeesInItsCone()
    {
        var sim = new EntitySimulator(EntityDocument.SampleStealth());
        var guard = sim.Entities.First(e => e.PatrolName == "guard1");
        Assert.Equal((50, 50), (guard.X, guard.Y));
        sim.Target(0, 0);
        sim.Run(200);
        Assert.True(guard.X > 50 && Math.Abs(guard.Y - 50) < 0.001);
        sim.Run(2000);
        Assert.All(sim.Entities, e => Assert.InRange(e.X, 40, 280));

        // Put the target directly ahead of the guard, then behind it.
        var probe = new EntitySimulator(EntityDocument.SampleStealth());
        var g = probe.Entities.First(e => e.PatrolName == "guard1");
        probe.Run(60);
        var rad = g.Heading * Math.PI / 180;
        probe.Target(g.X + (Math.Cos(rad) * 30), g.Y + (Math.Sin(rad) * 30));
        Assert.True(probe.Sees(g));
        probe.Target(g.X - (Math.Cos(rad) * 30), g.Y - (Math.Sin(rad) * 30));
        Assert.False(probe.Sees(g));
        probe.Target(g.X + (Math.Cos(rad) * 200), g.Y + (Math.Sin(rad) * 200));
        Assert.False(probe.Sees(g));
    }

    [Fact]
    public void OpenPatrolPingPongsAndSpawnPathEntitiesDespawnAtTheEnd()
    {
        var sim = new EntitySimulator(EntityDocument.SampleStealth());
        var dog = sim.Entities.First(e => e.PatrolName == "dog1");
        var seen = new List<double>();
        for (var i = 0; i < 600; i++)
        {
            sim.Step();
            seen.Add(dog.X);
        }

        Assert.True(seen.Max() > 215 && seen.Min() < 105);
        var shmup = new EntitySimulator(EntityDocument.SampleShmup());
        shmup.Run(240);
        Assert.Contains(shmup.Entities, e => e.Type.Name == "swooper");
        shmup.Run(600);
        Assert.DoesNotContain(shmup.Entities, e => e.Type.Name == "swooper");
    }

    [Fact]
    public void ExportScalesPerPlatformAndRefusesCpm()
    {
        var document = EntityDocument.SampleShmup();
        var apple = EntityExporters.ToC(document, "apple2", "lvl");
        Assert.Contains("#define LVL_SCREEN_W 280", apple);
        Assert.Contains("#define LVL_TYPE_BOSS 4", apple);
        Assert.Contains("{ 0, 0L, 0L, 255", EntityExporters.ToC(new EntityDocument(), "c64", "e").Replace("{ 0, 0L, 0L, 255, 0, 0, 0, 0L }", "{ 0, 0L, 0L, 255"));
        // The boss spawn x = 160 on a 320 level is 140 on Apple II: 140 * 256 = 35840.
        Assert.Contains("35840L", apple);
        Assert.Contains("#define LVL_SCREEN_W 512", EntityExporters.ToC(document, "mac", "lvl"));
        Assert.Throws<ArgumentException>(() => EntityExporters.ToC(document, "cpm-z80", "lvl"));
        Assert.Throws<ArgumentException>(() => EntityExporters.ToC(document, "c64", "1bad"));
        Assert.False(EntityEditorVisibility.IsVisible("cpm-z80"));
        Assert.All(new[] { "mac", "dos-x86", "amiga", "c64", "apple2" }, id => Assert.True(EntityEditorVisibility.IsVisible(id)));
    }

    [Fact]
    public void PresetsAreValidAndMirrorSeuckConcepts()
    {
        Assert.All(EntityPresets.PathNames, name => Assert.True(EntityPresets.Path(name)!.Points.Count >= 2));
        var document = EntityDocument.SampleShmup();
        foreach (var name in EntityPresets.WaveNames)
        {
            document.Waves.Add(EntityPresets.Wave(name, "scout", 10)!);
        }

        foreach (var name in EntityPresets.PathNames)
        {
            document.Paths.Add(EntityPresets.Path(name)!);
        }

        Assert.Empty(document.Validate());
        Assert.Null(EntityPresets.Path("nope"));
    }

    [Fact]
    public void GeneratedCCompilesWithCc65()
    {
        var cc65 = FindCc65();
        if (cc65 is null)
        {
            return;
        }

        foreach (var (platform, target) in new[] { ("apple2", "apple2"), ("c64", "c64") })
        {
            var directory = Directory.CreateTempSubdirectory("entc");
            try
            {
                var input = Path.Combine(directory.FullName, "ent.c");
                File.WriteAllText(input, EntityExporters.ToC(EntityDocument.SampleShmup(), platform, "lvl") + "\n" + EntityExporters.ToC(EntityDocument.SampleStealth(), platform, "stl"));
                var start = new ProcessStartInfo(Path.Combine(cc65.FullName, "bin", "cc65.exe")) { RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = directory.FullName };
                start.Environment["CC65_HOME"] = cc65.FullName;
                foreach (var argument in new[] { "-t", target, "-o", Path.Combine(directory.FullName, "ent.s"), input })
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
