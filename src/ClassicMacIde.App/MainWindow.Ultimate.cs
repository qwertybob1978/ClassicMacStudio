using System.IO;
using System.Windows;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Toolchains;
using ClassicMacIde.Core.Platforms.Ultimate;

namespace ClassicMacIde.App;

/// <summary>"Run on hardware" for Commodore 64 Ultimate projects: deploys the build over the device's REST API.</summary>
public partial class MainWindow
{
    private const string UltimatePasswordTarget = "ClassicStudio/ultimate-password";

    private SourceBuildPlan? _lastSourcePlan;

    private void UltimateSettings_Click(object sender, RoutedEventArgs e)
    {
        string? stored = null;
        try
        {
            stored = CredentialStore.Read(UltimatePasswordTarget);
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            StatusText.Text = "Could not read the stored password: " + error.Message;
        }

        var dialog = new UltimateSettingsWindow(
            _settings.UltimateAddress, _settings.UltimateBoard, _settings.UltimateSpeedIndex,
            _settings.UltimateApplySpeed, _settings.UltimateDeviceFile, stored)
        {
            Owner = this,
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        _settings = _settings with
        {
            UltimateAddress = dialog.Address,
            UltimateBoard = dialog.Board,
            UltimateSpeedIndex = dialog.SpeedIndex,
            UltimateApplySpeed = dialog.ApplySpeed,
            UltimateDeviceFile = dialog.DeviceFile,
        };
        if (dialog.NewPassword is { } password)
        {
            try
            {
                CredentialStore.Write(UltimatePasswordTarget, password);
            }
            catch (System.ComponentModel.Win32Exception error)
            {
                StatusText.Text = "Could not store the password: " + error.Message;
            }
        }

        PersistSettings();
        StatusText.Text = "Commodore 64 Ultimate settings saved.";
    }

    private async void RunOnHardware_Click(object sender, RoutedEventArgs e) => await RunOnHardwareAsync(cartridge: false);

    private async void RunCartridgeOnHardware_Click(object sender, RoutedEventArgs e) => await RunOnHardwareAsync(cartridge: true);

    private async void ResetHardware_Click(object sender, RoutedEventArgs e)
    {
        if (CreateUltimateRunner() is not { } runner)
        {
            return;
        }

        using (runner)
        {
            await UltimateCallAsync("Reset", () => runner.ResetAsync());
        }
    }

    private UltimateRunner? CreateUltimateRunner()
    {
        if (string.IsNullOrWhiteSpace(_settings.UltimateAddress))
        {
            StatusText.Text = "Enter the device address first (Run > Commodore 64 Ultimate settings).";
            UltimateSettings_Click(this, new RoutedEventArgs());
            if (string.IsNullOrWhiteSpace(_settings.UltimateAddress))
            {
                return null;
            }
        }

        string? password = null;
        try
        {
            password = CredentialStore.Read(UltimatePasswordTarget);
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            AppendBuildOutput("Could not read the stored password: " + error.Message);
        }

        try
        {
            return new UltimateRunner(_settings.UltimateAddress, password, log: AppendBuildOutput);
        }
        catch (ArgumentException error)
        {
            StatusText.Text = error.Message;
            return null;
        }
    }

    private async Task RunOnHardwareAsync(bool cartridge)
    {
        if (!IsSourcePlatform || _platform.Id != PlatformFamily.UltimateId)
        {
            return;
        }

        SetBuildOutputVisible(true);
        var plan = await BuildSourcePlatformAsync(startEmulator: false);
        if (plan is null)
        {
            return;
        }

        var file = cartridge ? plan.CartridgePath : plan.ProgramPath;
        if (file is null || !File.Exists(file))
        {
            StatusText.Text = cartridge
                ? "This project has no cartridge image (put a prebuilt cartridge.bin next to the sources)."
                : "The build produced no program.";
            return;
        }

        if (CreateUltimateRunner() is not { } runner)
        {
            return;
        }

        using (runner)
        {
            var bytes = await File.ReadAllBytesAsync(file);
            var device = string.IsNullOrWhiteSpace(_settings.UltimateDeviceFile) ? null : _settings.UltimateDeviceFile;
            await UltimateCallAsync(cartridge ? "Run cartridge" : "Run program", async () =>
            {
                if (_settings.UltimateApplySpeed)
                {
                    // Category and item names of the speed setting are firmware dependent (verify on hardware).
                    var mhz = UltimateBoards.Mhz(_settings.UltimateBoard, _settings.UltimateSpeedIndex);
                    await runner.SetConfigAsync("U64 Specific Settings", "CPU Speed", mhz.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }

                if (cartridge)
                {
                    await runner.RunCrtAsync(bytes, device);
                }
                else
                {
                    await runner.RunPrgAsync(bytes, device);
                }
            });
        }
    }

    private async Task UltimateCallAsync(string what, Func<Task> call)
    {
        StatusText.Text = what + " on the Ultimate...";
        try
        {
            await call();
            AppendBuildOutput($"{what}: done.");
            StatusText.Text = what + " on the Ultimate: done.";
        }
        catch (UltimateDeviceException error)
        {
            AppendBuildOutput($"{what}: {error.Message}");
            StatusText.Text = error.Message;
        }
    }
}
