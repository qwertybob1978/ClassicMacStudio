namespace ClassicMacIde.Core.Platforms.Dos;

/// <summary>
/// The opt-in "Extended PC" package of a DOS project: a C API (<c>xpc.h</c>) for the PicoMEM ISA card and for LIM
/// expanded memory. Enabling copies the library sources into the project's <c>extended</c> folder, where the user's
/// code can include them and <c>platforms/dos/runtime/build.bat</c> compiles and links them.
/// </summary>
public static class DosExtendedPackage
{
    public const string FolderName = "extended";

    /// <summary>The package files, embedded from <c>platforms/dos/runtime/extended</c>.</summary>
    public static IReadOnlyList<string> FileNames { get; } = ["xpc.h", "xpc_hw.h", "xpc_hw.c", "xpc_card.c", "xpc_ems.c"];

    /// <summary>Whether the project includes the package (the build looks for the public header).</summary>
    public static bool IsEnabled(string projectDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectDirectory);
        return File.Exists(Path.Combine(projectDirectory, FolderName, "xpc.h"));
    }

    /// <summary>Adds the package, or brings its files up to date. Returns the files written.</summary>
    public static IReadOnlyList<string> Enable(string projectDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectDirectory);
        var folder = Path.Combine(projectDirectory, FolderName);
        Directory.CreateDirectory(folder);
        var written = new List<string>();
        foreach (var name in FileNames)
        {
            if (MacProjectSourceWriter.WriteIfChanged(Path.Combine(folder, name), Read(name)))
            {
                written.Add(FolderName + "/" + name);
            }
        }

        return written;
    }

    /// <summary>The package files in the project that differ from the shipped ones (ignoring line endings).</summary>
    public static IReadOnlyList<string> ModifiedFiles(string projectDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectDirectory);
        return FileNames.Where(name =>
        {
            var path = Path.Combine(projectDirectory, FolderName, name);
            return File.Exists(path) && Normalize(File.ReadAllText(path)) != Normalize(LicenseHeader.Apply(path, Read(name)));
        }).Select(name => FolderName + "/" + name).ToArray();
    }

    /// <summary>
    /// Removes the package files (also edited ones: ask first, using <see cref="ModifiedFiles"/>). Files the user
    /// added to the folder stay.
    /// </summary>
    public static void Disable(string projectDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectDirectory);
        var folder = Path.Combine(projectDirectory, FolderName);
        if (!Directory.Exists(folder))
        {
            return;
        }

        foreach (var name in FileNames)
        {
            File.Delete(Path.Combine(folder, name));
        }

        if (!Directory.EnumerateFileSystemEntries(folder).Any())
        {
            Directory.Delete(folder);
        }
    }

    private static string Normalize(string text) => text.Replace("\r\n", "\n");

    private static string Read(string name)
    {
        using var stream = typeof(DosExtendedPackage).Assembly.GetManifestResourceStream("ClassicMacIde.Extended." + name)
            ?? throw new InvalidOperationException($"The extended PC file '{name}' is missing from the build.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
