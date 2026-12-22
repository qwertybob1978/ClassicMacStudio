namespace ClassicMacIde.Core;

/// <summary>The product was renamed from ClassicMacStudio to ClassicStudio: per-user folders of the old name are copied once.</summary>
public static class LegacyFolderMigration
{
    public const string OldName = "ClassicMacStudio";

    /// <summary>Copies <paramref name="oldFolder"/> to <paramref name="newFolder"/> when only the old one exists. Never throws; the old folder is left in place.</summary>
    public static void CopyIfNew(string oldFolder, string newFolder)
    {
        try
        {
            if (Directory.Exists(newFolder) || !Directory.Exists(oldFolder))
            {
                return;
            }

            CopyTree(oldFolder, newFolder);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static void CopyTree(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var file in Directory.EnumerateFiles(source))
        {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)), overwrite: false);
        }

        foreach (var directory in Directory.EnumerateDirectories(source))
        {
            CopyTree(directory, Path.Combine(target, Path.GetFileName(directory)));
        }
    }
}
