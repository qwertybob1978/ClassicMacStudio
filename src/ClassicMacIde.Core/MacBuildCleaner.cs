namespace ClassicMacIde.Core;

/// <summary>Removes a project's build output.</summary>
public static class MacBuildCleaner
{
    public const string BuildDirectoryName = "build";
    private const string LegacyBuildDirectoryName = ".build";

    /// <summary>The build directory for a project file.</summary>
    public static string BuildDirectoryFor(string projectFilePath) =>
        Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(projectFilePath))!,
            BuildDirectoryName);

    /// <summary>
    /// Deletes build output directories directly inside the project folder and returns the bytes freed.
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

        var directories = new[] { BuildDirectoryName, LegacyBuildDirectoryName }
            .Select(name => new DirectoryInfo(Path.Combine(projectDirectory, name)))
            .Where(directory => directory.Exists)
            .ToArray();
        foreach (var directory in directories)
        {
            if (directory.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                throw new InvalidOperationException($"Refusing to delete '{directory.FullName}'.");
            }
        }

        var bytes = 0L;
        foreach (var directory in directories)
        {
            bytes += directory.EnumerateFiles("*", SearchOption.AllDirectories).Sum(file => file.Length);
            directory.Delete(recursive: true);
        }
        return bytes;
    }
}
