
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;
using Microsoft.Win32;

namespace ClassicMacIde.App;

public partial class MainWindow
{
    /// <summary>The platform whose asset editors, exporters and sound chips the project uses (the Commodore 64 Ultimate uses the C64 ones).</summary>
    private string AssetPlatformId => PlatformFamily.Base(_platform.Id);

    private string? AssetHardwareId => (TargetProfileSelector.SelectedItem as MacTargetProfile)?.Id;

    private static DockPanel AssetEditorLayout(FrameworkElement content, TextBlock status, params UIElement[] commands)
    {
        var root = new DockPanel { Margin = new Thickness(5) };
        var toolbar = new WrapPanel();
        foreach (var command in commands) toolbar.Children.Add(command);
        DockPanel.SetDock(toolbar, Dock.Top);
        DockPanel.SetDock(status, Dock.Bottom);
        root.Children.Add(toolbar);
        root.Children.Add(status);
        root.Children.Add(content);
        return root;
    }

    private static StackPanel AssetPane() => new() { Margin = new Thickness(7) };

    private void RegisterAssetPane(string id, FrameworkElement pane)
    {
        var scrolling = new ScrollViewer { Content = pane, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        WorkspaceTabs.RegisterTool(id, PanelPlacement.Info(id).Title, scrolling);
    }

    private static Binding AssetBinding(string path) => new(path)
    {
        UpdateSourceTrigger = UpdateSourceTrigger.LostFocus,
        ValidatesOnExceptions = true,
        NotifyOnValidationError = true,
    };

    private static DataGrid AssetGrid(bool readOnly, params (string Title, string Path)[] columns)
    {
        var grid = new DataGrid
        {
            AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = false,
            SelectionUnit = DataGridSelectionUnit.FullRow, SelectionMode = DataGridSelectionMode.Single,
            IsReadOnly = readOnly, MinHeight = 75, Margin = new Thickness(0, 3, 0, 3),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        foreach (var (title, path) in columns)
            grid.Columns.Add(new DataGridTextColumn { Header = title, Binding = AssetBinding(path), Width = new(1, DataGridLengthUnitType.Star) });
        return grid;
    }

    private static void AssetField(Panel pane, string title, string property, Action changed, string? tip = null, IEnumerable<string>? options = null, bool toggle = false)
    {
        var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2), ToolTip = tip };
        var label = new TextBlock { Text = title, Width = 104, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(label);
        if (options is not null)
        {
            var choice = new ComboBox { ItemsSource = options };
            choice.SetBinding(SelectorProperty, new Binding(property) { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
            choice.DropDownClosed += (_, _) => changed();
            row.Children.Add(choice);
        }
        else if (toggle)
        {
            var check = new CheckBox { VerticalAlignment = VerticalAlignment.Center };
            check.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, property);
            check.Click += (_, _) => changed();
            row.Children.Add(check);
        }
        else
        {
            var field = new TextBox { MinWidth = 45 };
            field.SetBinding(TextBox.TextProperty, AssetBinding(property));
            field.LostKeyboardFocus += (_, _) => changed();
            field.KeyDown += (_, e) =>
            {
                if (e.Key != System.Windows.Input.Key.Enter) return;
                field.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
                changed();
                e.Handled = true;
            };
            row.Children.Add(field);
        }
        pane.Children.Add(row);
    }

    private static DependencyProperty SelectorProperty => System.Windows.Controls.Primitives.Selector.SelectedItemProperty;

    private static void AssetHeading(Panel pane, string value) =>
        pane.Children.Add(new TextBlock { Text = value, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 2) });

    private static void AssetEditCommitted(DataGrid grid, Action refresh) =>
        grid.CellEditEnding += (_, _) => grid.Dispatcher.BeginInvoke(refresh, System.Windows.Threading.DispatcherPriority.Background);

    private void AssetEditorAction(TextBlock status, Action action)
    {
        try { action(); }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or
            System.Text.Json.JsonException or FormatException or OverflowException)
        {
            status.Text = error.Message;
        }
    }

    private string? PickAsset(string title, string extension)
    {
        var dialog = new OpenFileDialog
        {
            Title = title, Filter = $"{title}|*{extension}|All files|*.*", DefaultExt = extension.Split(';')[0],
            InitialDirectory = AssetsDirectory ?? ProjectFolder ?? "",
        };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    private void SaveEditorAsset(string name, string extension, ref string? openPath, string document, TextBlock status)
    {
        var path = openPath ?? GameAssetPath(name + extension, status);
        if (path is null) return;
        File.WriteAllText(path, document);
        openPath = path;
        ApplyPlatformEditors();
        RefreshProjectTree();
        status.Text = "Saved " + Path.GetFileName(path);
    }

    private void WriteEditorExport(string stem, (string Header, string Source) pair, TextBlock status, int bytes, params string[] runtime)
    {
        if (ProjectFolder is not { } project) { status.Text = "Open a game project first."; return; }
        var directory = Path.Combine(project, ProjectSourceFolder);
        Directory.CreateDirectory(directory);
        foreach (var file in runtime)
        {
            var path = Path.Combine(directory, file);
            if (!File.Exists(path)) File.WriteAllText(path, EditorAssetExport.RuntimeFile(file));
        }
        File.WriteAllText(Path.Combine(directory, stem + ".h"), pair.Header);
        File.WriteAllText(Path.Combine(directory, stem + ".c"), pair.Source);
        RefreshProjectTree();
        status.Text = $"Exported {stem}.h and {stem}.c. {EditorAssetExport.SizeLine(bytes, AssetPlatformId)}.";
    }

    private IEnumerable<string> EditorAssetFiles(string extension)
    {
        if (AssetsDirectory is { } folder && Directory.Exists(folder))
            return Directory.EnumerateFiles(folder, "*" + extension, SearchOption.AllDirectories);
        return [];
    }

    private void CheckEditorAssetSet(string extension, string? openPath, string name, int bytes, bool meshTable = false)
    {
        var includesMesh = meshTable;
        var total = bytes;
        var kinds = new[] { MeshDocument.FileExtension, GeneratorDocument.FileExtension, ConfigDocument.FileExtension };
        foreach (var kind in kinds)
        foreach (var path in EditorAssetFiles(kind).Where(p => !string.Equals(p, openPath, StringComparison.OrdinalIgnoreCase)))
        {
            if (kind == MeshDocument.FileExtension)
            {
                if (!MeshDocument.Supports(AssetPlatformId, AssetHardwareId)) continue;
                includesMesh = true;
            }
            var (otherName, size) = kind switch
            {
                MeshDocument.FileExtension => ReadMesh(path),
                GeneratorDocument.FileExtension => ReadGenerator(path),
                _ => ReadConfig(path),
            };
            if (kind == extension && otherName == name)
                throw new InvalidDataException($"The asset name '{name}' is also used in {Path.GetFileName(path)}.");
            total += size;
        }
        if (includesMesh) total += 512;
        if (total > EditorAssetExport.StaticBudget(AssetPlatformId))
            throw new InvalidDataException(EditorAssetExport.SizeLine(total, AssetPlatformId) + " for this asset set exceeds the target budget.");

        static (string, int) ReadMesh(string path) { var d = MeshDocument.Load(path); return (d.Name, d.StaticBytes()); }
        static (string, int) ReadGenerator(string path) { var d = GeneratorDocument.Load(path); return (d.Name, d.StaticBytes()); }
        static (string, int) ReadConfig(string path) { var d = ConfigDocument.Load(path); return (d.Name, d.StaticBytes()); }
    }

    private void OpenGeneratedMap(string path)
    {
        var map = TileMap.FromJson(File.ReadAllText(path));
        var last = map.MaxTile();
        while (_tileSet.Count <= last) _tileSet.Add();
        _tileMap = map;
        BindTileModel();
        if (ShowIdeWindow(EditorIds.Tiles)) _tileStatus!.Text = $"Loaded {Path.GetFileName(path)}.";
    }

    private string? _assetEditorProject;
    private void RefreshAssetEditorProject()
    {
        var key = ProjectFolder + "|" + AssetPlatformId;
        if (_assetEditorProject == key) return;
        _assetEditorProject = key;
        if (_meshTab is not null) LoadMesh(MeshDocument.Sample(), null);
        if (_generatorTab is not null) LoadGenerator(GeneratorDocument.Sample(), null);
        if (_configTab is not null) LoadConfig(ConfigDocument.Sample(AssetPlatformId), null);
        RefreshMarsEditorProject();
    }
}
