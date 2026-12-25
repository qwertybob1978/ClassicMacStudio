namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>A Java runtime, for the tools of SGDK that are Java programs (rescomp).</summary>
public sealed record JavaRuntime(string Java)
{
    public const string EnvironmentVariable = "JAVA_HOME";

    /// <summary>The configured folder, <c>.local-tools/java</c> (or a release folder in either), then the PATH.</summary>
    public static JavaRuntime? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        foreach (var folder in new[] { environment(EnvironmentVariable), ToolLookup.LocalTools(repositoryRoot, "java") })
        {
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) continue;
            var found = Directory.EnumerateDirectories(folder).Order(StringComparer.OrdinalIgnoreCase).Reverse()
                .Prepend(folder)
                .Select(candidate => Path.Combine(candidate, "bin", "java.exe"))
                .FirstOrDefault(File.Exists);
            if (found is not null) return new JavaRuntime(found);
        }

        var onPath = (environment("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(folder => Path.Combine(folder.Trim('"'), "java.exe"))
            .FirstOrDefault(File.Exists);
        return onPath is null ? null : new JavaRuntime(onPath);
    }

    public ToolCommand Run(string jar, IReadOnlyList<string> arguments, string workingDirectory) =>
        new(Java, ["-jar", jar, .. arguments], workingDirectory);
}
