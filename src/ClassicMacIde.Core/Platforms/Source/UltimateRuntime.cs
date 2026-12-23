namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The runtime modules of the Commodore 64 Ultimate (cc65 C): CPU turbo, REU, cartridge banks, overlays and frame pacing. They
/// are embedded in the IDE and copied into every <c>c64u</c> project's <c>src</c> folder. Only the modules a program includes
/// are compiled (see <see cref="Toolchains.SourceBuildPlan"/>), so a game that does not use them pays nothing.
/// </summary>
public static class UltimateRuntime
{
    /// <summary>The module names; each has a header and a source file.</summary>
    public static IReadOnlyList<string> Modules { get; } =
        ["u64_detect", "u64_turbo", "u64_reu", "u64_bank", "u64_overlay", "u64_frame"];

    /// <summary>The modules a module needs (its source calls into them).</summary>
    public static IReadOnlyList<string> Dependencies(string module) => module switch
    {
        "u64_overlay" => ["u64_reu", "u64_bank"],
        _ => [],
    };

    /// <summary>Every header and source file of the runtime by file name.</summary>
    public static IReadOnlyDictionary<string, string> Files()
    {
        var files = new Dictionary<string, string>();
        foreach (var module in Modules)
        {
            files[module + ".h"] = Read(module + ".h");
            files[module + ".c"] = Read(module + ".c");
        }

        return files;
    }

    /// <summary>The text of one runtime file (for example <c>u64_turbo.c</c>).</summary>
    public static string Read(string fileName)
    {
        using var stream = typeof(UltimateRuntime).Assembly.GetManifestResourceStream("ClassicMacIde.Ultimate." + fileName)
            ?? throw new InvalidOperationException($"Missing Ultimate runtime resource '{fileName}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// The sources to compile: every non-runtime source, plus the runtime modules whose header a compiled source includes
    /// (directly or through another module). A runtime source nobody includes is left out of the link.
    /// </summary>
    public static IReadOnlyList<string> SelectSources(IReadOnlyList<string> sources, Func<string, string> readText)
    {
        bool IsRuntime(string path) => Modules.Contains(Path.GetFileNameWithoutExtension(path), StringComparer.Ordinal) &&
                                       path.EndsWith(".c", StringComparison.OrdinalIgnoreCase);
        var chosen = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>();
        foreach (var source in sources.Where(path => !IsRuntime(path)))
        {
            Enqueue(readText(source));
        }

        while (queue.Count > 0)
        {
            var module = queue.Dequeue();
            foreach (var dependency in Dependencies(module))
            {
                Add(dependency);
            }
        }

        return [.. sources.Where(path => !IsRuntime(path) || chosen.Contains(Path.GetFileNameWithoutExtension(path)))];

        void Enqueue(string text)
        {
            foreach (var module in Modules.Where(name => text.Contains("\"" + name + ".h\"", StringComparison.Ordinal)))
            {
                Add(module);
            }
        }

        void Add(string module)
        {
            if (chosen.Add(module))
            {
                queue.Enqueue(module);
            }
        }
    }
}
