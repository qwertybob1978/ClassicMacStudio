using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>
/// The Track tab: a pseudo-3D racing circuit as road segments (length, curve, hill) with a live projected road view and
/// a plan of the whole lap; objects, checkpoints and rival cars live in the JSON panel. Exports C tables.
/// </summary>
public partial class MainWindow
{
    private TrackDocument _trackDocument = TrackDocument.Sample();
    private TabItem? _trackTab;
    private TrackCanvasControl? _trackCanvas;
    private DataGrid? _trackGrid;
    private TextBox? _trackName;
    private TextBox? _trackJson;
    private TextBlock? _trackStatus;
    private Slider? _trackPosition;
    private bool _trackUpdating;

    private void InitializeTrackEditor()
    {
        _trackCanvas = new TrackCanvasControl();
        _trackName = new TextBox { Text = _trackDocument.Name, Width = 100, Margin = new Thickness(4) };
        _trackJson = GameJsonBox();
        _trackStatus = GameStatus();
        _trackPosition = new Slider { Minimum = 0, Maximum = 400, Width = 420, Margin = new Thickness(4), VerticalAlignment = VerticalAlignment.Center };
        _trackGrid = new DataGrid { AutoGenerateColumns = false, CanUserAddRows = false, Margin = new Thickness(4), MinWidth = 260 };
        foreach (var column in new[] { "Length", "Curve", "Hill" })
        {
            _trackGrid.Columns.Add(new DataGridTextColumn { Header = column, Binding = new Binding(column) { Mode = BindingMode.TwoWay }, Width = 80 });
        }

        _trackGrid.CellEditEnding += (_, _) => Dispatcher.BeginInvoke(new Action(TrackEdited), System.Windows.Threading.DispatcherPriority.Background);

        void Append(int curve, int hill, string label) => _trackToolbarAdd(new TrackSegment { Length = 20, Curve = curve, Hill = hill }, label);

        var toolbar = new WrapPanel { Margin = new Thickness(4) };
        foreach (UIElement element in new UIElement[]
        {
            _trackName,
            GameButton("Straight", (_, _) => Append(0, 0, "straight")),
            GameButton("Left", (_, _) => Append(-50, 0, "left")),
            GameButton("Right", (_, _) => Append(50, 0, "right")),
            GameButton("Climb", (_, _) => Append(0, 50, "climb")),
            GameButton("Descend", (_, _) => Append(0, -50, "descend")),
            GameButton("Delete segment", (_, _) =>
            {
                if (_trackGrid!.SelectedItem is TrackSegment segment && _trackDocument.Segments.Count > 1)
                {
                    var index = _trackDocument.Segments.IndexOf(segment);
                    _trackDocument.Segments.Remove(segment);
                    _trackDocument.Checkpoints = _trackDocument.Checkpoints.Where(c => c != index).Select(c => c > index ? c - 1 : c).ToList();
                    RefreshTrackEditor();
                }
            }),
            GameButton("Validate", (_, _) => TrackEdited()),
            GameButton("Save", (_, _) => TrackSave()),
            GameButton("Load", (_, _) => TrackLoad()),
            GameButton("Export C", (_, _) => TrackExport()),
            _trackStatus,
        })
        {
            toolbar.Children.Add(element);
        }

        _trackPosition.ValueChanged += (_, _) =>
        {
            if (_trackUpdating) return;
            _trackCanvas.Position = (int)_trackPosition.Value;
            _trackCanvas.InvalidateVisual();
        };

        var apply = GameButton("Apply JSON", (_, _) =>
        {
            try { LoadTrackDocument(TrackDocument.FromJson(_trackJson!.Text)); _trackStatus!.Text = "Applied."; }
            catch (InvalidDataException error) { _trackStatus!.Text = error.Message; }
        });
        var side = GameSidePanel("Objects, checkpoints, cars, laps and road width (JSON)", _trackJson, apply);
        DockPanel.SetDock(side, Dock.Right);

        var position = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4) };
        position.Children.Add(new TextBlock { Text = "Position on the lap", Margin = new Thickness(4), VerticalAlignment = VerticalAlignment.Center });
        position.Children.Add(_trackPosition);

        var layout = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        layout.Children.Add(toolbar);
        layout.Children.Add(side);
        DockPanel.SetDock(position, Dock.Bottom);
        layout.Children.Add(position);
        DockPanel.SetDock(_trackGrid, Dock.Left);
        layout.Children.Add(_trackGrid);
        layout.Children.Add(new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new Border { Margin = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Child = _trackCanvas },
        });

        _trackTab = new TabItem { Header = "Track", Content = layout };
        WorkspaceTabs.Items.Add(_trackTab);
        LoadTrackDocument(_trackDocument);
    }

    private void _trackToolbarAdd(TrackSegment segment, string label)
    {
        _trackDocument.Segments.Add(segment);
        RefreshTrackEditor();
        _trackStatus!.Text = "Added a " + label + " segment.";
    }

    private void LoadTrackDocument(TrackDocument document)
    {
        _trackDocument = document;
        _trackCanvas!.Track = document;
        RefreshTrackEditor();
    }

    private void RefreshTrackEditor()
    {
        _trackUpdating = true;
        _trackName!.Text = _trackDocument.Name;
        _trackGrid!.ItemsSource = null;
        _trackGrid.ItemsSource = _trackDocument.Segments;
        _trackPosition!.Maximum = Math.Max(_trackDocument.TotalSlices - 1, 1);
        _trackUpdating = false;
        TrackEdited();
    }

    private void TrackEdited()
    {
        if (_trackUpdating)
        {
            return;
        }

        _trackJson!.Text = _trackDocument.ToJson();
        _trackPosition!.Maximum = Math.Max(_trackDocument.TotalSlices - 1, 1);
        var problems = _trackDocument.Validate();
        _trackStatus!.Text = problems.Count == 0
            ? $"Valid: {_trackDocument.Segments.Count} segments, {_trackDocument.TotalSlices} slices."
            : problems[0] + (problems.Count > 1 ? $" (+{problems.Count - 1} more)" : string.Empty);
        _trackCanvas!.Position = (int)_trackPosition.Value;
        _trackCanvas.InvalidateVisual();
    }

    private string? TrackPath(string extension)
    {
        _trackDocument.Name = GameAssetName(_trackName!.Text, "track1");
        return GameAssetPath(_trackDocument.Name + extension, _trackStatus!);
    }

    private void TrackSave()
    {
        if (TrackPath(TrackDocument.FileExtension) is { } path)
        {
            _trackDocument.Save(path);
            _trackStatus!.Text = "Saved " + Path.GetFileName(path);
            RefreshProjectTree();
        }
    }

    private void TrackLoad()
    {
        if (TrackPath(TrackDocument.FileExtension) is { } path)
        {
            OpenTrackDocument(path);
        }
    }

    private void OpenTrackDocument(string path)
    {
        LoadTrackDocument(TrackDocument.FromJson(ReadWorkspaceAsset(path, EditorIds.Track)));
        TrackWorkspaceAsset(path, EditorIds.Track, () => _trackDocument.ToJson());
        WorkspaceTabs.SelectedItem = _trackTab;
        _trackStatus!.Text = "Loaded " + Path.GetFileName(path);
    }

    private void TrackExport()
    {
        if (TrackPath(".track.h") is not { } path)
        {
            return;
        }

        try
        {
            File.WriteAllText(path, _trackDocument.ToC(_platform.Id));
            _trackStatus!.Text = "Exported " + Path.GetFileName(path);
            if (_projectFilePath is { } project &&
                Path.Combine(Path.GetDirectoryName(project)!, _platform.SourceFolderName) is var source &&
                File.Exists(Path.Combine(source, "race_engine.h")))
            {
                // A racing game reads its road from src/race_track.h (generic names, limits checked).
                File.WriteAllText(Path.Combine(source, RaceTrackExporter.HeaderName), RaceTrackExporter.ToHeader(_trackDocument, _platform.Id));
                _trackStatus!.Text += " and " + RaceTrackExporter.HeaderName;
            }

            RefreshProjectTree();
        }
        catch (ArgumentException error)
        {
            _trackStatus!.Text = error.Message;
        }
    }
}
