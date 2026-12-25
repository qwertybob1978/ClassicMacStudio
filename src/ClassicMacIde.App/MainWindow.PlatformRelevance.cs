using System.Windows;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>
/// Shows only the menus and ribbon items that apply to the open project's platform
/// (see <see cref="PlatformRelevance"/>). With no project open a neutral set is shown.
/// </summary>
public partial class MainWindow
{
    /// <summary>The platform the shell is currently specialised for, or null when no project is open.</summary>
    private string? RelevancePlatformId => _projectFilePath is null ? null : _platform.Id;

    private void ApplyPlatformRelevance()
    {
        var id = RelevancePlatformId;
        SaveTemplateMenuItem.IsEnabled = id is not null;
        UpdateDiskExportAvailability();
        UpdateExtendedPcMenu(id);
        UpdateDosCompilerMenu(id);
        bool Visible(PlatformCommand command) => PlatformRelevance.IsVisible(id, command);
        static Visibility Show(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;

        var emulatorChoice = Visible(PlatformCommand.MacEmulatorChoice);
        MiniVmacMenuItem.Visibility = Show(emulatorChoice);
        BasiliskIIMenuItem.Visibility = Show(emulatorChoice);
        CheckCodeMenuItem.Visibility = Show(Visible(PlatformCommand.CheckCode));
        MacRunSeparator.Visibility = Show(emulatorChoice);
        var dosChoice = Show(Visible(PlatformCommand.DosEmulatorChoice));
        DosboxMenuItem.Visibility = dosChoice;
        PcemMenuItem.Visibility = dosChoice;
        DosRunSeparator.Visibility = dosChoice;
        PcemMenuItem.IsChecked = UsePcem;
        DosboxMenuItem.IsChecked = !UsePcem;
        DeployImageMenuItem.Visibility = Show(Visible(PlatformCommand.DeployDiskImage));
        SerialAgentConnectionWindowMenuItem.Visibility = Show(Visible(PlatformCommand.SerialAgentConnection));
        RetroLinkWindowMenuItem.Visibility = Show(Visible(PlatformCommand.RetroLink));
        BuildTestButton.Visibility = Show(Visible(PlatformCommand.BuildAndTest));
        TargetProfileGroup.Visibility = Show(Visible(PlatformCommand.TargetProfile));
        var hardware = Show(Visible(PlatformCommand.RunOnHardware));
        UltimateRunSeparator.Visibility = hardware;
        UltimateRunSeparatorEnd.Visibility = hardware;
        RunOnHardwareMenuItem.Visibility = hardware;
        RunCartridgeOnHardwareMenuItem.Visibility = hardware;
        ResetHardwareMenuItem.Visibility = hardware;
        UltimateSettingsMenuItem.Visibility = hardware;
        if (id is null)
        {
            // Neutral set: nothing to clean yet (Build and Run keep their own availability rules).
            CleanBuildMenuItem.IsEnabled = false;
            CleanBuildMenuItem.ToolTip = PlatformRelevance.DisabledReason(null, PlatformCommand.CleanBuild);
        }
        else
        {
            CleanBuildMenuItem.IsEnabled = true;
            CleanBuildMenuItem.ClearValue(FrameworkElement.ToolTipProperty);
        }
    }
}
