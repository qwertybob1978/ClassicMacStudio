
using System.Diagnostics;
using System.Globalization;
using System.Text;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Testing;
using ClassicMacIde.Core.Tests.Games;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class MeshDocumentTests
{
    [Fact]
    public void SamplesAndImportedModelsRoundTrip()
    {
        foreach (var primitive in new[] { "ship", "cube", "pyramid", "prism", "cylinder", "tank", "asteroid" })
        {
            var mesh = MeshDocument.Primitive(primitive, 32);
            Assert.Empty(mesh.Validate());
            Assert.StartsWith("{\n  \"version\": 1,", mesh.ToJson().Replace("\r\n", "\n"));
            Assert.Equal(mesh.ToJson(), MeshDocument.FromJson(mesh.ToJson()).ToJson());
        }
        var (obj, warnings) = MeshDocument.ImportObj("obj",
            "v 4000 0 0\nv 0 4000 0\nv 0 0 -4000\nv invalid 0 0\nf -4/-1 -3/-1 -2/-1\nl 1 4\nvn 0 0 1\n");
        Assert.Empty(obj.Validate());
        Assert.Equal(3, warnings.Count);
        Assert.Equal(new MeshVertex(2047, 0, 0), obj.Vertices[0]);
        Assert.Equal(3, obj.Edges.Count);
        obj.RemoveVertex(1);
        Assert.Empty(obj.Faces);
        Assert.Single(obj.Edges);
        Assert.Throws<InvalidDataException>(() => MeshDocument.FromJson("""{"version":2}"""));
    }

    [Fact]
    public void ValidationNamesBadElementsAndNonPlanarityIsAWarning()
    {
        var mesh = MeshDocument.Primitive("cube");
        mesh.Vertices[0] = mesh.Vertices[0] with { Y = -30 };
        Assert.NotEmpty(mesh.Warnings());
        Assert.Empty(mesh.Validate());
        mesh.Name = "a-b";
        mesh.Vertices[1] = new(2048, 0, 0);
        mesh.Edges.Add(new(0, 0, 16));
        mesh.Edges.Add(new(mesh.Edges[0].B, mesh.Edges[0].A));
        mesh.Faces.Add(new() { V = [1, 257], Color = -1 });
        mesh.Scene.Add(new() { Mesh = "missing", Ax = 256, X = 32768 });
        mesh.Camera = new() { Fov = 151, Near = 256, Far = 255 };
        var errors = mesh.Validate("apple2", "apple-iie");
        foreach (var field in new[] { "name", "Vertex 2", "edge", "Edge", "Face", "Scene instance 1", "field of view", "near plane", "far plane", "unavailable" })
            Assert.Contains(errors, error => error.Contains(field, StringComparison.Ordinal));
    }
}

public sealed class MeshExporterTests
{
    [Fact]
    public void GoldenTablesAndTargetLimits()
    {
        var mesh = MeshDocument.Sample();
        var output = MeshExporters.ToC(mesh, "mac");
        Assert.Contains("static const signed short ship_v[][3] = {\n    { 0, 0, 84 },\n    { -48, -12, -48 },", output.Source);
        Assert.Contains("const RetroMeshCamera mesh_ship_camera = { 256, 192, 128, 16, 4000 };", output.Source);
        Assert.Contains("#define CMS_MESH_ship_EDGES 9", output.Header);
        Assert.True(LicenseHeader.HasHeader(output.Source));
        mesh.Vertices = Enumerable.Repeat(new MeshVertex(1, 2, 3), 256).ToList();
        mesh.Edges = Enumerable.Range(1, 255).Select(i => new MeshEdge(0, i))
            .Concat(Enumerable.Range(2, 254).Select(i => new MeshEdge(1, i))).Concat([new(2, 3), new(2, 4), new(2, 5)]).ToList();
        mesh.Faces = Enumerable.Range(0, 256).Select(_ => new MeshFace { V = [0, 1, 2, 3, 4, 5, 6, 7] }).ToList();
        mesh.Scene = Enumerable.Range(0, 32).Select(_ => new MeshInstance()).ToList();
        Assert.Empty(mesh.Validate("mac"));
        Assert.NotEmpty(mesh.Validate("c64"));
        Assert.NotEmpty(mesh.Validate("cpm-z80"));
        Assert.True(mesh.StaticBytes() + 512 < EditorAssetExport.StaticBudget("mac"));
    }

    [GameHostFact]
    public void HostMeshMatchesIntegerProjectionFor200Poses()
    {
        var mesh = MeshDocument.Sample();
        var (header, source) = MeshExporters.ToC(mesh, "mac");
        var files = new Dictionary<string, string>
        {
            ["mesh_ship.h"] = header, ["mesh_ship.c"] = source, ["retro_mesh_tables.c"] = MeshExporters.TablesToC(),
            ["main.c"] = """
                #include <stdio.h>
                #include "mesh_ship.h"
                void retro_gfx_line(short a, short b, short c, short d, unsigned char color)
                { printf("l %d %d %d %d %u\n", a, b, c, d, (unsigned int)color); }
                void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
                { (void)h; printf("f %d %d %d %d %u\n", x, y, x + w - 1, y, (unsigned int)color); }
                int main(void)
                {
                    int i, j, x, y, z, ax, ay, az, mode;
                    short sx, sy;
                    retro_mesh_set_camera(&mesh_ship_camera);
                    for (i = 0; i < 200; ++i) {
                        if (scanf("%d%d%d%d%d%d%d", &x, &y, &z, &ax, &ay, &az, &mode) != 7) return 1;
                        for (j = 0; j < mesh_ship.vertices; ++j) {
                            if (retro_mesh_project(mesh_ship.v[j], x, y, z, ax, ay, az, &sx, &sy))
                                printf("v %d %d\n", sx, sy);
                            else puts("-");
                        }
                        retro_mesh_draw(&mesh_ship, x, y, z, ax, ay, az, (unsigned char)mode);
                    }
                    return 0;
                }
                """,
        };
        EditorC89.AddRuntime(files, "retro_mesh.h", "retro_mesh.c", "retro_gfx.h");
        var random = new Random(86);
        var input = new StringBuilder();
        var expected = new List<string>();
        for (var i = 0; i < 200; i++)
        {
            var pose = new MeshInstance { X = random.Next(-140, 141), Y = random.Next(-150, 151), Z = random.Next(-30, 421),
                Ax = random.Next(256), Ay = random.Next(256), Az = random.Next(256) };
            var mode = (MeshRenderMode)(i % 3);
            input.Append(CultureInfo.InvariantCulture, $"{pose.X} {pose.Y} {pose.Z} {pose.Ax} {pose.Ay} {pose.Az} {(int)mode}\n");
            foreach (var v in mesh.Vertices)
                expected.Add(MeshProjection.TryProject(MeshProjection.Transform(v, pose), mesh.Camera, 256, 192, out var p) ? $"v {p.X} {p.Y}" : "-");
            var frame = MeshProjection.Render(mesh, pose, 256, 192, mode);
            expected.AddRange(frame.Spans.Select(s => $"f {s.A.X} {s.A.Y} {s.B.X} {s.B.Y} {s.Color}"));
            expected.AddRange(frame.Lines.Select(s => $"l {s.A.X} {s.A.Y} {s.B.X} {s.B.Y} {s.Color}"));
        }
        Assert.Equal(expected, EditorC89.Run(files, input.ToString(), "-DRETRO_MESH_RECIP_TABLE"));
        Assert.Equal(expected, EditorC89.Run(files, input.ToString()));
    }
}

public sealed class GeneratorDocumentTests
{
    [Fact]
    public void AllKindsRoundTripAndDungeonStairsAreReachableAcross1000Seeds()
    {
        foreach (var kind in GeneratorDocument.Operations.Keys)
        {
            var document = GeneratorDocument.Sample(kind);
            Assert.Empty(document.Validate());
            Assert.Equal(document.ToJson(), GeneratorDocument.FromJson(document.ToJson()).ToJson());
        }
        var dungeon = GeneratorDocument.Sample();
        var passed = 0;
        for (var seed = 0; seed < 1000; seed++)
        {
            var level = LevelGenerator.Generate(dungeon, seed);
            if (level.Failed) continue;
            passed++;
            Assert.True(level.DistanceToStairs(dungeon.Tiles) > 0, $"seed {seed}");
        }
        Assert.True(passed >= 990);
        Assert.Equal(13849, LevelGenerator.Next(0));
        Assert.Equal((25173 * 13849 + 13849) & 65535, LevelGenerator.Next(13849));
        Assert.Throws<InvalidDataException>(() => GeneratorDocument.FromJson("""{"version":2}"""));
    }

    [Fact]
    public void ReportsIndexedErrorsAndReducedPlatformRestrictions()
    {
        var d = GeneratorDocument.Sample();
        d.Seed = 65536;
        d.Width = 129;
        d.Height = 40;
        d.Tiles.Door = 32;
        d.Steps.Add(new() { Op = "life", Fill = -1, Rule = "B9/S3", Generations = 0 });
        d.Checks.Add(new() { Op = "minFloor", Percent = 101 });
        var errors = d.Validate("apple2");
        Assert.Contains(errors, e => e.Contains("Seed"));
        Assert.Contains(errors, e => e.Contains("Step 6"));
        Assert.Contains(errors, e => e.Contains("Check 4"));
        Assert.Contains(errors, e => e.Contains("Tile door"));
        Assert.Contains(errors, e => e.Contains("4096"));
        Assert.NotEmpty(GeneratorDocument.Sample("cave").Validate("cpm-z80"));
        Assert.Empty(GeneratorDocument.Sample("cave").Validate("cpm-z80", runtime: false));
    }
}

public sealed class GeneratorExporterTests
{
    [Fact]
    public void GoldenStepEncodingMapRoundTripAndBounds()
    {
        var d = GeneratorDocument.Sample();
        var pair = GeneratorExporters.ToC(d, "mac");
        Assert.Contains("static const RetroGenStep crypt_steps[] = {\n    { 1, 8, 3, 8, 60, 0, 0 },", pair.Source);
        Assert.Contains("{ 2, 255, 3 }", pair.Source);
        Assert.Contains("#define gen_crypt_SEED 12345U", pair.Header);
        var map = Assert.Single(GeneratorExporters.ToMaps(d, "apple2", 1));
        Assert.Equal("crypt_1.cmmap", map.Key);
        Assert.Equal(LevelGenerator.Generate(d, d.Seed).ToTileMap().ToBytes16(), TileMap.FromJson(map.Value).ToBytes16());
        Assert.Throws<InvalidDataException>(() => GeneratorExporters.ToMaps(d, "apple2", 4));
        d.Width = d.Height = 128;
        Assert.Empty(d.Validate("mac"));
        Assert.NotEmpty(d.Validate("c64"));
    }

    internal static IReadOnlyList<GeneratorDocument> Samples()
    {
        var docs = GeneratorDocument.Operations.Keys.Select(GeneratorDocument.Sample).ToList();
        var bsp = GeneratorDocument.Sample();
        bsp.Name = "bsp";
        bsp.Steps[0] = new() { Op = "bsp" };
        bsp.Steps[1].Style = "straight";
        docs.Add(bsp);
        var prim = GeneratorDocument.Sample("maze");
        prim.Name = "prim";
        prim.Steps[0].Algorithm = "prim";
        prim.Steps[0].Braid = 35;
        docs.Add(prim);
        return docs;
    }

    internal static string Hash(GeneratedLevel level, IReadOnlyList<string> types)
    {
        var hash = 2166136261U;
        void Add(int b) => hash = unchecked((hash ^ (uint)b) * 16777619);
        foreach (var tile in level.Tiles) Add(tile);
        foreach (var obj in level.Objects)
        {
            Add(types.ToList().IndexOf(obj.Type)); Add(obj.X); Add(obj.Y);
        }
        Add(level.Failed ? 1 : 0);
        return hash.ToString("x8", CultureInfo.InvariantCulture);
    }

    [GameHostFact]
    public void HostGeneratorMatches100SeedsPerOperationAndStoredGoldenHashes()
    {
        var expected = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Fixtures", "generator-fnv.txt"));
        var actual = new List<string>();
        foreach (var document in Samples())
        {
            var pair = GeneratorExporters.ToC(document, "mac");
            var stem = "gen_" + document.Name;
            var files = new Dictionary<string, string>
            {
                [stem + ".h"] = pair.Header, [stem + ".c"] = pair.Source,
                ["main.c"] = $$"""
                    #include <stdio.h>
                    #include "{{stem}}.h"
                    static unsigned char cells[{{stem}}_WIDTH * {{stem}}_HEIGHT];
                    static RetroGenObject objects[255];
                    static unsigned long hash;
                    static void add(unsigned char byte) { hash = ((hash ^ byte) * 16777619UL) & 0xffffffffUL; }
                    int main(void)
                    {
                        int seed, count, i;
                        for (seed = 0; seed < 100; ++seed) {
                            retro_gen_seed(seed);
                            count = retro_gen_run(&{{stem}}, cells, objects, 255);
                            hash = 2166136261UL;
                            for (i = 0; i < (int)sizeof(cells); ++i) add(cells[i]);
                            for (i = 0; i < retro_gen_object_count(); ++i) { add(objects[i].type); add(objects[i].x); add(objects[i].y); }
                            add((unsigned char)(count < 0));
                            printf("{{document.Name}} %d %08lx\n", seed, hash);
                        }
                        return 0;
                    }
                    """,
            };
            EditorC89.AddRuntime(files, "retro_gen.h", "retro_gen.c");
            var types = document.Steps.Where(s => s.Op == "objects").Select(s => s.Type).Distinct().ToArray();
            var managed = Enumerable.Range(0, 100).Select(seed => $"{document.Name} {seed} {Hash(LevelGenerator.Generate(document, seed), types)}").ToArray();
            Assert.Equal(managed, EditorC89.Run(files, ""));
            actual.AddRange(managed);
        }
        Assert.Equal(expected, actual);
    }
}

public sealed class ConfigDocumentTests
{
    [Fact]
    public void SamplesAndDefaultsRoundTripOnEveryTarget()
    {
        foreach (var platform in ExampleGames.PlatformIds)
        {
            var sample = ConfigDocument.Sample(platform);
            Assert.Empty(sample.Validate(platform));
            Assert.Contains("\"default\": false", sample.ToJson());
            Assert.Equal(sample.ToJson(), ConfigDocument.FromJson(sample.ToJson()).ToJson());
        }
        Assert.Throws<InvalidDataException>(() => ConfigDocument.FromJson("""{"version":2}"""));
    }

    [Fact]
    public void ConflictsMissingActionsAndTargetSpecificSettingsAreReported()
    {
        var config = ConfigDocument.Sample("c64");
        config.Bindings[0].Key = "UP";
        config.Bindings.RemoveAll(b => b.Player == 2 && b.Action == "down");
        config.Players.Mode = "split";
        config.Serial.Enabled = true;
        config.Serial.Baud = 100;
        config.Settings[0].Default = 8;
        var errors = config.Validate("apple2");
        foreach (var issue in new[] { "conflict", "Player 2: action 'down'", "joystick", "Split", "Serial", "baud", "Setting 1" })
            Assert.Contains(errors, error => error.Contains(issue, StringComparison.Ordinal));
        Assert.Equal(2, config.Conflicts().Count);
        Assert.NotEmpty(config.PortabilityWarnings("c64"));
    }
}

public sealed class ConfigExporterTests
{
    [Fact]
    public void GoldenBindingIdsAndSizeLimit()
    {
        var document = ConfigDocument.Sample();
        var pair = ConfigExporters.ToC(document, "mac");
        Assert.Contains("cfg_options_action_fire = 2", pair.Header);
        Assert.Contains("{ 2, 0, 0, 272 },", pair.Source);
        Assert.Contains("unsigned short cfg_options_values[3] = { 1, 5, 0 };", pair.Source);
        var settings = Enumerable.Range(0, 32).Select(i => new ConfigSetting
        {
            Id = $"test{i}", Label = new('X', 24), Values = Enumerable.Repeat(new string('Y', 120), 8).ToList(),
        });
        document.Settings = settings.ToList();
        Assert.Empty(document.Validate("mac"));
        Assert.Contains(document.Validate("apple2"), e => e.Contains("exceeds the target budget"));
    }

    [GameHostFact]
    public void HostOptionsFileRoundTripsAndBadSumsRestoreDefaults()
    {
        var pair = ConfigExporters.ToC(ConfigDocument.Sample(), "mac");
        var files = new Dictionary<string, string>
        {
            ["cfg_options.h"] = pair.Header, ["cfg_options.c"] = pair.Source,
            ["main.c"] = """
                #include <stdio.h>
                #include "cfg_options.h"
                static int key;
                void retro_text(unsigned char x, unsigned char y, const char *s) { (void)x; (void)y; (void)s; }
                void retro_clear(void) {}
                void retro_wait_frame(void) {}
                int retro_poll_key(void) { return key; }
                int main(void)
                {
                    FILE *f;
                    retro_input_init(&cfg_options);
                    key = 'w'; retro_input_poll();
                    if (retro_input_actions(1) != 1 || retro_input_actions(2) != 0) return 1;
                    key = 272; retro_input_poll();
                    if (retro_input_actions(1) != 0 || retro_input_actions(2) != 1) return 2;
                    cfg_options_values[1] = 9;
                    if (!retro_options_save(&cfg_options, "TEST.CFG")) return 3;
                    cfg_options_values[1] = 1;
                    if (!retro_options_load(&cfg_options, "TEST.CFG") || cfg_options_values[1] != 9) return 4;
                    f = fopen("TEST.CFG", "r+b");
                    if (!f || fseek(f, -1, SEEK_END)) return 5;
                    if (fputc(0, f) == EOF || fclose(f)) return 6;
                    if (retro_options_load(&cfg_options, "TEST.CFG") || cfg_options_values[1] != 5) return 7;
                    puts("ok");
                    return 0;
                }
                """,
        };
        EditorC89.AddRuntime(files, "retro_input.h", "retro_input.c", "retro_options.c", "retro_game.h");
        Assert.Equal(["ok"], EditorC89.Run(files, ""));
    }
}

internal static class EditorC89
{
    internal static void AddRuntime(Dictionary<string, string> files, params string[] names)
    {
        foreach (var name in names) files.Add(name, EditorAssetExport.RuntimeFile(name));
    }

    internal static string[] Run(IReadOnlyDictionary<string, string> files, string input, params string[] options)
    {
        var folder = Path.Combine(Path.GetTempPath(), "cms-editor-c89-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            foreach (var (name, contents) in files) File.WriteAllText(Path.Combine(folder, name), contents);
            var exe = Path.Combine(folder, OperatingSystem.IsWindows() ? "asset.exe" : "asset");
            RunProcess(HostGameTestDriver.FindGcc()!, ["-std=c89", "-pedantic-errors", "-Wall", "-Wextra", "-Werror",
                .. options, "-o", exe, .. files.Keys.Where(name => name.EndsWith(".c", StringComparison.Ordinal))], folder, "");
            return RunProcess(exe, [], folder, input).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }
        finally { Directory.Delete(folder, true); }
    }

    private static string RunProcess(string executable, string[] arguments, string folder, string input)
    {
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = folder, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
            RedirectStandardInput = true, CreateNoWindow = true,
        };
        if (HostGameTestDriver.FindGcc() is { } gcc)
            start.Environment["PATH"] = Path.GetDirectoryName(gcc) + Path.PathSeparator + start.Environment["PATH"];
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        process.StandardInput.Write(input);
        process.StandardInput.Close();
        Assert.True(process.WaitForExit(60000), $"{Path.GetFileName(executable)} timed out.");
        Assert.True(process.ExitCode == 0, $"{Path.GetFileName(executable)} exited {process.ExitCode}: {errors.GetAwaiter().GetResult()}\n{output.GetAwaiter().GetResult()}");
        return output.GetAwaiter().GetResult();
    }
}
