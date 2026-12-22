using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

public partial class MainWindow
{
    private static readonly (string Id, string Title)[] EditorTitles =
    [
        (EditorIds.Designer, "Widget designer (menus and dialogs)"),
        (EditorIds.Flow, "Flow"),
        (EditorIds.Sprites, "Sprites"),
        (EditorIds.Tiles, "Tiles"),
        (EditorIds.Palette, "Palette"),
        (EditorIds.Data, "Data tables"),
        (EditorIds.Animation, "Animation"),
        (EditorIds.Entities, "Entities (real-time actors)"),
        (EditorIds.Sound, "Sound"),
        (EditorIds.Hex, "Map strategy"),
        (EditorIds.Rules, "Rules (puzzle, board, cards)"),
        (EditorIds.Scene, "Scenes (adventure)"),
        (EditorIds.Track, "Track (racing)"),
        (EditorIds.Charset, "Charset (character graphics)"),
        (EditorIds.Tests, "Tests (game control scripts)"),
    ];

    /// <summary>
    /// Window > Editors: lists every editor; a check box shows or hides it for this project. Editors the platform
    /// cannot do are disabled, so a project never offers a tool that does not apply to it.
    /// </summary>
    private void RefreshEditorsMenu()
    {
        EditorsMenuItem.Items.Clear();
        var capable = EditorLayouts.Capabilities(_platform.Id);
        var folder = ProjectFolder;
        foreach (var (id, title) in EditorTitles)
        {
            var item = new MenuItem
            {
                Header = title,
                IsCheckable = true,
                IsChecked = _editorLayout.Has(id),
                IsEnabled = folder is not null && capable.Has(id),
            };
            var editorId = id;
            item.Click += (_, _) => ToggleEditor(editorId, item.IsChecked);
            EditorsMenuItem.Items.Add(item);
        }
    }

    private void ToggleEditor(string editorId, bool visible)
    {
        if (ProjectFolder is not { } folder)
        {
            return;
        }

        var source = _platform.SourceFolderName;
        var kind = EditorLayouts.KindOf(folder, source);
        var defaults = EditorLayouts.Defaults(_platform.Id, kind, GameProfile.Detect(folder, source));
        EditorPrefs.Load(folder).With(editorId, visible, defaults.Has(editorId)).Save(folder);
        ApplyPlatformEditors();
        StatusText.Text = $"{(visible ? "Showing" : "Hiding")} the {editorId} editor for this project.";
        if (editorId == EditorIds.Tests && visible) ShowGameTests();
    }
}
