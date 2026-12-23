using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core.Platforms.Ultimate;

namespace ClassicMacIde.App;

/// <summary>
/// Address, board model, requested speed and network password of the Commodore 64 Ultimate that "Run on hardware" deploys to.
/// The password goes to the Windows Credential Manager, never to the settings file or a project; "Test connection"
/// calls <c>GET /v1/info</c> with the values typed in the dialog.
/// </summary>
public sealed class UltimateSettingsWindow : Window
{
    private readonly TextBox _address = new();
    private readonly ComboBox _board = new() { ItemsSource = new[] { UltimateBoards.U64, UltimateBoards.Elite2 } };
    private readonly ComboBox _speed = new() { ItemsSource = Enumerable.Range(0, 16).ToArray() };
    private readonly TextBlock _speedLabel = new() { Opacity = 0.7, FontSize = 11 };
    private readonly CheckBox _apply = new() { Content = "Send the speed to the device before running", Margin = new Thickness(0, 6, 0, 0) };
    private readonly TextBox _deviceFile = new();
    private readonly PasswordBox _password = new();
    private readonly TextBlock _result = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly string _storedPassword;

    public UltimateSettingsWindow(string address, string board, int speedIndex, bool applySpeed, string deviceFile, string? storedPassword)
    {
        Title = "Commodore 64 Ultimate settings";
        Width = 520;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        _storedPassword = storedPassword ?? string.Empty;
        _address.Text = address;
        _board.SelectedItem = board == UltimateBoards.Elite2 ? UltimateBoards.Elite2 : UltimateBoards.U64;
        _speed.SelectedItem = Math.Clamp(speedIndex, 0, 15);
        _apply.IsChecked = applySpeed;
        _deviceFile.Text = deviceFile;
        _board.SelectionChanged += (_, _) => UpdateSpeedLabel();
        _speed.SelectionChanged += (_, _) => UpdateSpeedLabel();
        UpdateSpeedLabel();

        var panel = new StackPanel { Margin = new Thickness(16) };
        void Add(string label, UIElement control, string? hint = null)
        {
            panel.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 2) });
            panel.Children.Add(control);
            if (hint is not null)
            {
                panel.Children.Add(new TextBlock { Text = hint, Opacity = 0.7, TextWrapping = TextWrapping.Wrap, FontSize = 11 });
            }
        }

        Add("Device address", _address, "Host name or IP address of the Ultimate (for example 192.168.1.64). Needs firmware 3.11 or newer; 3.12 for a network password.");
        Add("Board model", _board, "u64 = Ultimate 64 and Commodore 64 Ultimate (1 to 48 MHz); elite2 = Ultimate 64 Elite-II (1 to 64 MHz). The speed index means a different clock on each.");
        Add("Requested speed index", _speed);
        panel.Children.Add(_speedLabel);
        panel.Children.Add(_apply);
        Add("Network password", _password, !string.IsNullOrEmpty(_storedPassword)
            ? "A password is stored in the Windows Credential Manager. Leave empty to keep it; type a new one to replace it."
            : "Stored in the Windows Credential Manager, never in the project or the settings file. Leave empty when the device has none.");
        Add("File on the device (optional)", _deviceFile, "A copy of the program on the device's USB stick or /flash (for example /USB0/game.prg), used when the device does not accept an upload.");

        var test = new Button { Content = "Test connection", Width = 120, Margin = new Thickness(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        test.Click += async (_, _) => await TestConnectionAsync(test);
        panel.Children.Add(test);
        panel.Children.Add(_result);
        panel.Children.Add(new TextBlock
        {
            Text = "VICE does not emulate the Ultimate's turbo registers: in the emulator a program runs at 1 MHz. Speed is tested on the device.",
            Opacity = 0.7, TextWrapping = TextWrapping.Wrap, FontSize = 11, Margin = new Thickness(0, 8, 0, 0),
        });

        var save = new Button { Content = "Save", IsDefault = true, Width = 80, Margin = new Thickness(0, 0, 8, 0) };
        save.Click += (_, _) => DialogResult = true;
        var cancel = new Button { Content = "Cancel", IsCancel = true, Width = 80 };
        panel.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 16, 0, 0),
            Children = { save, cancel },
        });
        Content = panel;
    }

    public string Address => _address.Text.Trim();

    public string Board => _board.SelectedItem as string ?? UltimateBoards.U64;

    public int SpeedIndex => _speed.SelectedItem is int index ? index : 10;

    public bool ApplySpeed => _apply.IsChecked == true;

    public string DeviceFile => _deviceFile.Text.Trim();

    /// <summary>A new password, or null when the field was left empty (keep the stored one).</summary>
    public string? NewPassword => string.IsNullOrEmpty(_password.Password) ? null : _password.Password;

    private void UpdateSpeedLabel() =>
        _speedLabel.Text = $"Index {SpeedIndex} = {UltimateBoards.Mhz(Board, SpeedIndex)} MHz on the {(Board == UltimateBoards.Elite2 ? "Elite-II" : "U64")}.";

    private async Task TestConnectionAsync(Button button)
    {
        button.IsEnabled = false;
        _result.Text = "Connecting...";
        try
        {
            using var runner = new UltimateRunner(Address, NewPassword ?? _storedPassword);
            var info = await runner.GetInfoAsync();
            _result.Text = $"Connected: {info.Product}, firmware {info.FirmwareVersion}." + (info.FirmwareWarning is { } warning ? " " + warning : "");
        }
        catch (UltimateDeviceException error)
        {
            _result.Text = error.Message;
        }
        catch (ArgumentException error)
        {
            _result.Text = error.Message;
        }
        finally
        {
            button.IsEnabled = true;
        }
    }
}
