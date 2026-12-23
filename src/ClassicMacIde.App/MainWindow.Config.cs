
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;
using Microsoft.Win32;

namespace ClassicMacIde.App;

public partial class MainWindow
{
    private ConfigDocument _config = ConfigDocument.Sample();
    private TabItem? _configTab;
    private string? _configPath;
    private TextBlock _configStatus = null!, _configTestStatus = null!;
    private StackPanel _configInspector = null!;
    private Grid _configMatrix = null!;
    private DataGrid _configSettings = null!;
    private ConfigOptionsCanvas _configPreview = null!;
    private TextBox _configAction = null!;
    private (int Player, string Action, string Device)? _configCapture;
    private bool _configTesting;
    private uint _activeControllerButtons;
    private bool _configBuilding;

    private void InitializeConfigEditor()
    {
        _configStatus = GameStatus();
        _configTestStatus = GameStatus();
        _configMatrix = new Grid { Margin = new Thickness(4) };
        _configMatrix.PreviewKeyDown += ConfigKeyDown;
        _configSettings = AssetGrid(false, ("ID", "Id"), ("Label", "Label"), ("Type", "Type"), ("Choices", "Choices"),
            ("Min", "Min"), ("Max", "Max"), ("Default", "DefaultNumber"));
        _configSettings.Height = 160;
        AssetEditCommitted(_configSettings, () =>
        {
            foreach (var setting in _config.Settings) setting.DefaultNumber = setting.DefaultNumber;
            RefreshConfig();
        });
        _configAction = new TextBox { MinWidth = 100, Margin = new Thickness(2), ToolTip = "New action ID" };
        _configPreview = new ConfigOptionsCanvas { MinHeight = 170 };
        var body = AssetPane();
        var actions = new WrapPanel();
        actions.Children.Add(_configAction);
        actions.Children.Add(GameButton("Add action", (_, _) =>
        {
            var id = _configAction.Text.Trim();
            if (_config.Actions.Count >= 16 || string.IsNullOrEmpty(id) || _config.Actions.Any(a => a.Id == id)) return;
            _config.Actions.Add(new() { Id = id });
            _configAction.Clear();
            RefreshConfig();
        }));
        actions.Children.Add(GameButton("Remove action", (_, _) =>
        {
            var id = _configAction.Text.Trim();
            _config.Actions.RemoveAll(a => a.Id == id);
            _config.Bindings.RemoveAll(b => b.Action == id);
            _configAction.Clear();
            RefreshConfig();
        }));
        body.Children.Add(actions);
        body.Children.Add(_configMatrix);
        AssetHeading(body, "Settings");
        var settings = new WrapPanel();
        foreach (var type in new[] { "choice", "number", "bool" })
            settings.Children.Add(GameButton("Add " + type, (_, _) =>
            {
                if (_config.Settings.Count == 32) return;
                var index = 1;
                while (_config.Settings.Any(s => s.Id == "setting" + index)) index++;
                _config.Settings.Add(new()
                {
                    Id = "setting" + index, Label = "Setting " + index, Type = type,
                    Default = type == "bool" ? new ConfigValue(0, true) : new ConfigValue(0, false),
                });
                BindConfigSettings();
                RefreshConfig();
            }));
        settings.Children.Add(GameButton("Remove setting", (_, _) =>
        {
            if (_configSettings.SelectedItem is not ConfigSetting item) return;
            _config.Settings.Remove(item);
            BindConfigSettings();
            RefreshConfig();
        }));
        body.Children.Add(settings);
        body.Children.Add(_configSettings);
        body.Children.Add(_configPreview);
        _configTab = new TabItem
        {
            Header = "Config", Visibility = Visibility.Collapsed,
            Content = AssetEditorLayout(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, _configStatus,
                GameButton("New", (_, _) => LoadConfig(ConfigDocument.Sample(AssetPlatformId), null)),
                GameButton("Load", (_, _) => AssetEditorAction(_configStatus, () => { if (PickAsset("Config documents", ConfigDocument.FileExtension) is { } path) OpenConfig(path); })),
                GameButton("Save", (_, _) => AssetEditorAction(_configStatus, () => SaveEditorAsset(GameAssetName(_config.Name, "options"), ConfigDocument.FileExtension, ref _configPath, _config.ToJson(), _configStatus))),
                GameButton("Validate", (_, _) => ValidateConfig()),
                GameButton("Export C", (_, _) => AssetEditorAction(_configStatus, ExportConfig)),
                GameButton("WASD + arrows", (_, _) => ApplyConfigPreset("WASD + arrows")),
                GameButton("Joystick only", (_, _) => ApplyConfigPreset("Joystick only")),
                GameButton("Import preset", (_, _) => AssetEditorAction(_configStatus, ImportConfigPreset)),
                GameButton("Export preset", (_, _) => AssetEditorAction(_configStatus, ExportConfigPreset)),
                GameButton("Test input", (_, _) =>
                {
                    _configCapture = null;
                    _configTesting = !_configTesting;
                    _configTestStatus.Text = _configTesting ? "Testing keyboard and controllers…" : "";
                    if (_configTesting && _configMatrix.Children.OfType<Button>().FirstOrDefault() is { } cell)
                    {
                        cell.Focus();
                        _configCapture = null;
                    }
                }), _configTestStatus),
        };
        _configTab.PreviewKeyDown += (_, e) => { if (_configTesting) ConfigKeyDown(_configTab, e); };
        WorkspaceTabs.Items.Add(_configTab);

        _configInspector = AssetPane();
        BuildConfigInspector();
        RegisterAssetPane(DockIds.ConfigInspector, _configInspector);
        var poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(35) };
        poll.Tick += (_, _) => PollConfigControllers();
        _configMatrix.IsVisibleChanged += (_, _) =>
        {
            if (_configMatrix.IsVisible) poll.Start();
            else { poll.Stop(); _configCapture = null; _configTesting = false; _configTestStatus.Text = ""; }
        };
        LoadConfig(_config, null);
    }

    private void BuildConfigInspector()
    {
        _configInspector.Children.Clear();
        var modes = ConfigDocument.Modes.Where(mode => mode switch
        {
            "split" => ConfigDocument.SupportsSplit(AssetPlatformId),
            "link" => ConfigDocument.MaxBaud(AssetPlatformId) > 0,
            _ => true,
        }).ToArray();
        AssetField(_configInspector, "Name", "Name", RefreshConfig);
        AssetField(_configInspector, "Min players", "Players.Min", RefreshConfig, "1–4");
        AssetField(_configInspector, "Max players", "Players.Max", RefreshConfig, "1–4");
        AssetField(_configInspector, "Mode", "Players.Mode", RefreshConfig, options: modes);
        if (ConfigDocument.MaxBaud(AssetPlatformId) == 0) return;
        AssetHeading(_configInspector, "Serial");
        AssetField(_configInspector, "Enabled", "Serial.Enabled", RefreshConfig, toggle: true);
        AssetField(_configInspector, "Port", "Serial.Port", RefreshConfig, "1 Modem, 2 Printer");
        AssetField(_configInspector, "Baud", "Serial.Baud", RefreshConfig, string.Join(", ", ConfigDocument.BaudRates));
    }

    private void OpenConfig(string path)
    {
        var config = ConfigDocument.FromJson(ReadWorkspaceAsset(path, EditorIds.Config));
        if (!_readingWorkspace && !ShowIdeWindow(EditorIds.Config)) return;
        LoadConfig(config, path);
        TrackWorkspaceAsset(path, EditorIds.Config, () => _config.ToJson());
    }

    private void LoadConfig(ConfigDocument config, string? path)
    {
        _config = config;
        _configPath = path;
        _configCapture = null;
        _configTesting = false;
        BuildConfigInspector();
        _configInspector.DataContext = config;
        BindConfigSettings();
        RefreshConfig();
    }

    private void BindConfigSettings() => _configSettings.ItemsSource = _config.Settings.ToArray();

    private void RefreshConfig()
    {
        if (_configBuilding) return;
        _configBuilding = true;
        try
        {
            BuildConfigMatrix();
            _configPreview.Settings = _config.Settings;
            _configPreview.Charset = _charset;
            _configPreview.InvalidateVisual();
            var errors = _config.Validate(AssetPlatformId);
            var warnings = _config.PortabilityWarnings(AssetPlatformId);
            _configStatus.Text = errors.FirstOrDefault() ?? warnings.FirstOrDefault() ?? EditorAssetExport.SizeLine(_config.StaticBytes(), AssetPlatformId);
        }
        finally { _configBuilding = false; }
    }

    private void BuildConfigMatrix()
    {
        var matrix = _configMatrix;
        matrix.Children.Clear();
        matrix.RowDefinitions.Clear();
        matrix.ColumnDefinitions.Clear();
        var players = Math.Clamp(_config.Players.Max, 1, 4);
        for (var c = 0; c <= players; c++) matrix.ColumnDefinitions.Add(new ColumnDefinition { Width = new(1, GridUnitType.Star), MinWidth = 80 });
        matrix.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Put(new TextBlock { Text = "Action / device", Margin = new Thickness(4), FontWeight = FontWeights.SemiBold }, 0, 0);
        for (var p = 1; p <= players; p++) Put(new TextBlock { Text = $"Player {p}", Margin = new Thickness(4), FontWeight = FontWeights.SemiBold }, 0, p);
        var conflicts = _config.Conflicts();
        var devices = ConfigDocument.Devices.Where(d => ConfigDocument.SupportsDevice(AssetPlatformId, d) || _config.Bindings.Any(b => b.Device == d)).ToArray();
        foreach (var action in _config.Actions.Select(a => a.Id).Distinct(StringComparer.Ordinal))
        foreach (var device in devices)
        {
            var row = matrix.RowDefinitions.Count;
            matrix.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Put(new TextBlock { Text = action + " / " + device, Margin = new Thickness(4), TextTrimming = TextTrimming.CharacterEllipsis }, row, 0);
            for (var p = 1; p <= players; p++)
            {
                var cell = (Player: p, Action: action, Device: device);
                var bindings = _config.Bindings.Select((binding, index) => (binding, index))
                    .Where(b => Matches(b.binding, cell)).ToArray();
                var text = bindings.Length == 0 ? "+" : string.Join(", ", bindings.Select(b => b.binding.Key ?? ButtonName(b.binding.Button.GetValueOrDefault())));
                var button = GameButton(text, (_, _) =>
                {
                    _configCapture = cell;
                    _configTesting = false;
                    _configTestStatus.Text = $"Capture {device} for player {cell.Player} / {action}. Delete clears the cell.";
                });
                button.Tag = cell;
                button.ToolTip = "Click to capture, or right-click to clear";
                if (device == "keyboard") button.PreviewMouseRightButtonUp += (_, e) => { ClearConfigCell(cell); e.Handled = true; };
                var bad = bindings.FirstOrDefault(b => conflicts.ContainsKey(b.index));
                if (bad.binding is not null)
                {
                    button.BorderBrush = Brushes.IndianRed;
                    button.BorderThickness = new Thickness(2);
                    button.ToolTip = conflicts[bad.index];
                }
                else if (!ConfigDocument.SupportsDevice(AssetPlatformId, device))
                {
                    button.BorderBrush = Brushes.DarkOrange;
                    button.ToolTip = $"{device} is unavailable on {AssetPlatformId}. Right-click to remove the binding.";
                }
                if (device != "keyboard")
                {
                    var choices = new ContextMenu();
                    foreach (var code in Enumerable.Range(1, 8).Where(code => ConfigDocument.ValidButton(device, code)))
                    {
                        var item = new MenuItem { Header = ButtonName(code) };
                        item.Click += (_, _) => SetConfigCell(cell, null, code);
                        choices.Items.Add(item);
                    }
                    var clear = new MenuItem { Header = "Clear binding" };
                    clear.Click += (_, _) => ClearConfigCell(cell);
                    choices.Items.Add(clear);
                    button.ContextMenu = choices;
                }
                Put(button, row, p);
            }
        }

        void Put(UIElement element, int row, int column)
        {
            Grid.SetRow(element, row);
            Grid.SetColumn(element, column);
            matrix.Children.Add(element);
        }
    }

    private static string ButtonName(int code) => code switch { 5 => "Up", 6 => "Down", 7 => "Left", 8 => "Right", _ => $"Button {code}" };
    private static bool Matches(ConfigBinding b, (int Player, string Action, string Device) c) =>
        b.Player == c.Player && b.Action == c.Action && b.Device == c.Device;

    private void ClearConfigCell((int Player, string Action, string Device) cell)
    {
        _config.Bindings.RemoveAll(b => Matches(b, cell));
        _configCapture = null;
        _configTestStatus.Text = "";
        RefreshConfig();
    }

    private void SetConfigCell((int Player, string Action, string Device) cell, string? key, int? button)
    {
        _config.Bindings.RemoveAll(b => Matches(b, cell));
        _config.Bindings.Add(new() { Player = cell.Player, Action = cell.Action, Device = cell.Device, Key = key, Button = button });
        _configCapture = null;
        _configTestStatus.Text = "";
        RefreshConfig();
    }

    private void ConfigKeyDown(object sender, KeyEventArgs e)
    {
        if (_configCapture is { } cell)
        {
            if (e.Key == Key.Delete) { ClearConfigCell(cell); e.Handled = true; return; }
            if (cell.Device != "keyboard") return;
            var key = HostKey(e.Key == Key.System ? e.SystemKey : e.Key);
            if (ConfigDocument.KeyCode(key) == 0) return;
            SetConfigCell(cell, key, null);
            e.Handled = true;
        }
        else if (_configTesting && HostKey(e.Key) is { } key && ConfigDocument.KeyCode(key) != 0)
        {
            ShowConfigActions(_config.Bindings.Where(b => b.Device == "keyboard" && ConfigDocument.KeyCode(b.Key) == ConfigDocument.KeyCode(key)), key);
            e.Handled = true;
        }
    }

    private static string? HostKey(Key key)
    {
        if (key is >= Key.D0 and <= Key.D9) return ((char)('0' + key - Key.D0)).ToString();
        if (key is >= Key.NumPad0 and <= Key.NumPad9) return ((char)('0' + key - Key.NumPad0)).ToString();
        if (key is >= Key.A and <= Key.Z || key is >= Key.F1 and <= Key.F10 ||
            key is Key.Up or Key.Down or Key.Left or Key.Right or Key.Enter or Key.Space) return key.ToString().ToUpperInvariant();
        return key == Key.Escape ? "ESC" : null;
    }

    private void PollConfigControllers()
    {
        if (!_configTesting && _configCapture is null) { _activeControllerButtons = 0; return; }
        uint all = 0;
        for (uint controller = 0; controller < 2; controller++)
        {
            if (XInputGetState(controller, out var state) != 0) continue;
            uint buttons = 0;
            if ((state.Buttons & 0x1000) != 0) buttons |= 1U;
            if ((state.Buttons & 0x2000) != 0) buttons |= 2U;
            if ((state.Buttons & 1) != 0 || state.Y > 16000) buttons |= 1U << 4;
            if ((state.Buttons & 2) != 0 || state.Y < -16000) buttons |= 1U << 5;
            if ((state.Buttons & 4) != 0 || state.X < -16000) buttons |= 1U << 6;
            if ((state.Buttons & 8) != 0 || state.X > 16000) buttons |= 1U << 7;
            all |= buttons << (int)(controller * 8);
            var newly = buttons & ~(_activeControllerButtons >> (int)(controller * 8));
            var device = "joystick" + (controller + 1).ToString(CultureInfo.InvariantCulture);
            if (_configCapture is { } cell && (cell.Device == device || cell.Device == "paddle"))
            {
                var code = Enumerable.Range(1, 8).FirstOrDefault(i => (newly & (1U << (i - 1))) != 0 && ConfigDocument.ValidButton(cell.Device, i));
                if (code > 0) SetConfigCell(cell, null, code);
            }
            if (_configTesting && newly != 0)
                ShowConfigActions(_config.Bindings.Where(b => (b.Device == device || b.Device == "paddle") && b.Button is >= 1 and <= 8 &&
                    (buttons & (1U << (b.Button.Value - 1))) != 0), device);
        }
        _activeControllerButtons = all;
    }

    private void ShowConfigActions(IEnumerable<ConfigBinding> bindings, string input)
    {
        var actions = bindings.Select(b => $"P{b.Player} {b.Action}").Distinct().ToArray();
        _configTestStatus.Text = input + " · " + (actions.Length == 0 ? "Unbound" : string.Join(", ", actions));
    }

    private void ApplyConfigPreset(string preset)
    {
        _config.Bindings = _config.Preset(preset);
        RefreshConfig();
    }

    private void ImportConfigPreset()
    {
        if (PickAsset("Binding presets", ".json") is not { } path) return;
        _config.Bindings = JsonSerializer.Deserialize<List<ConfigBinding>>(File.ReadAllText(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException("The preset is empty.");
        RefreshConfig();
    }

    private void ExportConfigPreset()
    {
        var dialog = new SaveFileDialog { Filter = "Binding presets|*.json", DefaultExt = ".json", FileName = _config.Name + "-bindings.json" };
        if (dialog.ShowDialog(this) != true) return;
        File.WriteAllText(dialog.FileName, JsonSerializer.Serialize(_config.Bindings, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
        _configStatus.Text = "Saved " + Path.GetFileName(dialog.FileName);
    }

    private void ValidateConfig()
    {
        var lines = _config.Validate(AssetPlatformId).Concat(_config.PortabilityWarnings(AssetPlatformId)).ToList();
        if (lines.Count == 0) lines.Add("Configuration is valid.");
        MessageBox.Show(this, string.Join(Environment.NewLine, lines), "Config validation");
    }

    private void ExportConfig()
    {
        CheckEditorAssetSet(ConfigDocument.FileExtension, _configPath, _config.Name, _config.StaticBytes());
        WriteEditorExport("cfg_" + _config.Name, ConfigExporters.ToC(_config, AssetPlatformId), _configStatus,
            _config.StaticBytes(), "retro_input.h", "retro_input.c", "retro_options.c");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ConfigController
    {
        public uint Packet;
        public ushort Buttons;
        public byte LeftTrigger, RightTrigger;
        public short X, Y, RightX, RightY;
    }

    [DllImport("xinput1_4.dll")]
    private static extern uint XInputGetState(uint controller, out ConfigController state);
}
