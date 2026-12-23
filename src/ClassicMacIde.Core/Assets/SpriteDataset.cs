using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClassicMacIde.Core.Assets;

/// <summary>One step of a sprite animation: show a frame for a number of milliseconds.</summary>
public sealed record SpriteAnimationStep(int Frame, int DurationMs);

/// <summary>A named frame sequence of one sprite.</summary>
public sealed class SpriteAnimation
{
    public SpriteAnimation(string name, IEnumerable<SpriteAnimationStep> steps, bool loop = true)
    {
        Name = name;
        Steps = steps.ToList();
        Loop = loop;
    }

    public string Name { get; }

    public IList<SpriteAnimationStep> Steps { get; }

    public bool Loop { get; }
}

/// <summary>One sprite: a name, a size, a colour mode, its frames and its animations.</summary>
public sealed class DatasetSprite
{
    public DatasetSprite(string name, int width, int height, string colorMode, int colorCount)
    {
        Name = name;
        Width = width;
        Height = height;
        ColorMode = colorMode;
        ColorCount = colorCount;
    }

    public string Name { get; set; }

    public TileProperties? Tile { get; set; }

    public int Width { get; }

    public int Height { get; }

    /// <summary>Platform-neutral mode label, for example "hires", "multicolor", "indexed-16".</summary>
    public string ColorMode { get; }

    public int ColorCount { get; }

    public List<IndexedBitmap> Frames { get; } = [];

    public List<SpriteAnimation> Animations { get; } = [];

    public IndexedBitmap AddFrame()
    {
        var frame = new IndexedBitmap(Width, Height, ColorCount);
        Frames.Add(frame);
        return frame;
    }
}

/// <summary>
/// A platform-neutral, versioned sprite dataset (<c>.cmsprites</c>, JSON): many sprites with frames,
/// animations and the palette they were drawn with. Pixel data is base64 of one palette index per byte.
/// </summary>
public sealed class SpriteDataset
{
    public const int CurrentVersion = 1;
    public const string FileExtension = ".cmsprites";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public string PlatformId { get; set; } = "generic";

    /// <summary>The palette (RGB) the indices refer to; may be shorter than 256 entries.</summary>
    public List<ClassicMacRgbColor> Palette { get; } = [];

    /// <summary>The embedded palette takes precedence over a legacy workspace palette file.</summary>
    public bool PaletteOverridesLegacy { get; set; }

    public List<DatasetSprite> Sprites { get; } = [];

    public string ToJson()
    {
        Validate();
        var document = new Document(
            CurrentVersion,
            PlatformId,
            Palette.Select(c => $"#{c.Red:X2}{c.Green:X2}{c.Blue:X2}").ToList(),
            Sprites.Select(sprite => new SpriteDto(
                sprite.Name, sprite.Width, sprite.Height, sprite.ColorMode, sprite.ColorCount,
                sprite.Frames.Select(Pack).ToList(),
                sprite.Animations.Select(a => new AnimationDto(a.Name, a.Loop, a.Steps.Select(s => new StepDto(s.Frame, s.DurationMs)).ToList())).ToList(), sprite.Tile)).ToList(), PaletteOverridesLegacy);
        return JsonSerializer.Serialize(document, Options);
    }

    public static SpriteDataset FromJson(string json)
    {
        Document document;
        try
        {
            document = JsonSerializer.Deserialize<Document>(json, Options) ?? throw new InvalidDataException("Empty sprite dataset.");
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("Not a sprite dataset: " + error.Message, error);
        }

        if (document.Version < 1 || document.Version > CurrentVersion)
        {
            throw new InvalidDataException($"Unsupported sprite dataset version {document.Version} (this IDE reads up to {CurrentVersion}).");
        }

        var dataset = new SpriteDataset { PlatformId = document.PlatformId ?? "generic", PaletteOverridesLegacy = document.PaletteOverridesLegacy };
        foreach (var text in document.Palette ?? [])
        {
            if (!ClassicMacRgbColor.TryParse(text, out var color))
            {
                throw new InvalidDataException($"Bad palette colour '{text}'.");
            }

            dataset.Palette.Add(color);
        }

        foreach (var dto in document.Sprites ?? [])
        {
            if (dto.Width < 1 || dto.Height < 1 || dto.ColorCount < 2 || dto.ColorCount > 256 || dto.Width > 1024 || dto.Height > 1024)
            {
                throw new InvalidDataException($"Sprite '{dto.Name}' has an invalid size or colour count.");
            }

            var sprite = new DatasetSprite(dto.Name ?? "", dto.Width, dto.Height, dto.ColorMode ?? "indexed", dto.ColorCount) { Tile = dto.Tile };
            foreach (var packed in dto.Frames ?? [])
            {
                sprite.Frames.Add(Unpack(packed, sprite));
            }

            foreach (var animation in dto.Animations ?? [])
            {
                sprite.Animations.Add(new SpriteAnimation(
                    animation.Name ?? "",
                    (animation.Steps ?? []).Select(s => new SpriteAnimationStep(s.Frame, s.DurationMs)),
                    animation.Loop));
            }

            dataset.Sprites.Add(sprite);
        }

        dataset.Validate();
        return dataset;
    }

    /// <summary>Throws <see cref="InvalidDataException"/> when names, sizes, indices or animations are inconsistent.</summary>
    public void Validate()
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var sprite in Sprites)
        {
            if (string.IsNullOrWhiteSpace(sprite.Name))
            {
                throw new InvalidDataException("A sprite has no name.");
            }

            if (!names.Add(sprite.Name))
            {
                throw new InvalidDataException($"Duplicate sprite name '{sprite.Name}'.");
            }

            if (Palette.Count > 0 && Palette.Count < sprite.ColorCount)
            {
                throw new InvalidDataException($"Sprite '{sprite.Name}' uses {sprite.ColorCount} colours but the palette has {Palette.Count}.");
            }

            foreach (var frame in sprite.Frames)
            {
                if (frame.Width != sprite.Width || frame.Height != sprite.Height || frame.ColorCount != sprite.ColorCount)
                {
                    throw new InvalidDataException($"A frame of '{sprite.Name}' does not match the sprite's size or colours.");
                }
            }

            var animationNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (var animation in sprite.Animations)
            {
                if (string.IsNullOrWhiteSpace(animation.Name) || !animationNames.Add(animation.Name))
                {
                    throw new InvalidDataException($"Sprite '{sprite.Name}' has an unnamed or duplicate animation.");
                }

                foreach (var step in animation.Steps)
                {
                    if (step.Frame < 0 || step.Frame >= sprite.Frames.Count)
                    {
                        throw new InvalidDataException($"Animation '{animation.Name}' of '{sprite.Name}' uses missing frame {step.Frame}.");
                    }

                    if (step.DurationMs <= 0)
                    {
                        throw new InvalidDataException($"Animation '{animation.Name}' of '{sprite.Name}' has a non-positive duration.");
                    }
                }
            }
        }
    }

    private static string Pack(IndexedBitmap frame)
    {
        var bytes = new byte[frame.Width * frame.Height];
        for (var y = 0; y < frame.Height; y++)
        {
            for (var x = 0; x < frame.Width; x++)
            {
                bytes[(y * frame.Width) + x] = frame.Get(x, y);
            }
        }

        return Convert.ToBase64String(bytes);
    }

    private static IndexedBitmap Unpack(string packed, DatasetSprite sprite)
    {
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(packed ?? "");
        }
        catch (FormatException error)
        {
            throw new InvalidDataException($"Frame data of '{sprite.Name}' is not valid base64.", error);
        }

        if (bytes.Length != sprite.Width * sprite.Height)
        {
            throw new InvalidDataException($"A frame of '{sprite.Name}' has {bytes.Length} pixels, expected {sprite.Width * sprite.Height}.");
        }

        var frame = new IndexedBitmap(sprite.Width, sprite.Height, sprite.ColorCount);
        for (var i = 0; i < bytes.Length; i++)
        {
            if (bytes[i] >= sprite.ColorCount)
            {
                throw new InvalidDataException($"A frame of '{sprite.Name}' uses colour {bytes[i]} beyond its {sprite.ColorCount} colours.");
            }

            frame.Set(i % sprite.Width, i / sprite.Width, bytes[i]);
        }

        return frame;
    }

    private sealed record StepDto(int Frame, int DurationMs);

    private sealed record AnimationDto(string? Name, bool Loop, List<StepDto>? Steps);

    private sealed record SpriteDto(string? Name, int Width, int Height, string? ColorMode, int ColorCount, List<string>? Frames, List<AnimationDto>? Animations,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] TileProperties? Tile);

    private sealed record Document(int Version, string? PlatformId, List<string>? Palette, List<SpriteDto>? Sprites,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool PaletteOverridesLegacy);
}
