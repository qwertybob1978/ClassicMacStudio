using System.IO;
using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>
/// The Scene tab: graphic adventure rooms with hotspots (drag on the screen to draw one), the inventory, the exits between
/// rooms, a playthrough check that every room and item can be reached, and C table export.
/// </summary>
public partial class MainWindow
{
    private SceneDocument _sceneDocument = SceneDocument.Sample();
    private TabItem? _sceneTab;
    private SceneCanvasControl? _sceneCanvas;
    private ComboBox? _sceneBox;
    private TextBox? _sceneName;
    private TextBox? _sceneJson;
    private TextBlock? _sceneStatus;
    private ListBox? _scenePlaythrough;
    private readonly Dictionary<string, TextBox> _sceneFields = [];
    private bool _sceneUpdating;

    private void InitializeSceneEditor()
    {
        _sceneCanvas = new SceneCanvasControl();
        _sceneBox = new ComboBox { MinWidth = 120, Margin = new Thickness(4) };
        _sceneName = new TextBox { Text = _sceneDocument.Name, Width = 100, Margin = new Thickness(4) };
        _sceneJson = GameJsonBox();
        _sceneStatus = GameStatus();
        _scenePlaythrough = new ListBox { Height = 80, Margin = new Thickness(4) };

        var toolbar = new WrapPanel { Margin = new Thickness(4) };
        foreach (UIElement element in new UIElement[]
        {
            _sceneName, _sceneBox,
            GameButton("New scene", (_, _) =>
            {
                var scene = new Scene { Name = SceneNextName("room", _sceneDocument.Scenes.Select(s => s.Name)) };
                _sceneDocument.Scenes.Add(scene);
                RefreshSceneEditor(scene);
            }),
            GameButton("Delete scene", (_, _) =>
            {
                if (_sceneCanvas!.Scene is { } scene && _sceneDocument.Scenes.Count > 1)
                {
                    _sceneDocument.Scenes.Remove(scene);
                    foreach (var spot in _sceneDocument.Scenes.SelectMany(s => s.Hotspots).Where(h => h.Goto == scene.Name)) spot.Goto = string.Empty;
                    if (_sceneDocument.Start == scene.Name) _sceneDocument.Start = _sceneDocument.Scenes[0].Name;
                    RefreshSceneEditor(null);
                }
            }),
            GameButton("Make start", (_, _) => { if (_sceneCanvas!.Scene is { } scene) { _sceneDocument.Start = scene.Name; SceneEdited(); } }),
            GameButton("Delete hotspot", (_, _) =>
            {
                if (_sceneCanvas!.Scene is { } scene && _sceneCanvas.Selected is { } spot)
                {
                    scene.Hotspots.Remove(spot);
                    _sceneCanvas.Selected = null;
                    SceneShowSelection();
                    SceneEdited();
                }
            }),
            GameButton("Playthrough check", (_, _) => ScenePlaythrough()),
            GameButton("Save", (_, _) => SceneSave()),
            GameButton("Load", (_, _) => SceneLoad()),
            GameButton("Export C", (_, _) => SceneExport()),
            _sceneStatus,
        })
        {
            toolbar.Children.Add(element);
        }

        _sceneBox.SelectionChanged += (_, _) =>
        {
            if (_sceneUpdating) return;
            _sceneCanvas.Scene = _sceneBox.SelectedItem as Scene;
            _sceneCanvas.Selected = null;
            SceneShowSelection();
            _sceneCanvas.InvalidateVisual();
        };
        _sceneCanvas.Edited += (_, _) => { SceneShowSelection(); SceneEdited(); };
        _sceneCanvas.SelectionChanged += (_, _) => SceneShowSelection();

        var form = new StackPanel { Margin = new Thickness(4) };
        form.Children.Add(new TextBlock { Text = "Selected hotspot (drag on the screen to draw a new one)", Margin = new Thickness(4) });
        foreach (var field in new[] { "Name", "Look", "Use", "Take", "Needs", "Goto" })
        {
            var box = new TextBox { Margin = new Thickness(4, 1, 4, 1), Width = 230 };
            box.LostFocus += (_, _) => SceneApplyFields();
            _sceneFields[field] = box;
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock { Text = field, Width = 46, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(box);
            form.Children.Add(row);
        }

        form.Children.Add(new TextBlock { Text = "Take = item picked up, Needs = item that must be held, Goto = scene it leads to. Items are listed in the JSON.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4), Width = 330 });

        var apply = GameButton("Apply JSON", (_, _) =>
        {
            try { LoadSceneDocument(SceneDocument.FromJson(_sceneJson!.Text)); _sceneStatus!.Text = "Applied."; }
            catch (InvalidDataException error) { _sceneStatus!.Text = error.Message; }
        });
        var jsonSide = GameSidePanel("Items, screen size and all scenes (JSON)", _sceneJson, apply);
        var side = new DockPanel { Width = 360 };
        DockPanel.SetDock(form, Dock.Top);
        side.Children.Add(form);
        DockPanel.SetDock(_scenePlaythrough, Dock.Bottom);
        side.Children.Add(_scenePlaythrough);
        side.Children.Add(jsonSide);
        DockPanel.SetDock(side, Dock.Right);

        var layout = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        layout.Children.Add(toolbar);
        layout.Children.Add(side);
        layout.Children.Add(new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new Border { Margin = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Child = _sceneCanvas },
        });

        _sceneTab = new TabItem { Header = "Scenes", Content = layout };
        WorkspaceTabs.Items.Add(_sceneTab);
        LoadSceneDocument(_sceneDocument);
    }

    private static string SceneNextName(string stem, IEnumerable<string> existing)
    {
        var used = existing.ToHashSet();
        for (var i = 1; ; i++)
        {
            if (!used.Contains(stem + i)) return stem + i;
        }
    }

    private void LoadSceneDocument(SceneDocument document)
    {
        _sceneDocument = document;
        _sceneCanvas!.Document = document;
        RefreshSceneEditor(document.Scenes.FirstOrDefault(scene => scene.Name == document.Start) ?? document.Scenes.FirstOrDefault());
    }

    private void RefreshSceneEditor(Scene? selected)
    {
        _sceneUpdating = true;
        _sceneName!.Text = _sceneDocument.Name;
        _sceneBox!.ItemsSource = null;
        _sceneBox.ItemsSource = _sceneDocument.Scenes;
        _sceneBox.DisplayMemberPath = "Name";
        selected ??= _sceneDocument.Scenes.FirstOrDefault();
        _sceneBox.SelectedItem = selected;
        _sceneCanvas!.Scene = selected;
        _sceneCanvas.Selected = null;
        _sceneUpdating = false;
        SceneShowSelection();
        _sceneJson!.Text = _sceneDocument.ToJson();
        _sceneCanvas.InvalidateMeasure();
        _sceneCanvas.InvalidateVisual();
    }

    private void SceneShowSelection()
    {
        var spot = _sceneCanvas!.Selected;
        _sceneUpdating = true;
        foreach (var (field, box) in _sceneFields)
        {
            box.IsEnabled = spot is not null;
            box.Text = spot is null ? string.Empty : field switch
            {
                "Name" => spot.Name,
                "Look" => spot.Look,
                "Use" => spot.Use,
                "Take" => spot.Take,
                "Needs" => spot.Needs,
                _ => spot.Goto,
            };
        }

        _sceneUpdating = false;
    }

    private void SceneApplyFields()
    {
        if (_sceneUpdating || _sceneCanvas!.Selected is not { } spot)
        {
            return;
        }

        spot.Name = _sceneFields["Name"].Text;
        spot.Look = _sceneFields["Look"].Text;
        spot.Use = _sceneFields["Use"].Text;
        spot.Take = _sceneFields["Take"].Text;
        spot.Needs = _sceneFields["Needs"].Text;
        spot.Goto = _sceneFields["Goto"].Text;
        SceneEdited();
    }

    private void SceneEdited()
    {
        _sceneJson!.Text = _sceneDocument.ToJson();
        var problems = _sceneDocument.Validate();
        _sceneStatus!.Text = problems.Count == 0 ? "Valid." : problems[0] + (problems.Count > 1 ? $" (+{problems.Count - 1} more)" : string.Empty);
        _sceneCanvas!.InvalidateVisual();
    }

    private void ScenePlaythrough()
    {
        _sceneDocument.Name = GameAssetName(_sceneName!.Text, _sceneDocument.Name);
        var problems = _sceneDocument.Validate();
        if (problems.Count > 0)
        {
            _scenePlaythrough!.ItemsSource = problems;
            _sceneStatus!.Text = "Fix the problems first.";
            return;
        }

        var report = _sceneDocument.Playthrough();
        var lines = report.UnreachableScenes.Select(name => "Scene never reached: " + name)
            .Concat(report.UnobtainableItems.Select(name => "Item can never be obtained: " + name))
            .Concat(report.DeadHotspots.Select(name => "Hotspot can never be used: " + name)).ToList();
        if (lines.Count == 0) lines.Add("Every scene can be entered, every item obtained and every action used.");
        _scenePlaythrough!.ItemsSource = lines;
        _sceneStatus!.Text = report.IsPlayable ? "Playable." : "Not fully playable.";
    }

    private string? ScenePath(string extension)
    {
        _sceneDocument.Name = GameAssetName(_sceneName!.Text, "adventure1");
        return GameAssetPath(_sceneDocument.Name + extension, _sceneStatus!);
    }

    private void SceneSave()
    {
        if (ScenePath(SceneDocument.FileExtension) is { } path)
        {
            _sceneDocument.Save(path);
            _sceneStatus!.Text = "Saved " + Path.GetFileName(path);
            RefreshProjectTree();
        }
    }

    private void SceneLoad()
    {
        if (ScenePath(SceneDocument.FileExtension) is { } path)
        {
            OpenSceneDocument(path);
        }
    }

    private void OpenSceneDocument(string path)
    {
        LoadSceneDocument(SceneDocument.FromJson(ReadWorkspaceAsset(path, EditorIds.Scene)));
        TrackWorkspaceAsset(path, EditorIds.Scene, () => _sceneDocument.ToJson());
        WorkspaceTabs.SelectedItem = _sceneTab;
        _sceneStatus!.Text = "Loaded " + Path.GetFileName(path);
    }

    private void SceneExport()
    {
        if (ScenePath(".scene.h") is not { } path)
        {
            return;
        }

        try
        {
            if (_sceneDocument.Name == "hcm_rooms" && _projectFilePath is not null)
            {
                var source = Path.Combine(Path.GetDirectoryName(_projectFilePath)!, ProjectSourceFolder);
                if (File.Exists(Path.Combine(source, "hcm_engine.h"))) path = Path.Combine(source, "hcm_rooms.scene.h");
            }
            File.WriteAllText(path, _sceneDocument.ToC(AssetPlatformId));
            _sceneStatus!.Text = "Exported " + Path.GetFileName(path);
            RefreshProjectTree();
        }
        catch (ArgumentException error)
        {
            _sceneStatus!.Text = error.Message;
        }
    }
}
