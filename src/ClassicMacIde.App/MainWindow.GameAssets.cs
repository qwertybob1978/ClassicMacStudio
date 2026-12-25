using System.IO;
using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>Helpers shared by the Rules, Scene, Track and Charset tabs: toolbar parts, asset paths and opening asset files.</summary>
public partial class MainWindow
{
    private void InitializeGameEditors()
    {
        InitializeRulesEditor();
        InitializeSceneEditor();
        InitializeTrackEditor();
        InitializeLevelEditor();
        InitializeMarsEditors();
        InitializeCharsetEditor();
        InitializeMeshEditor();
        InitializeGeneratorEditor();
        InitializeConfigEditor();
        InitializeTerrainEditor();
        InitializeSplitScreenEditor();
        InitializeManualEditor();
    }

    private void ApplyGameEditorTabs(EditorLayout layout)
    {
        RefreshAssetEditorProject();
        ApplyCharsetEditor();
        if (_rulesTab is not null) _rulesTab.Visibility = layout.Rules ? Visibility.Visible : Visibility.Collapsed;
        if (_sceneTab is not null) _sceneTab.Visibility = layout.Scene ? Visibility.Visible : Visibility.Collapsed;
        if (_levelTab is not null) _levelTab.Visibility = Show(layout.Level);
        if (_techTab is not null) _techTab.Visibility = Show(layout.Tech);
        if (_unitTab is not null) _unitTab.Visibility = Show(layout.Unit);
        if (_terrainTab is not null) _terrainTab.Visibility = Show(layout.Terrain);
        if (_splitTab is not null) _splitTab.Visibility = Show(layout.Split);
        if (_manualTab is not null) _manualTab.Visibility = Show(layout.Manual);
        if (_trackTab is not null) _trackTab.Visibility = layout.Track ? Visibility.Visible : Visibility.Collapsed;
        if (_charsetTab is not null) _charsetTab.Visibility = layout.Charset ? Visibility.Visible : Visibility.Collapsed;
        if (_meshTab is not null) _meshTab.Visibility = layout.Mesh ? Visibility.Visible : Visibility.Collapsed;
        if (_generatorTab is not null) _generatorTab.Visibility = layout.Generator ? Visibility.Visible : Visibility.Collapsed;
        if (_configTab is not null) _configTab.Visibility = layout.Config ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Selects the editor tab with this header (used by the smoke test's screenshots).</summary>
    internal void SelectWorkspaceTab(string header)
    {
        if (WorkspaceTabs.Items.OfType<TabItem>().FirstOrDefault(tab => tab.Visibility == Visibility.Visible && Equals(tab.Header, header)) is { } found)
        {
            WorkspaceTabs.SelectedItem = found;
        }
    }

    private static Button GameButton(string text, RoutedEventHandler handler)
    {
        var button = new Button { Content = text, Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2) };
        button.Click += handler;
        return button;
    }

    private static TextBlock GameStatus()
    {
        var status = new TextBlock { Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 520 };
        status.SetResourceReference(TextBlock.ForegroundProperty, "Theme.MutedText");
        return status;
    }

    private static TextBox GameJsonBox() => new()
    {
        AcceptsReturn = true,
        AcceptsTab = true,
        FontFamily = new System.Windows.Media.FontFamily("Consolas"),
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        Width = 340,
    };

    private static DockPanel GameSidePanel(string title, TextBox json, Button apply)
    {
        var side = new DockPanel { Margin = new Thickness(4) };
        var heading = new TextBlock { Text = title, Margin = new Thickness(4) };
        DockPanel.SetDock(heading, Dock.Top);
        side.Children.Add(heading);
        DockPanel.SetDock(apply, Dock.Bottom);
        side.Children.Add(apply);
        side.Children.Add(json);
        return side;
    }

    private static string GameAssetName(string text, string fallback) =>
        System.Text.RegularExpressions.Regex.IsMatch(text, "^[A-Za-z_][A-Za-z0-9_]*$") ? text : fallback;

    /// <summary>The path for an asset file in the project's workspace (its kind's folder is created when the workspace has one).</summary>
    private string? GameAssetPath(string fileName, TextBlock status)
    {
        if (AssetsDirectory is not { } directory)
        {
            status.Text = "Open or save a project first; assets are stored beside it.";
            return null;
        }

        Directory.CreateDirectory(directory);
        return GameWorkspace.EnsureAssetPath(directory, fileName);
    }

    /// <summary>Opens a game asset file in its editor tab; false when the extension has no editor here.</summary>
    private bool OpenGameAsset(string path)
    {
        try
        {
            if (path.EndsWith(".tiles.json", StringComparison.OrdinalIgnoreCase))
            {
                LoadTiles(path);
                if (!_readingWorkspace) WorkspaceTabs.SelectedItem = _tilesTab;
                return true;
            }
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".cmdata": OpenDataAsset(path); return true;
                case ".cmsprites": OpenSpriteDataset(path); return true;
                case ".cmspal": OpenPaletteAsset(path); return true;
                case ".cmanim": OpenAnimationAsset(path); return true;
                case ".cments": OpenEntityAsset(path); return true;
                case ".cmsound": OpenSoundAsset(path); return true;
                case ".cmrules": OpenRulesPack(path); return true;
                case ".cmscene": OpenSceneDocument(path); return true;
                case LevelDocument.FileExtension: OpenLevel(path); return true;
                case TechDocument.FileExtension: OpenTech(path); return true;
                case UnitDocument.FileExtension: OpenUnit(path); return true;
                case ".cmtrack": OpenTrackDocument(path); return true;
                case ".cmchars": OpenCharset(path); return true;
                case TerrainDocument.FileExtension: OpenTerrain(path); return true;
                case SplitScreenDocument.FileExtension: OpenSplitScreen(path); return true;
                case ManualDocument.FileExtension: OpenManual(path); return true;
                case MeshDocument.FileExtension: OpenMesh(path); return true;
                case GeneratorDocument.FileExtension: OpenGenerator(path); return true;
                case ConfigDocument.FileExtension: OpenConfig(path); return true;
                case ".cmmap": OpenGeneratedMap(path); return true;
                default: return false;
            }
        }
        catch (Exception error) when (!_readingWorkspace && AssetFileError(error))
        {
            StatusText.Text = "Could not open " + Path.GetFileName(path) + ": " + error.Message;
            return true;
        }
    }

    internal bool OpenGameAssetForSmoke(string path) => OpenGameAsset(path);
}
