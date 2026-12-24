using System.Diagnostics;
using System.Security.Cryptography;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Testing;
using Xunit;

namespace ClassicMacIde.Core.Tests;

/// <summary>Ridgefall: the default content, the terrain maths, and the C game on the host.</summary>
public sealed class RidgefallTests
{
    private const string Driver = """
        #include <stdio.h>
        #include <stdlib.h>
        #include <string.h>
        #define RIDGE_TICK_RATE 18
        #include "retro_terrain.h"
        #include "ridge_data.h"
        #include "ridge_engine.h"

        static unsigned char file[8 + 2 * 65536], frame[160 * 200];
        static rg_game game;

        int main(int argc, char** argv)
        {
            static const char* const endings[] = { "playing", "win", "dead", "timeup", "quit" };
            rt_map map;
            rt_view view;
            FILE* in = fopen(argv[2], "rb");
            int size;
            if (!in || fread(file, 1, sizeof(file), in) < 8) return 2;
            fclose(in);
            size = file[4] ? file[4] : 256;
            map.size = size;
            map.water = file[5];
            map.wade = file[6];
            map.height = file + 8;
            map.surface = file + 8 + (size_t)size * size;
            view.pixels = frame;
            view.width = 160;
            view.height = 200;
            view.distance = 112;
            view.scale = 30;
            rt_setup(&view);
            if (!strcmp(argv[1], "render")) {
                rt_camera camera;
                camera.x = (unsigned short)atoi(argv[3]);
                camera.y = (unsigned short)atoi(argv[4]);
                camera.angle = atoi(argv[5]);
                camera.eye = atoi(argv[6]);
                camera.horizon = atoi(argv[7]);
                rt_render(&map, &view, &camera);
                in = fopen(argv[8], "wb");
                fwrite(frame, 1, sizeof(frame), in);
                fclose(in);
            } else {
                const char* key;
                rg_start(&game, &map, atoi(argv[3]));
                for (key = argv[4]; game.ending == RG_PLAYING && *key; ++key) {
                    int keys = 0;
                    if (*key == 'q') { game.ending = RG_QUIT; break; }
                    if (*key == 'w') keys = RG_FORWARD;
                    if (*key == 'a') keys = RG_LEFT;
                    if (*key == 'd') keys = RG_RIGHT;
                    if (*key == 'f') keys = RG_FIRE;
                    rg_tick(&game, &map, keys);
                    rg_draw(&game, &map, &view);
                }
                printf("%s targets=%d health=%d x=%d y=%d\n", endings[game.ending], game.targets, game.health, game.x >> 8, game.y >> 8);
            }
            return 0;
        }
        """;

    private static DirectoryInfo CreateProject()
    {
        var directory = Directory.CreateTempSubdirectory("ridgefall-");
        var source = Directory.CreateDirectory(Path.Combine(directory.FullName, "src"));
        foreach (var (name, content) in RidgefallProject.SourceFiles()) { File.WriteAllText(Path.Combine(source.FullName, name), content); }
        RidgefallProject.Refresh(directory.FullName, "src");
        return directory;
    }

    private static string? Compile(string source)
    {
        var gcc = HostGameTestDriver.FindGcc();
        if (gcc is null) { return null; }
        File.WriteAllText(Path.Combine(source, "driver.c"), Driver);
        var exe = Path.Combine(source, "driver.exe");
        var (code, output) = Run(gcc, gcc, "-O1", "-o", exe, Path.Combine(source, "driver.c"), Path.Combine(source, "retro_terrain.c"));
        Assert.True(code == 0, output);
        return exe;
    }

    private static (int Code, string Output) Run(string gcc, string program, params string[] arguments)
    {
        var info = new ProcessStartInfo(program) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var argument in arguments) { info.ArgumentList.Add(argument); }
        info.Environment["PATH"] = Path.GetDirectoryName(gcc) + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");
        using var process = Process.Start(info)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output + error.Result);
    }

    [Fact]
    public void DefaultContentIsPlayableAndDeterministic()
    {
        for (var mission = 0; mission < RidgefallProject.Maps.Length; mission++)
        {
            var map = RidgefallProject.DefaultMap(mission);
            Assert.Empty(map.Validate());
            Assert.Empty(TerrainMath.Playability(map));
            var again = RidgefallProject.DefaultMap(mission);
            Assert.Equal(map.ToJson(), again.ToJson());
            var loaded = TerrainDocument.FromJson(map.ToJson());
            Assert.Equal(map.ToJson(), loaded.ToJson());
            Assert.Equal(TerrainMath.Bake(map), TerrainMath.Bake(loaded));
        }

        Assert.Equal(TerrainMath.Fractal(64, 5, 50, 10, 200), TerrainMath.Fractal(64, 5, 50, 10, 200));
        Assert.NotEqual(TerrainMath.Fractal(64, 5, 50, 10, 200), TerrainMath.Fractal(64, 6, 50, 10, 200));
    }

    [Fact]
    public void ADocumentWithTheWrongSizeIsRejected()
    {
        var map = TerrainDocument.Create(64);
        map.Heights = new byte[10];
        Assert.NotEmpty(map.Validate());
        Assert.Throws<InvalidDataException>(() => TerrainExporters.Data(map));
    }

    [Fact]
    public void SlopesFacingTheLightAreBrighter()
    {
        var map = TerrainDocument.Create(64, 100);
        map.Light.Angle = 0;
        map.Light.BumpNoise = 0;
        TerrainMath.Apply(map, TerrainMath.Brush.Raise, 32, 32, 10, 60, 0);
        var surface = TerrainMath.Bake(map);
        Assert.True((surface[32 * 64 + 27] & 31) != (surface[32 * 64 + 37] & 31));
    }

    [Fact]
    public void TheEditorPreviewDrawsTheSameFrameAsTheGame()
    {
        var directory = CreateProject();
        try
        {
            var source = Path.Combine(directory.FullName, "src");
            var exe = Compile(source);
            if (exe is null) { return; }        // no host compiler
            var poses = new[] { new TerrainCamera(40 * 256 + 128, 60 * 256, 0, 120, 100), new TerrainCamera(200 * 256, 30 * 256, 300, 170, 60), new TerrainCamera(5, 65000, 800, 90, 140) };
            var all = new List<byte>();
            for (var mission = 0; mission < 3; mission++)
            {
                var map = TerrainDocument.Load(Path.Combine(directory.FullName, "assets", "terrain", RidgefallProject.Maps[mission] + TerrainDocument.FileExtension));
                var pose = poses[mission];
                var raw = Path.Combine(source, $"frame{mission}.raw");
                var (code, output) = Run(HostGameTestDriver.FindGcc()!, exe, "render", Path.Combine(directory.FullName, "build", $"MAP{mission + 1}.DAT"),
                    $"{pose.X}", $"{pose.Y}", $"{pose.Angle}", $"{pose.Eye}", $"{pose.Horizon}", raw);
                Assert.True(code == 0, output);
                var expected = TerrainRenderer.Render(map, TerrainMath.Bake(map), pose, 160, 200);
                var actual = File.ReadAllBytes(raw);
                Assert.Equal(expected, actual);
                all.AddRange(actual);
            }

            // the golden frames: a change of the renderer or of the default landscapes must be deliberate
            Assert.Equal(GoldenFrames, Convert.ToHexString(SHA256.HashData(all.ToArray()))[..16]);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private const string GoldenFrames = "37400137EDA7C883";

    // The test range: a turret 12 cells ahead, one six degrees to the right, the beacon behind them.
    [Theory]
    [InlineData("win", "fffffffffffffffffffdfffffffffffffffffffawwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwww")]
    [InlineData("quit", "..q")]
    [InlineData("timeup", "")]
    [InlineData("dead", "dddddddddddddd")]
    public void EachEndingCanBeReached(string ending, string keys)
    {
        var directory = CreateProject();
        try
        {
            var source = Path.Combine(directory.FullName, "src");
            if (ending == "dead")
            {
                // standing in the open long enough with little health
                var header = Path.Combine(source, "ridge_data.h");
                var text = File.ReadAllText(header);
                Assert.Contains("{ 100, 22, 90, 18 }", text);
                File.WriteAllText(header, text.Replace("{ 100, 22, 90, 18 }", "{ 6, 22, 90, 18 }"));
                keys += new string('.', 900);
            }

            if (ending == "timeup")
            {
                var header = Path.Combine(source, "ridge_data.h");
                var text = File.ReadAllText(header);
                Assert.Contains("{ 60, 100 }", text);
                File.WriteAllText(header, text.Replace("{ 60, 100 }", "{ 2, 100 }"));
                keys = new string('.', 100);
            }

            var exe = Compile(source);
            if (exe is null) { return; }
            var (code, output) = Run(HostGameTestDriver.FindGcc()!, exe, "play", Path.Combine(directory.FullName, "build", "MAP4.DAT"), "3", keys);
            Assert.True(code == 0, output);
            Assert.StartsWith(ending + " ", output);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void TheProjectUsesTheFirstPersonEditorProfile()
    {
        var directory = CreateProject();
        try
        {
            var kind = EditorLayouts.KindOf(directory.FullName, "src", "dos-x86");
            Assert.Equal(ProjectKind.Game, kind);
            var layout = EditorLayouts.Defaults("dos-x86", kind, GameProfile.Terrain3D);
            Assert.True(layout.Sprites);
            Assert.False(layout.Tiles);
            Assert.False(layout.Level);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
