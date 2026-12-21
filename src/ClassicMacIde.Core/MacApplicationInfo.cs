using System.Text;
using System.Text.RegularExpressions;

namespace ClassicMacIde.Core;

/// <summary>
/// Finder identity and process settings of the generated application:
/// creator code, version (<c>vers</c>), memory partition and flags (<c>SIZE</c>),
/// and an optional Finder icon (BNDL/FREF/ICN#).
/// </summary>
public sealed partial record MacApplicationInfo
{
    public const string NoCreator = "????";

    /// <summary>Four-character creator code. <c>????</c> means none.</summary>
    public string CreatorCode { get; init; } = NoCreator;

    /// <summary>Version as <c>major[.minor[.bugfix]]</c>, for example <c>1.2.3</c>.</summary>
    public string Version { get; init; } = "1.0";

    /// <summary>Text shown after the version in Get Info (printable ASCII).</summary>
    public string VersionNote { get; init; } = string.Empty;

    /// <summary>Preferred memory partition in KB (MultiFinder).</summary>
    public int PreferredMemoryKb { get; init; } = 256;

    /// <summary>Minimum memory partition in KB.</summary>
    public int MinimumMemoryKb { get; init; } = 256;

    public bool CanRunInBackground { get; init; } = true;

    public bool Is32BitClean { get; init; } = true;

    /// <summary>Emit a BNDL, FREF and a default ICN# so the Finder shows an icon.</summary>
    public bool IncludeFinderIcon { get; init; }

    /// <summary>The settings used when a project has none (matches the original output).</summary>
    public static MacApplicationInfo Default { get; } = new();

    /// <summary>Throws <see cref="ArgumentException"/> for any invalid value.</summary>
    public void Validate()
    {
        if (CreatorCode is null || CreatorCode.Length != 4 ||
            CreatorCode.Any(c => c < 0x20 || c > 0x7E || c is '"' or '\'' or '\\'))
        {
            throw new ArgumentException(
                "Creator code must be exactly four printable ASCII characters, without quotes or backslashes.");
        }

        if (CreatorCode != NoCreator && CreatorCode.All(c => !char.IsLetter(c) || char.IsLower(c)) &&
            CreatorCode.Any(char.IsLetter))
        {
            throw new ArgumentException(
                "Creator codes made only of lowercase letters are reserved by Apple; use at least one uppercase letter, digit or symbol.");
        }

        if (!VersionPattern().IsMatch(Version ?? string.Empty))
        {
            throw new ArgumentException(
                "Version must look like 1, 1.2 or 1.2.3 (major 0-99, minor and bugfix 0-9).");
        }

        if (VersionNote is null || VersionNote.Length > 200 ||
            VersionNote.Any(c => c < 0x20 || c > 0x7E))
        {
            throw new ArgumentException(
                "Version note must be printable ASCII and at most 200 characters.");
        }

        if (PreferredMemoryKb is < 32 or > 32768 || MinimumMemoryKb is < 32 or > 32768)
        {
            throw new ArgumentException("Memory partitions must be between 32 and 32768 KB.");
        }

        if (MinimumMemoryKb > PreferredMemoryKb)
        {
            throw new ArgumentException(
                "The minimum memory partition cannot exceed the preferred partition.");
        }

        if (IncludeFinderIcon && CreatorCode == NoCreator)
        {
            throw new ArgumentException(
                "A Finder icon needs a specific creator code (not ????).");
        }
    }

    /// <summary>Returns the BCD bytes of the <c>vers</c> resource: major, then minor and bugfix nibbles.</summary>
    public (int Major, int MinorBugfix) VersionBcd()
    {
        var match = VersionPattern().Match(Version);
        if (!match.Success)
        {
            throw new InvalidOperationException("Invalid version; call Validate() first.");
        }

        var major = int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var minor = match.Groups[2].Success ? int.Parse(match.Groups[2].Value) : 0;
        var bugfix = match.Groups[3].Success ? int.Parse(match.Groups[3].Value) : 0;
        // BCD: decimal digits stored as hex nibbles.
        return (((major / 10) << 4) | (major % 10), (minor << 4) | bugfix);
    }

    [GeneratedRegex(@"^(\d{1,2})(?:\.(\d))?(?:\.(\d))?$")]
    private static partial Regex VersionPattern();

    /// <summary>Appends the SIZE resource for this configuration.</summary>
    internal void AppendSizeResource(StringBuilder resources)
    {
        resources.AppendLine("resource 'SIZE' (-1) {");
        resources.AppendLine("    reserved,");
        resources.AppendLine("    acceptSuspendResumeEvents,");
        resources.AppendLine("    reserved,");
        resources.AppendLine(CanRunInBackground ? "    canBackground," : "    cannotBackground,");
        resources.AppendLine("    doesActivateOnFGSwitch,");
        resources.AppendLine("    backgroundAndForeground,");
        resources.AppendLine("    dontGetFrontClicks,");
        resources.AppendLine("    ignoreChildDiedEvents,");
        resources.AppendLine(Is32BitClean ? "    is32BitCompatible," : "    not32BitCompatible,");
        resources.AppendLine("    notHighLevelEventAware,");
        resources.AppendLine("    onlyLocalHLEvents,");
        resources.AppendLine("    notStationeryAware,");
        resources.AppendLine("    dontUseTextEditServices,");
        resources.AppendLine("    reserved,");
        resources.AppendLine("    reserved,");
        resources.AppendLine("    reserved,");
        resources.AppendLine($"    {PreferredMemoryKb} * 1024,");
        resources.AppendLine($"    {MinimumMemoryKb} * 1024");
        resources.AppendLine("};");
    }

    /// <summary>Appends vers resources and, when requested, the Finder bundle.</summary>
    internal void AppendIdentityResources(StringBuilder resources, string appName)
    {
        var (major, minorBugfix) = VersionBcd();
        var longText = VersionNote.Length == 0 ? Version : $"{Version}, {VersionNote}";
        resources.AppendLine();
        resources.AppendLine("#include \"Types.r\"");
        resources.AppendLine();
        foreach (var id in new[] { 1, 2 })
        {
            resources.AppendLine($"resource 'vers' ({id}) {{");
            resources.AppendLine(
                $"    0x{major:X2}, 0x{minorBugfix:X2}, release, 0x00, verUS, \"{Version}\", \"{longText}\"");
            resources.AppendLine("};");
        }

        if (!IncludeFinderIcon)
        {
            return;
        }

        resources.AppendLine();
        resources.AppendLine($"type '{CreatorCode}' as 'STR ';");
        resources.AppendLine($"resource '{CreatorCode}' (0, purgeable) {{ \"{appName} {Version}\" }};");
        resources.AppendLine();
        resources.AppendLine($"resource 'BNDL' (128) {{");
        resources.AppendLine($"    '{CreatorCode}', 0,");
        resources.AppendLine("    {");
        resources.AppendLine("        'ICN#', { 0, 128 },");
        resources.AppendLine("        'FREF', { 0, 128 }");
        resources.AppendLine("    }");
        resources.AppendLine("};");
        resources.AppendLine();
        resources.AppendLine("resource 'FREF' (128) { 'APPL', 0, \"\" };");
        resources.AppendLine();
        resources.AppendLine("data 'ICN#' (128) {");
        var icon = DefaultIcon.Create();
        for (var row = 0; row < 64; row++)
        {
            var bytes = string.Concat(icon.Skip(row * 4).Take(4).Select(b => b.ToString("X2")));
            resources.AppendLine($"    $\"{bytes}\"");
        }

        resources.AppendLine("};");
    }

    /// <summary>The generic 32x32 application icon (a window) and its mask.</summary>
    public static class DefaultIcon
    {
        /// <summary>Returns 128 bytes of icon followed by 128 bytes of mask.</summary>
        public static byte[] Create()
        {
            var icon = new bool[32, 32];
            var mask = new bool[32, 32];
            for (var y = 2; y <= 29; y++)
            {
                for (var x = 2; x <= 29; x++)
                {
                    mask[y, x] = true;
                    var border = y is 2 or 29 || x is 2 or 29;
                    var titleLine = y is 5 or 7 or 9 && x is >= 5 and <= 26;
                    var titleRule = y == 11 && x is >= 3 and <= 28;
                    var textLine = y is 15 or 19 or 23 && x is >= 6 and <= 25;
                    icon[y, x] = border || titleLine || titleRule || textLine;
                }
            }

            var result = new byte[256];
            for (var y = 0; y < 32; y++)
            {
                for (var x = 0; x < 32; x++)
                {
                    if (icon[y, x])
                    {
                        result[(y * 4) + (x / 8)] |= (byte)(0x80 >> (x % 8));
                    }

                    if (mask[y, x])
                    {
                        result[128 + (y * 4) + (x / 8)] |= (byte)(0x80 >> (x % 8));
                    }
                }
            }

            return result;
        }
    }
}
