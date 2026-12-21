namespace ClassicMacIde.Core;

/// <summary>Removes a project's build output (<c>.build</c>) and nothing else.</summary>
public static class MacBuildCleaner
{
    public const string BuildDirectoryName = ".build";

    /// <summary>The build directory for a project file.</summary>
    public static string BuildDirectoryFor(string projectFilePath) =>
        Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(projectFilePath))!,
            BuildDirectoryName);

    /// <summary>
    /// Deletes <c>&lt;project folder&gt;\.build</c>. Returns the number of bytes freed
    /// (0 when there was nothing to clean). Refuses anything that is not a
    /// directory literally named <c>.build</c> directly inside the project folder.
    /// </summary>
    public static long Clean(string projectFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectFilePath);
        var projectDirectory = Path.GetDirectoryName(Path.GetFullPath(projectFilePath));
        if (string.IsNullOrEmpty(projectDirectory) ||
            Path.GetPathRoot(projectDirectory) == projectDirectory)
        {
            throw new InvalidOperationException("Refusing to clean outside a project folder.");
        }

        var build = new DirectoryInfo(BuildDirectoryFor(projectFilePath));
        if (!build.Exists)
        {
            return 0;
        }

        if (build.Name != BuildDirectoryName ||
            !string.Equals(
                build.Parent?.FullName.TrimEnd('\\', '/'),
                projectDirectory.TrimEnd('\\', '/'),
                StringComparison.OrdinalIgnoreCase) ||
            build.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            throw new InvalidOperationException($"Refusing to delete '{build.FullName}'.");
        }

        var bytes = build.EnumerateFiles("*", SearchOption.AllDirectories).Sum(file => file.Length);
        build.Delete(recursive: true);
        return bytes;
    }
}
