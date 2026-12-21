using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ClassicMacIde.Core;

/// <summary>How serious a memory finding is.</summary>
public enum MemoryFindingLevel
{
    Info,
    Warning,
    Error,
}

public sealed record MemoryFinding(MemoryFindingLevel Level, string Message);

/// <summary>
/// Memory use of a built application, measured from the linked ELF with the
/// Retro68 <c>size</c> tool, compared with the SIZE partition. The heap figure
/// is an estimate: the real free heap also depends on the Toolbox and what the
/// program allocates at run time.
/// </summary>
public sealed record MemoryReport(
    long TextBytes,
    long DataBytes,
    long BssBytes,
    int PreferredKb,
    int MinimumKb,
    long? ResourceForkBytes = null)
{
    /// <summary>Bytes assumed for the stack and Toolbox overhead when estimating free heap.</summary>
    public const long StackAllowanceBytes = 24 * 1024;

    /// <summary>Heap estimate below which the report warns, in bytes.</summary>
    public const long LowHeapBytes = 32 * 1024;

    public long StaticBytes => TextBytes + DataBytes + BssBytes;

    /// <summary>Estimated free heap in bytes for a partition of <paramref name="partitionKb"/> KB.</summary>
    public long EstimatedHeapBytes(int partitionKb) =>
        (partitionKb * 1024L) - StaticBytes - StackAllowanceBytes;

    private static readonly Regex BerkeleyLine = new(
        @"^\s*(?<text>\d+)\s+(?<data>\d+)\s+(?<bss>\d+)\s+\d+\s+[0-9a-fA-F]+\s+\S+",
        RegexOptions.Multiline | RegexOptions.CultureInvariant);

    /// <summary>
    /// Parses GNU <c>size</c> (Berkeley format) output:
    /// <c>text data bss dec hex filename</c>.
    /// </summary>
    public static (long Text, long Data, long Bss)? ParseSize(string? output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return null;
        }

        var match = BerkeleyLine.Match(output);
        return match.Success
            ? (long.Parse(match.Groups["text"].Value, CultureInfo.InvariantCulture),
                long.Parse(match.Groups["data"].Value, CultureInfo.InvariantCulture),
                long.Parse(match.Groups["bss"].Value, CultureInfo.InvariantCulture))
            : null;
    }

    /// <summary>Evaluates the report against the partition sizes.</summary>
    public IReadOnlyList<MemoryFinding> Evaluate()
    {
        var findings = new List<MemoryFinding>();
        var atMinimum = EstimatedHeapBytes(MinimumKb);
        var atPreferred = EstimatedHeapBytes(PreferredKb);
        if (atMinimum < 0)
        {
            findings.Add(new(
                MemoryFindingLevel.Error,
                $"The minimum partition ({MinimumKb} KB) is smaller than the code and globals plus a " +
                $"{StackAllowanceBytes / 1024} KB stack allowance; the app may not launch. Raise the minimum memory."));
        }
        else if (atMinimum < LowHeapBytes)
        {
            findings.Add(new(
                MemoryFindingLevel.Warning,
                $"Only about {atMinimum / 1024} KB of heap remain at the minimum partition ({MinimumKb} KB). " +
                "Raise the minimum memory if the app allocates much at run time."));
        }

        if (findings.Count == 0)
        {
            findings.Add(new(
                MemoryFindingLevel.Info,
                $"About {atPreferred / 1024} KB of heap remain at the preferred partition."));
        }

        return findings;
    }

    /// <summary>Formats the report as plain text for the Memory tab.</summary>
    public string Format()
    {
        var text = new StringBuilder();
        text.AppendLine("Memory report (code and globals measured from the linked program)");
        text.AppendLine();
        text.AppendLine($"  Code (text)          {TextBytes,9:N0} bytes  {TextBytes / 1024.0,7:0.0} KB");
        text.AppendLine($"  Initialized globals  {DataBytes,9:N0} bytes  {DataBytes / 1024.0,7:0.0} KB");
        text.AppendLine($"  Zeroed globals (bss) {BssBytes,9:N0} bytes  {BssBytes / 1024.0,7:0.0} KB");
        text.AppendLine($"  Total                {StaticBytes,9:N0} bytes  {StaticBytes / 1024.0,7:0.0} KB");
        if (ResourceForkBytes is { } fork)
        {
            text.AppendLine($"  Resource fork (file) {fork,9:N0} bytes  {fork / 1024.0,7:0.0} KB");
        }

        text.AppendLine();
        text.AppendLine($"  Partition (SIZE)     preferred {PreferredKb} KB, minimum {MinimumKb} KB");
        text.AppendLine(
            $"  Estimated free heap  {EstimatedHeapBytes(PreferredKb) / 1024.0:0.0} KB preferred, " +
            $"{EstimatedHeapBytes(MinimumKb) / 1024.0:0.0} KB minimum");
        text.AppendLine(
            $"  (assumes a {StackAllowanceBytes / 1024} KB allowance for the stack and Toolbox overhead)");
        text.AppendLine();
        foreach (var finding in Evaluate())
        {
            text.AppendLine($"  {finding.Level}: {finding.Message}");
        }

        return text.ToString();
    }
}
