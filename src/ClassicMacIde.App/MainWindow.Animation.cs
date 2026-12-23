using ClassicMacIde.Core.Platforms;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.App;

/// <summary>
/// The Animation tab: character states, frame sequences with hit/hurt boxes, transitions and move list,
/// stored as <c>.cmanim</c> beside the sprite dataset it references. Exports C tables per platform.
/// </summary>
public partial class MainWindow
{
    private TabItem? _animTab;
    private AnimationSet _animSet = AnimationSamples.Fighter();
    private SpriteDataset _animSprites = AnimationSamples.FighterSprites();
    private AnimationCanvasControl? _animCanvas;
    private ListBox? _animStates;
    private ListBox? _animFrames;
    private DataGrid? _animTransitions;
    private TextBox? _animIssues;
    private TextBlock? _animStatus;
    private ComboBox? _animHz;
    private ComboBox? _animKind;
    private CheckBox? _animLoop;
    private CheckBox? _animAttackBox;
    private CheckBox? _animOnion;
    private readonly Dictionary<string, TextBox> _animFields = [];
    private DispatcherTimer? _animTimer;
    private int _animPlayFrame;
    private int _animPlayTicks;
    private bool _animRefreshing;

    private AnimCharacter AnimCharacter => _animSet.Characters[0];

    private AnimState? AnimState => _animStates?.SelectedItem as AnimState;

    private AnimFrame? AnimFrameSel => _animFrames?.SelectedItem as AnimFrame;

    private void InitializeAnimationEditor()
    {
        _animCanvas = new AnimationCanvasControl();
        _animStates = new ListBox { Width = 170, DisplayMemberPath = nameof(AnimState.Name), Margin = new Thickness(4), MinHeight = 120 };
        _animFrames = new ListBox { Margin = new Thickness(4), Height = 70, ItemTemplate = FrameTemplate() };
        ScrollViewer.SetHorizontalScrollBarVisibility(_animFrames, ScrollBarVisibility.Auto);
        _animFrames.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(StackPanel)) { Name = "p" });
        ((FrameworkElementFactory)_animFrames.ItemsPanel.VisualTree).SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        _animTransitions = new DataGrid { AutoGenerateColumns = true, CanUserAddRows = true, Height = 150, Margin = new Thickness(4), MinWidth = 300 };
        _animIssues = new TextBox { IsReadOnly = true, Height = 90, Margin = new Thickness(4), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, TextWrapping = TextWrapping.Wrap };
        _animStatus = new TextBlock { Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        _animStatus.SetResourceReference(TextBlock.ForegroundProperty, "Theme.MutedText");
        _animHz = new ComboBox { ItemsSource = new[] { 50, 60 }, SelectedItem = 60, Margin = new Thickness(4), ToolTip = "Export tick rate: 50 PAL, 60 NTSC" };
        _animKind = new ComboBox { ItemsSource = Enum.GetValues<HitBoxKind>(), SelectedIndex = 0, Margin = new Thickness(4) };
        _animLoop = new CheckBox { Content = "Loop", Margin = new Thickness(6), VerticalAlignment = VerticalAlignment.Center };
        _animAttackBox = new CheckBox { Content = "Attack data", Margin = new Thickness(6), VerticalAlignment = VerticalAlignment.Center };
        _animOnion = new CheckBox { Content = "Onion skin", IsChecked = true, Margin = new Thickness(6), VerticalAlignment = VerticalAlignment.Center };

        Button Make(string text, RoutedEventHandler handler)
        {
            var button = new Button { Content = text, Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2) };
            button.Click += handler;
            return button;
        }

        var toolbar = new WrapPanel { Margin = new Thickness(4) };
        foreach (UIElement element in new UIElement[]
        {
            new TextBlock { Text = "Hz", VerticalAlignment = VerticalAlignment.Center }, _animHz,
            Make("New sample fighter", (_, _) => LoadAnimationSample()),
            Make("Load", LoadAnimation_Click), Make("Save", SaveAnimation_Click), Make("Export C", ExportAnimation_Click),
            Make("Import .air", ImportAir_Click), Make("Export .air", ExportAir_Click),
            Make("Play / stop", (_, _) => ToggleAnimationPlayback()), Make("Validate", (_, _) => RefreshAnimationIssues()),
            _animOnion, _animStatus,
        })
        {
            toolbar.Children.Add(element);
        }

        var left = new DockPanel { Width = 190 };
        var stateButtons = new WrapPanel();
        stateButtons.Children.Add(Make("+ state", (_, _) => AddAnimationState()));
        stateButtons.Children.Add(Make("- state", (_, _) => RemoveAnimationState()));
        DockPanel.SetDock(stateButtons, Dock.Top);
        left.Children.Add(stateButtons);
        DockPanel.SetDock(_animLoop, Dock.Top);
        left.Children.Add(_animLoop);
        left.Children.Add(_animStates);

        var frameButtons = new WrapPanel();
        foreach (var button in new[]
        {
            Make("+ frame", (_, _) => { if (AnimState is { } s) { s.Frames.Add(AnimFrameSel?.Clone() ?? new AnimFrame()); SelectFrame(s.Frames.Count - 1); } }),
            Make("- frame", (_, _) => { if (AnimState is { Frames.Count: > 1 } s && AnimFrameSel is { } f) { s.Frames.Remove(f); SelectFrame(0); } }),
            Make("+ box", (_, _) => { if (AnimFrameSel is { } f) { var box = new HitBox { Kind = (HitBoxKind)_animKind!.SelectedItem, X = 8, Y = 8, Width = 12, Height = 12 }; f.Boxes.Add(box); _animCanvas!.Selected = box; RefreshAnimationCanvas(); } }),
            Make("- box", (_, _) => { if (AnimFrameSel is { } f && _animCanvas!.Selected is { } b) { f.Boxes.Remove(b); _animCanvas.Selected = null; RefreshAnimationCanvas(); } }),
        })
        {
            frameButtons.Children.Add(button);
        }

        frameButtons.Children.Add(_animKind);
        var fields = new WrapPanel();
        foreach (var (key, label) in new[] { ("sprite", "Sprite frame"), ("ticks", "Ticks"), ("ox", "Offset X"), ("oy", "Offset Y"), ("dmg", "Damage"), ("kx", "Knock X"), ("ky", "Knock Y"), ("stun", "Hit stun") })
        {
            var box = new TextBox { Width = 46, Margin = new Thickness(2, 0, 8, 0) };
            box.LostFocus += (_, _) => ApplyAnimationFields();
            box.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) { ApplyAnimationFields(); } };
            _animFields[key] = box;
            fields.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
            fields.Children.Add(box);
        }

        fields.Children.Add(_animAttackBox);
        _animAttackBox.Click += (_, _) => ApplyAnimationFields();
        _animLoop.Click += (_, _) => { if (AnimState is { } s && !_animRefreshing) { s.Loop = _animLoop.IsChecked == true; } };

        var center = new DockPanel { Margin = new Thickness(4) };
        foreach (var element in new UIElement[] { frameButtons, fields, _animFrames })
        {
            DockPanel.SetDock(element, Dock.Top);
            center.Children.Add(element);
        }

        var bottom = new DockPanel();
        DockPanel.SetDock(_animTransitions, Dock.Left);
        bottom.Children.Add(_animTransitions);
        bottom.Children.Add(_animIssues);
        DockPanel.SetDock(bottom, Dock.Bottom);
        center.Children.Add(bottom);
        center.Children.Add(new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _animCanvas });

        var layout = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        DockPanel.SetDock(left, Dock.Left);
        layout.Children.Add(toolbar);
        layout.Children.Add(left);
        layout.Children.Add(center);

        _animStates.SelectionChanged += (_, _) => ShowAnimationState();
        _animFrames.SelectionChanged += (_, _) => ShowAnimationFrame();
        _animCanvas.BoxesChanged += (_, _) => RefreshAnimationFields();
        _animTransitions.CellEditEnding += (_, _) => Dispatcher.BeginInvoke(RefreshAnimationIssues, DispatcherPriority.Background);
        _animTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1000.0 / 60) };
        _animTimer.Tick += (_, _) => TickAnimationPlayback();

        _animTab = new TabItem { Header = "Animation", Content = layout };
        WorkspaceTabs.Items.Add(_animTab);
        LoadAnimationSample();
        ApplyAnimationEditorVisibility();
    }

    private static DataTemplate FrameTemplate()
    {
        var text = new FrameworkElementFactory(typeof(TextBlock));
        text.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(".") { Converter = new FrameLabelConverter() });
        text.SetValue(FrameworkElement.MarginProperty, new Thickness(6, 2, 6, 2));
        return new DataTemplate { VisualTree = text };
    }

    private sealed class FrameLabelConverter : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
            value is AnimFrame f ? $"#{f.SpriteFrame}\n{f.DurationTicks}t{(f.Attack is null ? "" : " *")}" : "";

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
    }

    private void ApplyAnimationEditorVisibility()
    {
        if (_animTab is null)
        {
            return;
        }

        _animTab.Visibility = AnimationEditorAvailability.IsAvailable(AssetPlatformId) ? Visibility.Visible : Visibility.Collapsed;
        _animHz!.SelectedItem = AnimationEditorAvailability.DefaultHz(AssetPlatformId);
        if (_animTab.Visibility != Visibility.Visible)
        {
            _animTimer?.Stop();
        }
    }

    private void LoadAnimationSample()
    {
        _animSet = AnimationSamples.Fighter();
        _animSprites = AnimationSamples.FighterSprites();
        BindAnimationSet();
    }

    private void BindAnimationSet()
    {
        _animRefreshing = true;
        _animStates!.ItemsSource = null;
        _animStates.ItemsSource = AnimCharacter.States;
        _animRefreshing = false;
        _animStates.SelectedIndex = 0;
        RefreshAnimationIssues();
    }

    private void ShowAnimationState()
    {
        _animRefreshing = true;
        _animFrames!.ItemsSource = null;
        _animFrames.ItemsSource = AnimState?.Frames;
        _animTransitions!.ItemsSource = AnimState?.Transitions;
        _animLoop!.IsChecked = AnimState?.Loop;
        _animRefreshing = false;
        _animFrames.SelectedIndex = AnimState is { Frames.Count: > 0 } ? 0 : -1;
    }

    private void SelectFrame(int index)
    {
        _animFrames!.Items.Refresh();
        _animFrames.SelectedIndex = index;
        ShowAnimationFrame();
    }

    private void ShowAnimationFrame()
    {
        _animCanvas!.Selected = null;
        RefreshAnimationCanvas();
    }

    private void RefreshAnimationCanvas()
    {
        var sprite = _animSprites.Sprites.FirstOrDefault(s => s.Name == AnimCharacter.Sprite) ?? _animSprites.Sprites.FirstOrDefault();
        _animCanvas!.Sprite = sprite;
        _animCanvas.Palette = _animSprites.Palette;
        _animCanvas.Frame = AnimFrameSel;
        var index = AnimState?.Frames.IndexOf(AnimFrameSel!) ?? -1;
        _animCanvas.Onion = _animOnion!.IsChecked == true && index > 0 ? AnimState!.Frames[index - 1] : null;
        _animCanvas.InvalidateMeasure();
        _animCanvas.InvalidateVisual();
        RefreshAnimationFields();
    }

    private void RefreshAnimationFields()
    {
        _animRefreshing = true;
        var frame = AnimFrameSel;
        var attack = frame?.Attack;
        string V(int? value) => value?.ToString() ?? string.Empty;
        _animFields["sprite"].Text = V(frame?.SpriteFrame);
        _animFields["ticks"].Text = V(frame?.DurationTicks);
        _animFields["ox"].Text = V(frame?.OffsetX);
        _animFields["oy"].Text = V(frame?.OffsetY);
        _animFields["dmg"].Text = V(attack?.Damage);
        _animFields["kx"].Text = V(attack?.KnockbackX);
        _animFields["ky"].Text = V(attack?.KnockbackY);
        _animFields["stun"].Text = V(attack?.HitStunTicks);
        _animAttackBox!.IsChecked = attack is not null;
        _animStatus!.Text = _animCanvas!.Selected is { } box ? $"{box.Kind} box {box.X},{box.Y} {box.Width}x{box.Height}" : "Drag boxes; drag the corner of the selected box to resize.";
        _animRefreshing = false;
    }

    private void ApplyAnimationFields()
    {
        if (_animRefreshing || AnimFrameSel is not { } frame)
        {
            return;
        }

        int Num(string key, int fallback) => int.TryParse(_animFields[key].Text, out var n) ? n : fallback;
        frame.SpriteFrame = Math.Max(0, Num("sprite", frame.SpriteFrame));
        frame.DurationTicks = Math.Max(1, Num("ticks", frame.DurationTicks));
        frame.OffsetX = Num("ox", frame.OffsetX);
        frame.OffsetY = Num("oy", frame.OffsetY);
        if (_animAttackBox!.IsChecked == true)
        {
            frame.Attack ??= new AttackData();
            frame.Attack.Damage = Math.Max(0, Num("dmg", frame.Attack.Damage));
            frame.Attack.KnockbackX = Num("kx", frame.Attack.KnockbackX);
            frame.Attack.KnockbackY = Num("ky", frame.Attack.KnockbackY);
            frame.Attack.HitStunTicks = Math.Max(0, Num("stun", frame.Attack.HitStunTicks));
        }
        else
        {
            frame.Attack = null;
        }

        _animFrames!.Items.Refresh();
        RefreshAnimationCanvas();
        RefreshAnimationIssues();
    }

    private void AddAnimationState()
    {
        var n = AnimCharacter.States.Count + 1;
        while (AnimCharacter.Find("state" + n) is not null)
        {
            n++;
        }

        AnimCharacter.States.Add(new AnimState { Name = "state" + n, Frames = [new AnimFrame()], Transitions = [new AnimTransition { Trigger = "end", Target = AnimCharacter.InitialState }] });
        BindAnimationSet();
        _animStates!.SelectedIndex = AnimCharacter.States.Count - 1;
    }

    private void RemoveAnimationState()
    {
        if (AnimState is { } state && state.Name != AnimCharacter.InitialState)
        {
            AnimCharacter.States.Remove(state);
            AnimCharacter.Moves.RemoveAll(m => m.State == state.Name);
            foreach (var other in AnimCharacter.States)
            {
                other.Transitions.RemoveAll(t => t.Target == state.Name);
            }

            BindAnimationSet();
        }
    }

    private void RefreshAnimationIssues()
    {
        if (_animIssues is null || _animSet.Characters.Count == 0)
        {
            return;
        }

        var lines = new List<string>();
        try
        {
            _animSet.Validate(_animSprites);
            lines.AddRange(AnimCharacter.Analyze().Select(i => i.ToString()));
            foreach (var state in AnimCharacter.States)
            {
                var data = FrameData.Of(state);
                if (data.Active > 0)
                {
                    lines.Add($"{state.Name}: startup {data.Startup}, active {data.Active}, recovery {data.Recovery} ticks");
                }
            }
        }
        catch (InvalidDataException error)
        {
            lines.Insert(0, "Error: " + error.Message);
        }

        _animIssues.Text = string.Join(Environment.NewLine, lines);
    }

    private void ToggleAnimationPlayback()
    {
        if (_animTimer!.IsEnabled)
        {
            _animTimer.Stop();
            return;
        }

        _animPlayFrame = 0;
        _animPlayTicks = 0;
        _animTimer.Start();
    }

    private void TickAnimationPlayback()
    {
        if (AnimState is not { Frames.Count: > 0 } state)
        {
            _animTimer!.Stop();
            return;
        }

        if (++_animPlayTicks >= state.Frames[_animPlayFrame].DurationTicks)
        {
            _animPlayTicks = 0;
            _animPlayFrame++;
            if (_animPlayFrame >= state.Frames.Count)
            {
                if (!state.Loop)
                {
                    _animTimer!.Stop();
                    return;
                }

                _animPlayFrame = 0;
            }
        }

        _animCanvas!.Frame = state.Frames[_animPlayFrame];
        _animCanvas.Onion = null;
        _animCanvas.InvalidateVisual();
    }

    private string AnimationFilePath(string extension) => GameWorkspace.ResolveAssetPath(AssetsDirectory!, AnimCharacter.Name + extension);

    private bool AnimationAssetsReady()
    {
        if (AssetsDirectory is null)
        {
            _animStatus!.Text = "Open or save a project first; assets are stored beside it.";
            return false;
        }

        Directory.CreateDirectory(AssetsDirectory);
        return true;
    }

    private void SaveAnimation_Click(object sender, RoutedEventArgs e)
    {
        if (!AnimationAssetsReady())
        {
            return;
        }

        try
        {
            File.WriteAllText(AnimationFilePath(AnimationSet.FileExtension), _animSet.ToJson());
            _animStatus!.Text = "Saved " + AnimCharacter.Name + AnimationSet.FileExtension;
            RefreshProjectTree();
        }
        catch (InvalidDataException error)
        {
            _animStatus!.Text = error.Message;
        }
    }

    private void LoadAnimation_Click(object sender, RoutedEventArgs e)
    {
        if (!AnimationAssetsReady())
        {
            return;
        }

        OpenAnimationAsset(AnimationFilePath(AnimationSet.FileExtension));
    }

    private void OpenAnimationAsset(string path)
    {
        try
        {
            var set = AnimationSet.FromJson(ReadWorkspaceAsset(path, EditorIds.Animation));
            if (set.Characters.Count == 0)
            {
                throw new InvalidDataException("The file has no character.");
            }

            _animSet = set;
            TrackWorkspaceAsset(path, EditorIds.Animation, () => _animSet.ToJson());
            var spritePath = GameWorkspace.ResolveAssetPath(AssetsDirectory!, set.SpriteDataset);
            if (set.SpriteDataset.Length > 0 && File.Exists(spritePath))
            {
                _animSprites = SpriteDataset.FromJson(File.ReadAllText(spritePath));
            }

            BindAnimationSet();
            WorkspaceTabs.SelectedItem = _animTab;
            _animStatus!.Text = "Loaded " + Path.GetFileName(path);
        }
        catch (Exception error) when (error is InvalidDataException or IOException)
        {
            if (_readingWorkspace) throw;
            _animStatus!.Text = "Could not load: " + error.Message;
        }
    }

    private void ExportAnimation_Click(object sender, RoutedEventArgs e)
    {
        if (!AnimationAssetsReady())
        {
            return;
        }

        try
        {
            var path = AnimationFilePath(".anim.h");
            File.WriteAllText(path, AnimationExporters.ToC(_animSet, AnimCharacter, AssetPlatformId, (int)_animHz!.SelectedItem));
            _animStatus!.Text = "Exported " + Path.GetFileName(path);
            RefreshProjectTree();
        }
        catch (ArgumentException error)
        {
            _animStatus!.Text = error.Message;
        }
    }

    private void ExportAir_Click(object sender, RoutedEventArgs e)
    {
        if (AnimationAssetsReady())
        {
            var sprite = _animCanvas!.Sprite;
            File.WriteAllText(AnimationFilePath(".air"), MugenAir.Export(AnimCharacter, null, (sprite?.Width ?? 32) / 2, sprite?.Height ?? 48));
            _animStatus!.Text = "Exported " + AnimCharacter.Name + ".air (Clsn1 attack, Clsn2 hurt boxes; axis at bottom centre)";
        }
    }

    private void ImportAir_Click(object sender, RoutedEventArgs e)
    {
        if (!AnimationAssetsReady())
        {
            return;
        }

        var path = AnimationFilePath(".air");
        if (!File.Exists(path))
        {
            _animStatus!.Text = "Put " + AnimCharacter.Name + ".air in the assets folder first.";
            return;
        }

        try
        {
            var sprite = _animCanvas!.Sprite;
            var imported = MugenAir.Import(File.ReadAllText(path), AnimCharacter.Name, AnimCharacter.Sprite, (sprite?.Width ?? 32) / 2, sprite?.Height ?? 48);
            _animSet.Characters[0] = imported;
            BindAnimationSet();
            _animStatus!.Text = $"Imported {imported.States.Count} actions; sprite frames are numbered by first use.";
        }
        catch (Exception error) when (error is InvalidDataException or IOException or FormatException)
        {
            _animStatus!.Text = "Could not import: " + error.Message;
        }
    }
}
