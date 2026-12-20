using System.Text.Json;
using System.Text.RegularExpressions;

namespace ClassicMacIde.Core;

/// <summary>A Toolbox (or library) function found in the Retro68 headers.</summary>
public sealed record ToolboxFunction(string Name, string Signature, string? Trap);

/// <summary>
/// Reads function declarations out of Retro68's aggregate <c>Multiverse.h</c>
/// (single-line declarations such as
/// <c>pascal void ParamText(...) M68K_INLINE(0xA98B);</c>) for code
/// completion and the in-editor reference.
/// </summary>
public static partial class ToolboxIndexParser
{
    // Start of a declaration: [pascal|extern|static|inline] <return type> [*]Name(
    [GeneratedRegex(
        @"^\s*(?<quals>(?:(?:pascal|extern|static|inline)\s+)*)(?<ret>[A-Za-z_][\w ]*?[\s\*]+)(?<name>[A-Za-z_]\w*)\s*\(")]
    private static partial Regex DeclarationStart();

    [GeneratedRegex(@"^\s*M68K_INLINE\((?<trap>0x[0-9A-Fa-f]+)\)")]
    private static partial Regex InlineTrap();

    [GeneratedRegex(@"enum\s*\{\s*_(?<name>\w+)\s*=\s*(?<trap>0x[0-9A-Fa-f]+)\s*\}\s*;")]
    private static partial Regex TrapEnum();

    private static readonly HashSet<string> NotFunctions =
        new(StringComparer.Ordinal) { "if", "while", "for", "switch", "return", "sizeof", "defined", "typedef", "define" };

    public static IReadOnlyList<ToolboxFunction> Parse(string headerText)
    {
        ArgumentNullException.ThrowIfNull(headerText);
        var traps = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match match in TrapEnum().Matches(headerText))
        {
            traps[match.Groups["name"].Value] = match.Groups["trap"].Value.ToUpperInvariant().Replace("0X", "0x");
        }

        var result = new Dictionary<string, ToolboxFunction>(StringComparer.Ordinal);
        foreach (var rawLine in headerText.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            if (line.Length is < 8 or > 400 || line.StartsWith('#') || line.StartsWith("typedef", StringComparison.Ordinal))
            {
                continue;
            }

            var start = DeclarationStart().Match(line);
            if (!start.Success)
            {
                continue;
            }

            var name = start.Groups["name"].Value;
            if (NotFunctions.Contains(name) || name.StartsWith('_'))
            {
                continue;
            }

            // Balanced scan for the closing parenthesis (arguments may contain
            // function-pointer parentheses).
            var open = start.Index + start.Length - 1;
            var depth = 0;
            var close = -1;
            for (var i = open; i < line.Length; i++)
            {
                if (line[i] == '(')
                {
                    depth++;
                }
                else if (line[i] == ')' && --depth == 0)
                {
                    close = i;
                    break;
                }
            }

            if (close < 0)
            {
                continue;
            }

            var rest = line[(close + 1)..];
            var inline = InlineTrap().Match(rest);
            var tail = inline.Success ? rest[inline.Length..] : rest;
            if (tail.Trim().TrimEnd(';').Trim().Length > 0 && !tail.TrimStart().StartsWith(';'))
            {
                // Something other than the end of the declaration follows (an
                // expression or a definition), so this is not a prototype.
                if (!tail.TrimStart().StartsWith("M68K_", StringComparison.Ordinal) &&
                    !tail.Contains(';', StringComparison.Ordinal))
                {
                    continue;
                }
            }

            if (!rest.Contains(';', StringComparison.Ordinal))
            {
                continue;
            }

            var ret = Regex.Replace(start.Groups["ret"].Value.Trim(), @"\s+", " ");
            var args = Regex.Replace(line[(open + 1)..close].Trim(), @"\s+", " ");
            var signature = start.Groups["quals"].Value.Contains("pascal", StringComparison.Ordinal)
                ? $"pascal {ret} {name}({args})"
                : $"{ret} {name}({args})";
            var trap = inline.Success
                ? inline.Groups["trap"].Value.ToUpperInvariant().Replace("0X", "0x")
                : traps.GetValueOrDefault(name);
            result.TryAdd(name, new ToolboxFunction(name, signature, trap));
        }

        return result.Values.OrderBy(f => f.Name, StringComparer.Ordinal).ToArray();
    }

    /// <summary>Saves an index as JSON next to the settings file.</summary>
    public static void Save(string path, IReadOnlyList<ToolboxFunction> functions)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, JsonSerializer.Serialize(functions));
    }

    /// <summary>Loads a saved index, or null when absent or unreadable.</summary>
    public static IReadOnlyList<ToolboxFunction>? Load(string path)
    {
        try
        {
            return File.Exists(path)
                ? JsonSerializer.Deserialize<List<ToolboxFunction>>(File.ReadAllText(path))
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Returns the cached index, building it from the toolchain's
    /// <c>Multiverse.h</c> (read through WSL) the first time.
    /// </summary>
    public static async Task<IReadOnlyList<ToolboxFunction>> LoadOrBuildAsync(
        string cachePath,
        CancellationToken cancellationToken = default)
    {
        var cached = Load(cachePath);
        if (cached is { Count: > 500 })
        {
            return cached;
        }

        var (code, output) = await Retro68Tools.RunBashAsync(
            "cat \"$HOME/retro68-build/toolchain/m68k-apple-macos/include/Multiverse.h\"",
            TimeSpan.FromSeconds(60),
            cancellationToken);
        if (code != 0)
        {
            return [];
        }

        var parsed = Parse(output);
        if (parsed.Count > 500)
        {
            Save(cachePath, parsed);
        }

        return parsed;
    }
}
