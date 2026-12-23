
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

public partial class MainWindow
{
    private GeneratorDocument _generator = GeneratorDocument.Sample();
    private TabItem? _generatorTab;
    private string? _generatorPath;
    private GeneratorEditorCanvas _generatorCanvas = null!;
    private TextBlock _generatorStatus = null!;
    private TextBlock _generatorBudget = null!;
    private StackPanel _generatorInspector = null!, _stepFields = null!, _checkFields = null!;
    private ListBox _generatorSteps = null!, _generatorChecks = null!;
    private ComboBox _generatorOp = null!;
    private List<byte[]> _generatorFrames = [];
    private int _generatorFrameIndex = -1;
    private int _generatorDragIndex = -1;
    private Point _generatorDragOrigin;

    private void InitializeGeneratorEditor()
    {
        _generatorCanvas = new GeneratorEditorCanvas();
        _generatorStatus = GameStatus();
        _generatorBudget = GameStatus();
        var bottom = new StackPanel();
        bottom.Children.Add(_generatorBudget);
        var layout = AssetEditorLayout(_generatorCanvas, _generatorStatus,
            GameButton("New", (_, _) => LoadGenerator(GeneratorDocument.Sample(), null)),
            GameButton("Load", (_, _) => AssetEditorAction(_generatorStatus, () => { if (PickAsset("Generator documents", GeneratorDocument.FileExtension) is { } p) OpenGenerator(p); })),
            GameButton("Save", (_, _) => AssetEditorAction(_generatorStatus, () => SaveEditorAsset(GameAssetName(_generator.Name, "crypt"), GeneratorDocument.FileExtension, ref _generatorPath, _generator.ToJson(), _generatorStatus))),
            GameButton("Generate", (_, _) => RefreshGenerator()), GameButton("Previous seed", (_, _) => ChangeGeneratorSeed(_generator.Seed - 1)),
            GameButton("Next seed", (_, _) => ChangeGeneratorSeed(_generator.Seed + 1)),
            GameButton("Random seed", (_, _) => ChangeGeneratorSeed(System.Security.Cryptography.RandomNumberGenerator.GetInt32(65536))),
            GameButton("Run 100 seeds", async (_, _) => await RunGeneratorSeeds()),
            GameButton("Step through", (_, _) => StepGenerator()),
            GameButton("Export levels", (_, _) => AssetEditorAction(_generatorStatus, () => ExportGeneratorMaps())),
            GameButton("Export C", (_, _) => AssetEditorAction(_generatorStatus, ExportGenerator)));
        layout.Children.Remove(_generatorStatus);
        bottom.Children.Add(_generatorStatus);
        DockPanel.SetDock(bottom, Dock.Bottom);
        layout.Children.Insert(1, bottom);
        bottom.Children.Add(new TextBlock { Text = "Wall · Floor · Door · Stairs · Water · Hill  |  Green start · Red enemy · Gold item", Margin = new Thickness(8, 3, 0, 3) });
        _generatorTab = new TabItem { Header = "Generator", Content = layout, Visibility = Visibility.Collapsed };
        WorkspaceTabs.Items.Add(_generatorTab);

        var steps = AssetPane();
        _generatorOp = new ComboBox { Margin = new Thickness(2) };
        _generatorSteps = new ListBox { MinHeight = 120, MaxHeight = 245, AllowDrop = true };
        _generatorSteps.SelectionChanged += (_, _) => BuildStepFields();
        _generatorSteps.PreviewMouseLeftButtonDown += (_, e) =>
        {
            _generatorDragOrigin = e.GetPosition(_generatorSteps);
            _generatorDragIndex = StepIndex(e.OriginalSource);
        };
        _generatorSteps.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || _generatorDragIndex < 0 ||
                (e.GetPosition(_generatorSteps) - _generatorDragOrigin).Length < SystemParameters.MinimumVerticalDragDistance) return;
            var index = _generatorDragIndex;
            _generatorDragIndex = -1;
            DragDrop.DoDragDrop(_generatorSteps, new DataObject("ClassicStudio.GeneratorStep", index), DragDropEffects.Move);
        };
        _generatorSteps.DragOver += (_, e) =>
        {
            e.Effects = e.Data.GetDataPresent("ClassicStudio.GeneratorStep") ? DragDropEffects.Move : DragDropEffects.None;
            e.Handled = true;
        };
        _generatorSteps.Drop += (_, e) =>
        {
            if (e.Data.GetData("ClassicStudio.GeneratorStep") is int index)
                MoveGeneratorStep(index, Math.Max(0, StepIndex(e.OriginalSource)));
        };
        steps.Children.Add(_generatorSteps);
        steps.Children.Add(_generatorOp);
        var commands = new WrapPanel();
        commands.Children.Add(GameButton("Add", (_, _) =>
        {
            if (_generator.Steps.Count >= 32 || _generatorOp.SelectedItem is not string op) return;
            _generator.Steps.Add(new() { Op = op });
            BindGeneratorSteps(_generator.Steps.Count - 1);
            RefreshGenerator();
        }));
        commands.Children.Add(GameButton("Duplicate", (_, _) =>
        {
            var index = _generatorSteps.SelectedIndex;
            if (index < 0 || _generator.Steps.Count >= 32) return;
            var copy = GeneratorDocument.FromJson(_generator.ToJson()).Steps[index];
            _generator.Steps.Insert(index + 1, copy);
            BindGeneratorSteps(index + 1);
            RefreshGenerator();
        }));
        commands.Children.Add(GameButton("Remove", (_, _) =>
        {
            var index = _generatorSteps.SelectedIndex;
            if (index < 0) return;
            _generator.Steps.RemoveAt(index);
            BindGeneratorSteps(Math.Min(index, _generator.Steps.Count - 1));
            RefreshGenerator();
        }));
        commands.Children.Add(GameButton("Up", (_, _) => MoveGeneratorStep(_generatorSteps.SelectedIndex, _generatorSteps.SelectedIndex - 1)));
        commands.Children.Add(GameButton("Down", (_, _) => MoveGeneratorStep(_generatorSteps.SelectedIndex, _generatorSteps.SelectedIndex + 1)));
        steps.Children.Add(commands);
        _stepFields = AssetPane();
        steps.Children.Add(_stepFields);
        RegisterAssetPane(DockIds.GeneratorSteps, steps);

        _generatorInspector = AssetPane();
        AssetField(_generatorInspector, "Name", "Name", () => RefreshGenerator());
        AssetField(_generatorInspector, "Kind", "Kind", () => { BindGeneratorSteps(0); RefreshGenerator(); }, options: GeneratorDocument.Operations.Keys);
        AssetField(_generatorInspector, "Width", "Width", () => RefreshGenerator(), "8–128");
        AssetField(_generatorInspector, "Height", "Height", () => RefreshGenerator(), "8–128");
        AssetField(_generatorInspector, "Seed", "Seed", () => RefreshGenerator(), "0–65535");
        AssetHeading(_generatorInspector, "Tile roles");
        foreach (var name in new[] { "Wall", "Floor", "Door", "Stairs", "Water", "Hill" })
            AssetField(_generatorInspector, name, "Tiles." + name, () => RefreshGenerator(), "Palette index 0–31");
        AssetHeading(_generatorInspector, "Checks");
        _generatorChecks = new ListBox { MaxHeight = 130, DisplayMemberPath = "Op" };
        _generatorChecks.SelectionChanged += (_, _) => BuildCheckFields();
        _generatorInspector.Children.Add(_generatorChecks);
        var checkBox = new ComboBox { ItemsSource = new[] { "connected", "reachable", "minFloor", "maxAttempts" }, SelectedIndex = 0 };
        _generatorInspector.Children.Add(checkBox);
        var checkCommands = new WrapPanel();
        checkCommands.Children.Add(GameButton("Add check", (_, _) =>
        {
            if (_generator.Checks.Count >= 32 || checkBox.SelectedItem is not string op) return;
            _generator.Checks.Add(new() { Op = op });
            BindGeneratorChecks(_generator.Checks.Count - 1);
            RefreshGenerator();
        }));
        checkCommands.Children.Add(GameButton("Remove check", (_, _) =>
        {
            var index = _generatorChecks.SelectedIndex;
            if (index < 0) return;
            _generator.Checks.RemoveAt(index);
            BindGeneratorChecks(Math.Min(index, _generator.Checks.Count - 1));
            RefreshGenerator();
        }));
        _generatorInspector.Children.Add(checkCommands);
        _checkFields = AssetPane();
        _generatorInspector.Children.Add(_checkFields);
        RegisterAssetPane(DockIds.GeneratorInspector, _generatorInspector);
        LoadGenerator(_generator, null);
    }

    private int StepIndex(object source) => source is DependencyObject dependency &&
        ItemsControl.ContainerFromElement(_generatorSteps, dependency) is ListBoxItem item
        ? _generatorSteps.ItemContainerGenerator.IndexFromContainer(item) : -1;

    private void MoveGeneratorStep(int from, int to)
    {
        if (from < 0 || to < 0 || from == to || to >= _generator.Steps.Count) return;
        var step = _generator.Steps[from];
        _generator.Steps.RemoveAt(from);
        _generator.Steps.Insert(to, step);
        BindGeneratorSteps(to);
        RefreshGenerator();
    }

    private void OpenGenerator(string path)
    {
        var document = GeneratorDocument.FromJson(ReadWorkspaceAsset(path, EditorIds.Generator));
        if (!_readingWorkspace && !ShowIdeWindow(EditorIds.Generator)) return;
        LoadGenerator(document, path);
        TrackWorkspaceAsset(path, EditorIds.Generator, () => _generator.ToJson());
    }

    private void LoadGenerator(GeneratorDocument document, string? path)
    {
        _generator = document;
        _generatorPath = path;
        _generatorInspector.DataContext = document;
        BindGeneratorSteps(0);
        BindGeneratorChecks(0);
        RefreshGenerator();
    }

    private void BindGeneratorSteps(int index)
    {
        _generatorOp.ItemsSource = GeneratorDocument.Operations.GetValueOrDefault(_generator.Kind) ?? [];
        _generatorOp.SelectedIndex = 0;
        _generatorSteps.ItemsSource = _generator.Steps.Select((s, i) => $"{i + 1}. {s.Op}").ToArray();
        _generatorSteps.SelectedIndex = index;
        BuildStepFields();
    }

    private void BindGeneratorChecks(int index)
    {
        _generatorChecks.ItemsSource = _generator.Checks.ToArray();
        _generatorChecks.SelectedIndex = index;
        BuildCheckFields();
    }

    private void BuildStepFields()
    {
        _stepFields.Children.Clear();
        var index = _generatorSteps.SelectedIndex;
        if (index < 0) return;
        var step = _generator.Steps[index];
        _stepFields.DataContext = step;
        void Field(string title, string prop, string? range = null, string[]? options = null, bool toggle = false) =>
            AssetField(_stepFields, title, prop, () => RefreshGenerator(), range, options, toggle);
        switch (step.Op)
        {
            case "rooms":
                Field("Count", "Count", "1–64"); Field("Minimum size", "MinSize", "2–16");
                Field("Maximum size", "MaxSize", "2–32"); Field("Attempts", "Attempts", "1–255");
                break;
            case "corridors":
                Field("Style", "Style", options: ["lshape", "straight"]); Field("Doors", "Doors", toggle: true);
                break;
            case "bsp":
                Field("Depth", "Depth", "1–6"); Field("Minimum leaf", "MinLeaf", "4–20");
                break;
            case "cellular":
                Field("Fill (%)", "Fill", "20–80"); Field("Iterations", "Iterations", "1–10");
                Field("Birth", "Birth", "1–8"); Field("Survive", "Survive", "1–8");
                break;
            case "maze":
                Field("Algorithm", "Algorithm", options: ["dfs", "prim"]); Field("Braid (%)", "Braid", "0–100");
                break;
            case "heightmap":
                Field("Octaves", "Octaves", "1–4"); Field("Scale", "Scale", "2–64");
                Field("Water below", "Thresholds[0]", "0–255"); Field("Hill from", "Thresholds[1]", "0–255");
                break;
            case "scatter":
                Field("Tile", "Tile", "0–31"); Field("Count", "Count", "1–255");
                Field("On tile role", "Where", options: ["wall", "floor", "door", "stairs", "water", "hill"]);
                Field("Far from start", "FarFromStart", toggle: true);
                break;
            case "objects":
                Field("Type", "Type"); Field("Count", "Count", "1–255"); Field("Minimum distance", "MinDistance", "0–254");
                Field("On tile role", "Where", options: ["wall", "floor", "door", "stairs", "water", "hill"]);
                break;
            case "life":
                Field("Rule", "Rule", "B followed by birth counts, /S followed by survival counts");
                Field("Generations", "Generations", "1–255"); Field("Fill (%)", "Fill", "0–100");
                break;
        }
    }

    private void BuildCheckFields()
    {
        _checkFields.Children.Clear();
        if (_generatorChecks.SelectedItem is not GeneratorCheck check) return;
        _checkFields.DataContext = check;
        if (check.Op == "reachable")
        {
            string[] endpoints = ["start", "floor", "door", "stairs"];
            AssetField(_checkFields, "From", "From", () => RefreshGenerator(), options: endpoints);
            AssetField(_checkFields, "To", "To", () => RefreshGenerator(), options: endpoints);
        }
        if (check.Op == "minFloor") AssetField(_checkFields, "Floor (%)", "Percent", () => RefreshGenerator(), "0–100");
        if (check.Op == "maxAttempts") AssetField(_checkFields, "Attempts", "Attempts", () => RefreshGenerator(), "1–100");
    }

    private void ChangeGeneratorSeed(int seed)
    {
        _generator.Seed = seed & 65535;
        _generatorInspector.DataContext = null;
        _generatorInspector.DataContext = _generator;
        RefreshGenerator();
    }

    private void RefreshGenerator()
    {
        _generatorFrames = [];
        _generatorFrameIndex = -1;
        var runtime = !_generator.PrefersPreGenerated(AssetPlatformId);
        var target = _generator.Validate(AssetPlatformId, runtime);
        _generatorBudget.Text = target.FirstOrDefault() ??
            (runtime ? EditorAssetExport.SizeLine(_generator.StaticBytes(), AssetPlatformId) : $"Pre-generated maps recommended on {AssetPlatformId}.");
        if (_generator.Validate().FirstOrDefault() is { } error)
        {
            _generatorStatus.Text = error;
            _generatorCanvas.Level = null;
        }
        else
        {
            var frame = LevelGenerator.Generate(_generator, _generator.Seed);
            _generatorCanvas.Roles = _generator.Tiles;
            _generatorCanvas.UpdateArt(_tileSet, RetroPalette.Commodore64);
            _generatorCanvas.Level = frame;
            _generatorStatus.Text = $"Seed {frame.Seed} · {_generator.Width} × {_generator.Height} · {frame.Objects.Count} objects · " +
                (frame.Failed ? "Checks failed" : "Checks passed");
        }
        _generatorCanvas.InvalidateVisual();
    }

    private void StepGenerator()
    {
        AssetEditorAction(_generatorStatus, () =>
        {
            if (_generatorFrames.Count == 0)
            {
                var frames = new Dictionary<int, byte[]>();
                _ = LevelGenerator.Generate(_generator, _generator.Seed, (index, cells) => frames[index] = cells);
                _generatorFrames = frames.OrderBy(p => p.Key).Select(p => p.Value).ToList();
            }
            _generatorFrameIndex = (_generatorFrameIndex + 1) % _generatorFrames.Count;
            _generatorCanvas.Level = new(_generator.Width, _generator.Height, _generatorFrames[_generatorFrameIndex], [], -1, _generator.Seed, false);
            _generatorCanvas.InvalidateVisual();
            _generatorStatus.Text = $"Step {_generatorFrameIndex + 1}/{_generatorFrames.Count} · {_generator.Steps[_generatorFrameIndex].Op}";
        });
    }

    private async Task RunGeneratorSeeds()
    {
        var snapshot = _generator.ToJson();
        var sample = GeneratorDocument.FromJson(snapshot);
        if (sample.Validate().FirstOrDefault() is { } error) { _generatorStatus.Text = error; return; }
        _generatorStatus.Text = "Running 100 seeds…";
        var result = await Task.Run(() =>
        {
            var passed = 0;
            var distances = new List<int>();
            var histogram = new int[10];
            for (var i = 0; i < 100; i++)
            {
                var level = LevelGenerator.Generate(sample, (sample.Seed + i) & 65535);
                if (!level.Failed) passed++;
                if (!level.Failed && level.DistanceToStairs(sample.Tiles) is { } distance) distances.Add(distance);
                var percent = level.Tiles.Count(t => t == sample.Tiles.Floor) * 100 / level.Tiles.Length;
                histogram[Math.Min(9, percent / 10)]++;
            }
            return $"{passed}/100 passed · " + (distances.Count == 0 ? "No stair paths" : $"Stair paths {distances.Min()}–{distances.Max()} steps") +
                $" · Floor fill by decile {string.Join(" / ", histogram)}";
        });
        if (snapshot == _generator.ToJson()) _generatorStatus.Text = result;
    }

    private void ExportGeneratorMaps()
    {
        if (!int.TryParse(PromptForText("Export levels", "Number of seeded maps (1–100)", "1"), out var count)) return;
        var maps = GeneratorExporters.ToMaps(_generator, AssetPlatformId, count);
        foreach (var (name, data) in maps)
            if (GameAssetPath(name, _generatorStatus) is { } path) File.WriteAllText(path, data);
        RefreshProjectTree();
        _generatorStatus.Text = $"Exported {maps.Count} tile maps. {EditorAssetExport.SizeLine(count * _generator.Width * _generator.Height * 2, AssetPlatformId)}.";
    }

    private void ExportGenerator()
    {
        if (_generator.PrefersPreGenerated(AssetPlatformId)) { ExportGeneratorMaps(); return; }
        CheckEditorAssetSet(GeneratorDocument.FileExtension, _generatorPath, _generator.Name, _generator.StaticBytes());
        WriteEditorExport("gen_" + _generator.Name, GeneratorExporters.ToC(_generator, AssetPlatformId), _generatorStatus,
            _generator.StaticBytes(), "retro_gen.h", "retro_gen.c");
    }
}
