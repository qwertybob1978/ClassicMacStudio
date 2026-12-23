using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>
/// The Entities tab: entity types, paths, spawn waves, boss phases and patrols for a level, with a canvas to draw
/// paths, a timeline to scrub or play the deterministic simulation, and C table export.
/// </summary>
public partial class MainWindow
{
    private EntityDocument _entityDocument = EntityDocument.SampleShmup();
    private EntitySimulator? _entitySim;
    private TabItem? _entitiesTab;
    private EntityCanvasControl? _entityCanvas;
    private ComboBox? _entityPathBox;
    private TextBox? _entityJsonBox;
    private TextBox? _entityNameBox;
    private TextBlock? _entityStatus;
    private Slider? _entityTimeline;
    private ToggleButton? _entityPlay;
    private DispatcherTimer? _entityTimer;
    private bool _entityUpdating;

    private void InitializeEntityEditor()
    {
        _entityCanvas = new EntityCanvasControl();
        _entityPathBox = new ComboBox { MinWidth = 140, Margin = new Thickness(4) };
        _entityNameBox = new TextBox { Text = "level1", Width = 100, Margin = new Thickness(4) };
        _entityStatus = new TextBlock { Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        _entityStatus.SetResourceReference(TextBlock.ForegroundProperty, "Theme.MutedText");
        _entityJsonBox = new TextBox { AcceptsReturn = true, AcceptsTab = true, FontFamily = new System.Windows.Media.FontFamily("Consolas"), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Width = 380 };
        _entityTimeline = new Slider { Minimum = 0, Maximum = 1500, Width = 480, Margin = new Thickness(4), VerticalAlignment = VerticalAlignment.Center };
        _entityPlay = new ToggleButton { Content = "Play", Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2) };
        _entityTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };

        var presetPaths = new ComboBox { ItemsSource = EntityPresets.PathNames, SelectedIndex = 0, MinWidth = 110, Margin = new Thickness(4) };
        var presetWaves = new ComboBox { ItemsSource = EntityPresets.WaveNames, SelectedIndex = 0, MinWidth = 110, Margin = new Thickness(4) };
        var kind = new ComboBox { ItemsSource = Enum.GetValues<PathKind>(), SelectedIndex = 0, Margin = new Thickness(4) };
        var closed = new CheckBox { Content = "Closed", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };
        var addPoints = new CheckBox { Content = "Click adds points", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };

        Button Make(string text, RoutedEventHandler handler)
        {
            var button = new Button { Content = text, Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2) };
            button.Click += handler;
            return button;
        }

        var toolbar = new WrapPanel { Margin = new Thickness(4) };
        foreach (UIElement element in new UIElement[]
        {
            _entityNameBox,
            Make("Shmup sample", (_, _) => LoadEntityDocument(EntityDocument.SampleShmup())),
            Make("Stealth sample", (_, _) => LoadEntityDocument(EntityDocument.SampleStealth())),
            Make("Level size from tiles", (_, _) => EntityLevelFromTiles()),
            _entityPathBox, kind, closed, addPoints,
            Make("New path", (_, _) => { var path = new EntityPath { Name = NextEntityName("path", _entityDocument.Paths.Select(p => p.Name)) }; _entityDocument.Paths.Add(path); RefreshEntityEditor(path); }),
            Make("Delete path", (_, _) => { if (_entityCanvas.SelectedPath is { } p) { _entityDocument.Paths.Remove(p); RefreshEntityEditor(null); } }),
            presetPaths,
            Make("Add preset path", (_, _) => { if (EntityPresets.Path((string)presetPaths.SelectedItem) is { } p) { p.Name = NextEntityName(p.Name, _entityDocument.Paths.Select(x => x.Name)); _entityDocument.Paths.Add(p); RefreshEntityEditor(p); } }),
            presetWaves,
            Make("Add preset wave", (_, _) =>
            {
                var type = _entityDocument.Types.FirstOrDefault()?.Name;
                if (type is null) { _entityStatus!.Text = "Add an entity type first."; return; }
                var wave = EntityPresets.Wave((string)presetWaves.SelectedItem, type, (int)_entityTimeline!.Value)!;
                wave.Name = NextEntityName(wave.Name, _entityDocument.Waves.Select(w => w.Name));
                _entityDocument.Waves.Add(wave);
                RefreshEntityEditor(_entityCanvas!.SelectedPath);
            }),
            Make("Validate", (_, _) => { var errors = _entityDocument.Validate(); _entityStatus!.Text = errors.Count == 0 ? "Valid." : errors[0] + (errors.Count > 1 ? $" (+{errors.Count - 1} more)" : string.Empty); }),
            Make("Save", SaveEntities_Click),
            Make("Load", LoadEntities_Click),
            Make("Export C", ExportEntities_Click),
            _entityStatus,
        })
        {
            toolbar.Children.Add(element);
        }

        _entityPathBox.SelectionChanged += (_, _) => { if (!_entityUpdating) { _entityCanvas.SelectedPath = _entityPathBox.SelectedItem as EntityPath; SyncPathControls(); _entityCanvas.InvalidateVisual(); } };
        void SyncPathControls()
        {
            _entityUpdating = true;
            kind.SelectedItem = _entityCanvas.SelectedPath?.Kind ?? PathKind.Polyline;
            closed.IsChecked = _entityCanvas.SelectedPath?.Closed ?? false;
            _entityUpdating = false;
        }

        kind.SelectionChanged += (_, _) => { if (!_entityUpdating && _entityCanvas.SelectedPath is { } p) { p.Kind = (PathKind)kind.SelectedItem; PathEdited(); } };
        closed.Click += (_, _) => { if (_entityCanvas.SelectedPath is { } p) { p.Closed = closed.IsChecked == true; PathEdited(); } };
        addPoints.Click += (_, _) => _entityCanvas.AddPointMode = addPoints.IsChecked == true;
        _entityCanvas.DocumentEdited += (_, _) => PathEdited();
        _entityTimeline.ValueChanged += (_, _) => { if (!_entityUpdating) { ScrubEntities((int)_entityTimeline.Value); } };
        _entityPlay.Checked += (_, _) => _entityTimer.Start();
        _entityPlay.Unchecked += (_, _) => _entityTimer.Stop();
        _entityTimer.Tick += (_, _) =>
        {
            _entitySim ??= new EntitySimulator(_entityDocument);
            _entitySim.Step();
            _entityUpdating = true;
            _entityTimeline.Value = _entitySim.Tick;
            _entityUpdating = false;
            _entityCanvas.Simulation = _entitySim;
            _entityCanvas.InvalidateVisual();
            _entityStatus!.Text = $"Tick {_entitySim.Tick}, {_entitySim.Entities.Count} entities, {_entitySim.AlertCount} alerts";
        };

        var applyJson = Make("Apply JSON", (_, _) =>
        {
            try { LoadEntityDocument(EntityDocument.FromJson(_entityJsonBox!.Text)); _entityStatus!.Text = "Applied."; }
            catch (InvalidDataException error) { _entityStatus!.Text = error.Message; }
        });
        var side = new DockPanel { Margin = new Thickness(4) };
        var sideTitle = new TextBlock { Text = "Types, waves, boss phases, patrols (JSON)", Margin = new Thickness(4) };
        DockPanel.SetDock(sideTitle, Dock.Top);
        side.Children.Add(sideTitle);
        DockPanel.SetDock(applyJson, Dock.Bottom);
        side.Children.Add(applyJson);
        side.Children.Add(_entityJsonBox);

        var timeline = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4) };
        timeline.Children.Add(new TextBlock { Text = "Timeline", Margin = new Thickness(4), VerticalAlignment = VerticalAlignment.Center });
        timeline.Children.Add(_entityTimeline);
        timeline.Children.Add(_entityPlay);

        var layout = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        layout.Children.Add(toolbar);
        DockPanel.SetDock(timeline, Dock.Bottom);
        layout.Children.Add(timeline);
        DockPanel.SetDock(side, Dock.Right);
        layout.Children.Add(side);
        layout.Children.Add(new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new Border { Margin = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Child = _entityCanvas },
        });

        _entitiesTab = new TabItem { Header = "Entities", Content = layout };
        WorkspaceTabs.Items.Add(_entitiesTab);
        LoadEntityDocument(_entityDocument);
    }

    private static string NextEntityName(string stem, IEnumerable<string> existing)
    {
        var used = existing.ToHashSet();
        var name = stem;
        for (var i = 2; used.Contains(name); i++)
        {
            name = stem + i;
        }

        return name;
    }

    private void LoadEntityDocument(EntityDocument document)
    {
        _entityDocument = document;
        _entityCanvas!.Document = document;
        _entityNameBox!.Text = document.Name;
        RefreshEntityEditor(document.Paths.FirstOrDefault());
        ScrubEntities(0);
    }

    private void RefreshEntityEditor(EntityPath? selected)
    {
        _entityUpdating = true;
        _entityPathBox!.ItemsSource = null;
        _entityPathBox.ItemsSource = _entityDocument.Paths;
        _entityPathBox.DisplayMemberPath = "Name";
        _entityPathBox.SelectedItem = selected;
        _entityCanvas!.SelectedPath = selected;
        _entityJsonBox!.Text = _entityDocument.ToJson();
        _entityUpdating = false;
        _entityCanvas.InvalidateMeasure();
        _entityCanvas.InvalidateVisual();
    }

    private void PathEdited()
    {
        _entityJsonBox!.Text = _entityDocument.ToJson();
        ScrubEntities((int)_entityTimeline!.Value);
    }

    private void ScrubEntities(int tick)
    {
        _entitySim = new EntitySimulator(_entityDocument);
        _entitySim.Run(tick);
        _entityCanvas!.Simulation = _entitySim;
        _entityCanvas.InvalidateVisual();
    }

    private void EntityLevelFromTiles()
    {
        if (AssetsDirectory is not { } directory || !Directory.Exists(directory))
        {
            _entityStatus!.Text = "No assets folder yet.";
            return;
        }

        foreach (var file in Directory.EnumerateFiles(directory, "*.tiles.json", SearchOption.AllDirectories))
        {
            if (EntityDocument.LevelSizeFromTilesJson(File.ReadAllText(file)) is { } size)
            {
                _entityDocument.LevelWidth = size.Width;
                _entityDocument.LevelHeight = size.Height;
                RefreshEntityEditor(_entityCanvas!.SelectedPath);
                _entityStatus!.Text = $"Level {size.Width}x{size.Height} from {Path.GetFileName(file)}.";
                return;
            }
        }

        _entityStatus!.Text = "No saved tile map found.";
    }

    private bool TryGetEntityPath(string extension, out string path)
    {
        path = string.Empty;
        if (AssetsDirectory is not { } directory)
        {
            _entityStatus!.Text = "Open or save a project first; assets are stored beside it.";
            return false;
        }

        var name = System.Text.RegularExpressions.Regex.IsMatch(_entityNameBox!.Text, "^[A-Za-z_][A-Za-z0-9_]*$") ? _entityNameBox.Text : "level1";
        Directory.CreateDirectory(directory);
        path = GameWorkspace.ResolveAssetPath(directory, name + extension);
        return true;
    }

    private void SaveEntities_Click(object sender, RoutedEventArgs e)
    {
        if (TryGetEntityPath(EntityDocument.FileExtension, out var path))
        {
            _entityDocument.Name = Path.GetFileNameWithoutExtension(path);
            _entityDocument.Save(path);
            _entityStatus!.Text = "Saved " + Path.GetFileName(path);
            RefreshProjectTree();
        }
    }

    private void LoadEntities_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetEntityPath(EntityDocument.FileExtension, out var path))
        {
            return;
        }

        OpenEntityAsset(path);
    }

    private void OpenEntityAsset(string path)
    {
        try
        {
            LoadEntityDocument(EntityDocument.FromJson(ReadWorkspaceAsset(path, EditorIds.Entities)));
        TrackWorkspaceAsset(path, EditorIds.Entities, () => _entityDocument.ToJson());
            _entityNameBox!.Text = Path.GetFileNameWithoutExtension(path);
            WorkspaceTabs.SelectedItem = _entitiesTab;
            _entityStatus!.Text = "Loaded " + Path.GetFileName(path);
        }
        catch (Exception error) when (error is InvalidDataException or IOException)
        {
            if (_readingWorkspace) throw;
            _entityStatus!.Text = "Could not load: " + error.Message;
        }
    }

    private void ExportEntities_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetEntityPath(".entities.h", out var path))
        {
            return;
        }

        try
        {
            File.WriteAllText(path, EntityExporters.ToC(_entityDocument, AssetPlatformId, Path.GetFileNameWithoutExtension(path).Replace(".entities", string.Empty)));
            _entityStatus!.Text = "Exported " + Path.GetFileName(path);
            RefreshProjectTree();
        }
        catch (ArgumentException error)
        {
            _entityStatus!.Text = error.Message;
        }
    }

    private void ApplyEntityEditor()
    {
        if (_entitiesTab is null)
        {
            return;
        }

        _entitiesTab.Visibility = EntityEditorVisibility.IsVisible(AssetPlatformId) ? Visibility.Visible : Visibility.Collapsed;
        if (_entitiesTab.Visibility != Visibility.Visible)
        {
            _entityPlay!.IsChecked = false;
        }
    }
}
