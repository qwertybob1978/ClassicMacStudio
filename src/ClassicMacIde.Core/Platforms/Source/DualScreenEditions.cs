using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The dual screen editions for the Commodore 128D and 128DCR: the application on one screen, its manual on the other,
/// built as a Magic Desk 128 cartridge that needs a REU (the manual and the documents live there).
/// </summary>
public static class DualScreenEditions
{
    public const string ProfileD = "c128-native-dual-d";
    public const string ProfileDcr = "c128-native-dual-dcr";

    /// <summary>The config header; its presence tells the build to make the cartridge.</summary>
    public const string ConfigName = "dualscreen_config.h";

    public const string ManualName = "manual" + ManualDocument.FileExtension;

    public static readonly string[] GameTemplates =
    [
        PortableGameTemplate.FlipId + PortableGameTemplate.GraphicsSuffix,
        PortableGameTemplate.TwentyOneId + PortableGameTemplate.GraphicsSuffix,
        PortableGameTemplate.DepotId + PortableGameTemplate.GraphicsSuffix,
        PortableGameTemplate.HarborId + PortableGameTemplate.GraphicsSuffix,
        PortableGameTemplate.TouchlineId + PortableGameTemplate.GraphicsSuffix,
        PortableGameTemplate.VectorArenaId + PortableGameTemplate.GraphicsSuffix,
        PortableGameTemplate.PongDuelId + PortableGameTemplate.GraphicsSuffix,
        PortableGameTemplate.KilnId + PortableGameTemplate.GraphicsSuffix,
        PortableGameTemplate.ReelsId + PortableGameTemplate.GraphicsSuffix
    ];

    /// <summary>The templates that have a dual screen edition.</summary>
    public static readonly string[] Templates =
        [Apps.SpreadsheetApp.TemplateId, Apps.WordProcessorTemplate.TemplateId, .. GameTemplates];

    public static bool IsDual(string? profileId) => profileId is ProfileD or ProfileDcr;

    public static bool Offers(string templateId) => Templates.Contains(templateId, StringComparer.Ordinal);

    /// <summary>x128 options: the 80 column key down, the model's VDC memory and a 16 MB REU.</summary>
    public static IReadOnlyList<string> ViceOptions(string profileId) =>
        ["-80col", profileId == ProfileDcr ? "-VDC64KB" : "-VDC16KB", "-reu", "-reusize", "16384"];

    /// <summary>The manual screen of a template: a game draws on the VIC-II, an application on the VDC.</summary>
    public static int ManualColumns(string templateId) => PortableGameTemplate.IsGraphics(templateId) ? 80 : 40;

    public static int ManualColumnsOfConfig(string config) => config.Contains("DS_MANUAL_VDC", StringComparison.Ordinal) ? 80 : 40;

    /// <summary>The C128DCR edition with its manual on the VDC shows the manual as bitmap pages.</summary>
    public static bool HasBitmapManual(string config) => config.Contains("#define DS_BITMAP", StringComparison.Ordinal);

    public static string Library(string fileName)
    {
        using var stream = typeof(DualScreenEditions).Assembly.GetManifestResourceStream("dualscreen/" + fileName)
            ?? throw new InvalidOperationException($"Missing dual screen resource '{fileName}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Adds the library, the configuration and the template's manual to the project's sources.</summary>
    public static void Add(IDictionary<string, string> files, string templateId, string? profileId = null)
    {
        var bitmap = profileId == ProfileDcr && ManualColumns(templateId) == 80;
        files["dualscreen.h"] = Library("dualscreen.h");
        files["dualscreen.c"] = Library("dualscreen.c");
        files["u64_reu.h"] = UltimateRuntime.Read("u64_reu.h");
        files["u64_reu.c"] = UltimateRuntime.Read("u64_reu.c");
        files[ConfigName] =
            "/* The dual screen setup of this project, written by the New Project wizard. */\r\n" +
            "#ifndef DUALSCREEN_CONFIG_H\r\n#define DUALSCREEN_CONFIG_H\r\n#define DS_MANUAL_SCREEN " +
            (ManualColumns(templateId) == 80 ? "DS_MANUAL_VDC" : "DS_MANUAL_VIC") + "\r\n" +
            (ManualColumns(templateId) == 80 ? "#define DS_NO_DOCUMENTS\r\n" : "") +
            (bitmap ? "#define DS_BITMAP            /* 64 KB VDC memory: bitmap manual pages with pictures */\r\n" : "") +
            "#endif\r\n";
        files[ManualName] = Manuals.For(templateId);
        if (bitmap && Manuals.Art(templateId) is { } art) files[Assets.ManualBitmap.PictureFileName] = art;
    }

    private static class Manuals
    {
        private static string Name(string templateId) =>
            templateId == Apps.SpreadsheetApp.TemplateId ? "spreadsheet"
            : templateId == Apps.WordProcessorTemplate.TemplateId ? "word-processor"
            : PortableGameTemplate.BaseId(templateId);

        public static string For(string templateId) =>
            Read(Name(templateId) + ManualDocument.FileExtension) ?? throw new InvalidOperationException($"Missing manual for '{templateId}'.");

        /// <summary>The pictures of a manual's <c>@picture</c> lines; null when it has none.</summary>
        public static string? Art(string templateId) => Read(Name(templateId) + Assets.SpriteDataset.FileExtension);

        private static string? Read(string file)
        {
            using var stream = typeof(DualScreenEditions).Assembly.GetManifestResourceStream("dualscreen/" + file);
            if (stream is null) return null;
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
    }
}
