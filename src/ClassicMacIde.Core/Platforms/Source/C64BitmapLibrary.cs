namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The bitmap graphics C library of the C64, C64 Ultimate and C128 40 column screen
/// (<c>platforms/c64/c64gfx</c>), with the raster split it is built on. RetroBASIC's graphics statements use it
/// through <c>retro_graphics.c</c>; C programs add the files of <see cref="Files"/> to their sources.
/// </summary>
public static class C64BitmapLibrary
{
    /// <summary>A project with this file gets the screen memory kept free at link time.</summary>
    public const string MarkerFile = "c64gfx.c";

    /// <summary>cl65 options: program, data and C stack end below the screen matrix at $8C00.</summary>
    public static IReadOnlyList<string> LinkDefines { get; } = ["-Wl", "-D,__HIMEM__=0x8C00,-D,__STACKSIZE__=0x0400"];

    private static readonly string[] LibraryFiles = ["c64gfx.h", MarkerFile];

    public static string Read(string fileName)
    {
        using var stream = typeof(C64BitmapLibrary).Assembly.GetManifestResourceStream("c64gfx/" + fileName)
            ?? throw new InvalidOperationException($"Missing graphics resource '{fileName}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>The graphics library and the split screen library under it.</summary>
    public static Dictionary<string, string> Files()
    {
        var files = LibraryFiles.ToDictionary(name => name, Read);
        foreach (var name in SplitScreenProject.LibraryFiles) files[name] = SplitScreenProject.Library(name);
        return files;
    }
}
