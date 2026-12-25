using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

public partial class MainWindow
{
    /// <summary>
    /// Window > Editors: lists every editor; a check box shows or hides it for this project. Editors the platform
    /// cannot do are disabled, so a project never offers a tool that does not apply to it.
    /// </summary>
    private void RefreshEditorsMenu()
    {
        EditorsMenuItem.Items.Clear();
        var capable = EditorLayouts.Capabilities(_platform.Id, AssetHardwareId);
        var folder = ProjectFolder;
        var kind = CurrentProjectKind;
        foreach (var id in IdeWindows.EditorIdsInMenu)
        {
            var title = IdeWindows.Title(id);
            var item = new MenuItem
            {
                Header = title,
                IsCheckable = true,
                IsChecked = _editorLayout.Has(id),
                IsEnabled = folder is not null && capable.Has(id) &&
                    EditorLayouts.AppliesToKind(id, kind),
            };
            var editorId = id;
            item.Click += (_, _) => ToggleEditor(editorId, item.IsChecked);
            EditorsMenuItem.Items.Add(item);
        }
    }

    private void ToggleEditor(string editorId, bool visible)
    {
        if (ProjectFolder is null)
        {
            return;
        }

        SetEditorsVisible([editorId], visible);
        if (editorId == EditorIds.Tests && visible) ShowGameTests();
    }

    /// <summary>Shows or hides editors for this project (remembered beside it) and brings the arrangement in line, once.</summary>
    private void SetEditorsVisible(IEnumerable<string> editorIds, bool visible)
    {
        if (ProjectFolder is not { } folder)
        {
            return;
        }

        var source = ProjectSourceFolder;
        var kind = CurrentProjectKind;
        var defaults = EditorLayouts.Defaults(_platform.Id, kind, GameProfile.Detect(folder, source), AssetHardwareId);
        var fromFiles = EditorLayouts.ProjectEditors(folder);
        var prefs = EditorPrefs.Load(folder);
        var ids = editorIds.ToArray();
        foreach (var id in ids)
        {
            prefs = prefs.With(id, visible, defaults.Has(id) || fromFiles.Contains(id));
        }

        prefs.Save(folder);
        ApplyPlatformEditors();
        StatusText.Text = ids.Length == 1
            ? $"{(visible ? "Showing" : "Hiding")} the {ids[0]} editor for this project."
            : $"{(visible ? "Showing" : "Hiding")} {ids.Length} editors for this project.";
    }
}
