using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Platforms.Toolchains;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// Mega Drive programs written against SGDK's own library: a project whose sources include <c>genesis.h</c> is built with
/// SGDK's start-up code, ROM header and <c>libmd.a</c>, and its <c>res/*.res</c> files go through rescomp (which needs
/// Java). The bundled games do not include it and keep ClassicStudio's runtime.
/// </summary>
public static class MegaDriveSgdk
{
    public const string TemplateId = "sgdk-program";
    public const string ResourceFile = "res/resources.res";
    private const string SoundFile = "tune" + SoundProject.Extension;

    /// <summary>True when a source file includes <c>genesis.h</c>.</summary>
    public static bool UsesSgdk(IEnumerable<string> sources) => sources.Any(path => File.Exists(path) &&
        File.ReadLines(path).Any(line => line.TrimStart().StartsWith("#include", StringComparison.Ordinal) &&
                                         line.Contains("genesis.h", StringComparison.Ordinal)));

    public static bool IsProject(string projectDirectory, string sourceFolder)
    {
        var source = Path.Combine(projectDirectory, sourceFolder);
        return Directory.Exists(source) && UsesSgdk(Directory.EnumerateFiles(source, "*.c"));
    }

    /// <summary>The files of a new "SGDK program" project.</summary>
    internal static Dictionary<string, string> Files()
    {
        var sound = GameSoundLibrary.Create(PortableGameTemplate.DepotId, MegaDrive.Id);
        sound.Name = "tune";
        return new Dictionary<string, string>
        {
            ["main.c"] = MegaDrive.Resource("sgdk_main.c"),
            ["hero" + SpriteDataset.FileExtension] = Hero().ToJson(),
            [MegaDrivePalette.PaletteFile] = MegaDrivePalette.DefaultData().ToJson(),
            [SoundFile] = sound.ToJson(),
        };
    }

    /// <summary>A walking figure of 16 x 16 pixels in two frames; the digits are the logical colours, '.' is see-through.</summary>
    private static SpriteDataset Hero()
    {
        string[] top =
        [
            ".....bbbbbb.....", "....b888888b....", "....baaaaaab....", "....ba1ba1ab....", "....baaaaaab....",
            ".....baaaab.....", "...bbb6666bbb...", "..bab666666bab..", "..bab667766bab..", "..b.b666666b.b..",
            ".....b6666b.....", ".....b9999b.....",
        ];
        string[][] legs =
        [
            [".....b9bb9b.....", ".....b9bb9b.....", "....b99bb99b....", "....bbbbbbbb...."],
            ["....b99bb99b....", "...b99b..b99b...", "..b99b....b99b..", "..bbb......bbb.."],
        ];
        var set = new SpriteDataset { PlatformId = MegaDrive.Id };
        set.Palette.AddRange(MegaDrivePalette.DefaultColors);
        var sprite = new DatasetSprite("hero", 16, 16, "indexed-16", 16);
        foreach (var frame in legs)
        {
            var bitmap = sprite.AddFrame();
            var rows = top.Concat(frame).ToArray();
            for (var y = 0; y < 16; y++)
            for (var x = 0; x < 16; x++)
                if (rows[y][x] != '.') bitmap.Set(x, y, (byte)Convert.ToInt32(rows[y][x].ToString(), 16));
        }

        set.Sprites.Add(sprite);
        return set;
    }

    /// <summary>
    /// Writes what the build makes from the assets: <c>res/&lt;sprite&gt;.png</c> for every sprite of the datasets and
    /// <c>src/tune.h</c> from the sound document. <c>res/resources.res</c> belongs to the user and is only created when
    /// it is missing. Returns the changed files.
    /// </summary>
    public static IReadOnlyList<string> Refresh(string projectDirectory, string sourceFolder)
    {
        var written = new List<string>();
        var resources = Path.Combine(projectDirectory, "res");
        Directory.CreateDirectory(resources);
        string? Asset(string name) => GameWorkspace.FindData(projectDirectory, sourceFolder, name) is { } path ? File.ReadAllText(path) : null;

        var palette = Asset(MegaDrivePalette.PaletteFile) is { } colours
            ? MegaDrivePalette.Colors(DataSet.FromJson(colours))
            : MegaDrivePalette.DefaultColors;
        foreach (var dataset in SpriteDatasets(projectDirectory, sourceFolder))
        {
            foreach (var sprite in SpriteDataset.FromJson(File.ReadAllText(dataset)).Sprites.Where(sprite => sprite.Frames.Count > 0))
            {
                if (sprite.Width % 8 != 0 || sprite.Height % 8 != 0)
                    throw new InvalidDataException($"{sprite.Name}: the sides of a Mega Drive sprite are multiples of 8.");
                var name = new string(sprite.Name.ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_').ToArray());
                var png = Png(sprite.Frames, palette);
                var path = Path.Combine(resources, name + ".png");
                if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(png)) continue;
                File.WriteAllBytes(path, png);
                written.Add("res/" + name + ".png");
            }
        }

        var list = Path.Combine(projectDirectory, ResourceFile);
        if (!File.Exists(list))
        {
            File.WriteAllText(list,
                "// Resources for rescomp (see bin/rescomp.txt of SGDK).\n" +
                "// name        kind   file        width height (in tiles)  compression  frames per animation step\n" +
                "SPRITE hero \"hero.png\" 2 2 NONE 8\n");
            written.Add(ResourceFile);
        }

        if (Asset(SoundFile) is { } sound &&
            MacProjectSourceWriter.WriteIfChanged(Path.Combine(projectDirectory, sourceFolder, "tune.h"), TuneHeader(SoundProject.FromJson(sound))))
        {
            written.Add("tune.h");
        }

        return written;
    }

    private static IEnumerable<string> SpriteDatasets(string projectDirectory, string sourceFolder) =>
        new[] { Path.Combine(projectDirectory, GameWorkspace.AssetsFolder), Path.Combine(projectDirectory, sourceFolder) }
            .Where(Directory.Exists)
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*" + SpriteDataset.FileExtension, SearchOption.AllDirectories))
            .Order(StringComparer.OrdinalIgnoreCase);

    /// <summary>The tune and the first effect as pairs of frequency and frames.</summary>
    public static string TuneHeader(SoundProject project)
    {
        static string Pairs(byte[] data)
        {
            var values = new List<string>();
            for (var i = 0; i + 1 < data.Length && data[i] != GameSoundExporter.End; i += 2)
            {
                var note = data[i] & 127;
                var hertz = note == 0 ? 0 : (int)Math.Round(SoundSynth.MidiToHz(note));
                values.Add($"{hertz}, {data[i + 1]}");
            }

            values.Add("TUNE_END, 0");
            return string.Join(", ", values);
        }

        var effects = GameSoundExporter.Effects(project);
        return LicenseHeader.Apply("tune.h", $$"""
            /* Made from {{SoundFile}} by the build: change the music in the Sound editor, not here. */
            #ifndef CMS_TUNE_H
            #define CMS_TUNE_H

            #define TUNE_END 0xFFFF
            static const unsigned short tune_song[] = { {{Pairs(GameSoundExporter.SongTracks(project, 1)[0])}} };
            static const unsigned short tune_effect[] = { {{Pairs(effects.Count > 0 ? effects[0].Data : [GameSoundExporter.End])}} };

            #endif

            """.ReplaceLineEndings("\n"));
    }

    /// <summary>The frames side by side as an 8-bit palette PNG; rescomp reads the colour numbers, 0 is see-through.</summary>
    public static byte[] Png(IReadOnlyList<IndexedBitmap> frames, IReadOnlyList<ClassicMacRgbColor> palette)
    {
        var width = frames.Sum(frame => frame.Width);
        var height = frames.Max(frame => frame.Height);
        var raw = new byte[(width + 1) * height]; // each row starts with filter type 0
        var left = 0;
        foreach (var frame in frames)
        {
            for (var y = 0; y < frame.Height; y++)
            for (var x = 0; x < frame.Width; x++)
                raw[y * (width + 1) + 1 + left + x] = (byte)(frame.Get(x, y) & 15);
            left += frame.Width;
        }

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true)) zlib.Write(raw);

        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8; // bit depth
        header[9] = 3; // palette colour

        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        void Chunk(string type, byte[] data)
        {
            var body = Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
            var number = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
            png.Write(number);
            png.Write(body);
            var crc = 0xFFFFFFFFu;
            foreach (var value in body)
            {
                crc ^= value;
                for (var bit = 0; bit < 8; bit++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }

            BinaryPrimitives.WriteUInt32BigEndian(number, ~crc);
            png.Write(number);
        }

        Chunk("IHDR", header);
        Chunk("PLTE", [.. palette.Take(16).SelectMany(c => new[] { c.Red, c.Green, c.Blue })]);
        Chunk("IDAT", compressed.ToArray());
        Chunk("IEND", []);
        return png.ToArray();
    }

    /// <summary>
    /// The build of an SGDK program: the generated assets, rescomp for every <c>res/*.res</c>, SGDK's ROM header and
    /// start-up code, then one link against <c>libmd.a</c>. Objects and resource headers go to <c>build/</c>.
    /// </summary>
    internal static void PlanBuild(
        IReadOnlyList<string> sources, string program, bool pal, string name, string projectDirectory, string repositoryRoot,
        Func<string, string?>? environment, List<ToolCommand> steps, List<string> missing, List<Action> post)
    {
        var sgdk = SgdkToolchain.Locate(repositoryRoot, environment);
        if (sgdk is null || !sgdk.HasLibrary)
        {
            missing.Add("SGDK with its library (extract it to .local-tools/sgdk or set SGDK_HOME)");
            return;
        }

        var resourceFolder = Path.Combine(projectDirectory, "res");
        Refresh(projectDirectory, "src");
        var lists = Directory.EnumerateFiles(resourceFolder, "*.res").Order(StringComparer.OrdinalIgnoreCase).ToArray();
        var java = lists.Length == 0 ? null : JavaRuntime.Locate(repositoryRoot, environment);
        if (lists.Length > 0 && java is null)
        {
            missing.Add("Java for SGDK's resource compiler (install a JRE 11 or later, extract one to .local-tools/java or set JAVA_HOME)");
            return;
        }

        var output = Path.Combine(projectDirectory, "build");
        var objects = Path.Combine(output, "out");
        var generated = Path.Combine(output, "res");
        Directory.CreateDirectory(objects);
        Directory.CreateDirectory(generated);

        var assembled = new List<string>();
        foreach (var list in lists)
        {
            var stem = Path.GetFileNameWithoutExtension(list);
            var assembly = Path.Combine(generated, stem + ".s");
            var target = Path.Combine(objects, "res_" + stem + ".o");
            steps.Add(java!.Run(Path.Combine(sgdk.Folder, "bin", "rescomp.jar"), [list, assembly], projectDirectory));
            steps.Add(sgdk.CreateAssemble(assembly, target, [generated], projectDirectory));
            assembled.Add(target);
        }

        // sega.s includes the header as out/rom_head.bin, relative to the folder it is assembled in.
        var own = Path.Combine(projectDirectory, "src", "boot", "rom_head.c");
        var header = File.Exists(own) ? own : Path.Combine(sgdk.Folder, "src", "boot", "rom_head.c");
        var headerObject = Path.Combine(objects, "rom_head.o");
        var startup = Path.Combine(objects, "sega.o");
        steps.Add(sgdk.CreateLibraryObject(header, headerObject, output));
        steps.Add(sgdk.CreateImage(headerObject, Path.Combine(objects, "rom_head.bin"), output));
        steps.Add(sgdk.CreateAssemble(Path.Combine(sgdk.Folder, "src", "boot", "sega.s"), startup, [], output));

        var elf = Path.ChangeExtension(program, ".elf");
        steps.Add(sgdk.CreateLibraryLink(
            sources, [startup, .. assembled], [Path.Combine(projectDirectory, "src"), generated], elf, projectDirectory));
        steps.Add(sgdk.CreateImage(elf, program, projectDirectory));
        post.Add(() => MegaDriveRom.Finish(program, name, pal));
    }
}
