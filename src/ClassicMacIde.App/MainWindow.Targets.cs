using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>
/// Everything that depends on the selected target profile, in one place
/// (W0 F1). Capabilities come from <see cref="MacTargetProfile"/>; this
/// method only pushes them into the UI.
/// </summary>
public partial class MainWindow
{
    private void ApplyTargetProfile(MacTargetProfile profile)
    {
        // Screen surface.
        PreviewCanvas.Width = profile.ScreenWidth;
        PreviewCanvas.Height = profile.ScreenHeight;
        PreviewCanvas.Background = PlatformFamily.Base(profile.PlatformId) == "c64" ||
                Core.Platforms.Source.ClassicComputers.Includes(profile.PlatformId)
            ? PetwinDesktopBrush(profile.PlatformId)
            : profile.ColorMode == DisplayColorMode.Monochrome
            ? Brushes.White
            : Brushes.LightGray;
        MenuBar.Width = profile.ScreenWidth;
        // The menu bar with the Apple logo only exists on the Mac.
        MenuBar.Visibility = profile.PlatformId == "mac" ? Visibility.Visible : Visibility.Collapsed;
        UpdateFormPreview(profile);
        UpdateGridAppearance();
        ApplyZoom();

        // Widgets render per color mode, so rebuild their views.
        foreach (var control in _controls.ToArray())
        {
            ReplaceWidgetView(control.Model);
        }

        if (_selectedControlId is not null)
        {
            RefreshPropertyInspector(FindControl(_selectedControlId));
        }
        else if (_selectedNonVisualComponentId is string componentId)
        {
            RefreshNonVisualComponentInspector(
                _nonVisualComponents.FirstOrDefault(component => component.Id == componentId));
        }
        else
        {
            RefreshPropertyInspector(null);
        }

        // Profile information panel and status line.
        ProfileNameText.Text = profile.DisplayName;
        ResolutionText.Text = $"{profile.ScreenWidth} x {profile.ScreenHeight} pixels";
        ModeText.Text = profile.ModeDescription;
        VerificationText.Text = profile.VerificationDescription;
        StatusText.Text =
            $"{profile.DisplayName} | {profile.ScreenWidth} x {profile.ScreenHeight} | {profile.ColorMode} | {profile.VerificationState}";

        // Run buttons follow the profile's emulator and test support.
        UpdateBuildRunAvailability();
    }

    /// <summary>
    /// Startup self-check used by <c>--smoke-test</c>: selects every profile
    /// with every emulator and compares the UI with the capability table.
    /// Restores the original profile, emulator and dirty flag.
    /// </summary>
    internal string? SelfTestProfiles()
    {
        if (_platform.Id != "mac")
        {
            return null;
        }


        var originalProfile = TargetProfileSelector.SelectedItem;
        var originalEmulator = _selectedEmulator;
        var wasDirty = _projectDirty;
        var added = false;
        try
        {
            if (_controls.Count == 0)
            {
                AddWidgetAt("button", 24, 24);
                added = true;
            }

            foreach (var profile in _platform.TargetProfiles)
            {
                TargetProfileSelector.SelectedItem = profile;
                if (ProfileNameText.Text != profile.DisplayName ||
                    ModeText.Text != profile.ModeDescription ||
                    PreviewCanvas.Width != profile.ScreenWidth)
                {
                    return $"profile panel is stale after selecting {profile.Id}";
                }

                foreach (var emulator in Enum.GetValues<MacEmulator>())
                {
                    _selectedEmulator = emulator;
                    UpdateBuildRunAvailability();
                    var expectedRun = MacBuildRunCommand.IsSupportedCombination(profile, emulator);
                    var expectedTest =
                        emulator == MacEmulator.MiniVmac && profile.SupportsBuildAndTest;
                    if (BuildRunButton.IsEnabled != expectedRun ||
                        BuildTestButton.IsEnabled != expectedTest)
                    {
                        return $"run buttons wrong for {profile.Id} with {emulator}: " +
                            $"run={BuildRunButton.IsEnabled} test={BuildTestButton.IsEnabled}";
                    }
                }
            }

            return null;
        }
        finally
        {
            _selectedEmulator = originalEmulator;
            TargetProfileSelector.SelectedItem = originalProfile;
            if (added)
            {
                UndoDesigner();
            }

            UpdateBuildRunAvailability();
            _projectDirty = wasDirty;
            UpdateWindowTitle();
        }
    }

    private void TargetProfileSelector_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (TargetProfileSelector.SelectedItem is not MacTargetProfile profile)
        {
            return;
        }

        ApplyTargetProfile(profile);
        UpdateDosCompilerMenu(_platform.Id);   // the default processor follows the screen (Hercules: V20 and 8087)
        if (_platform.Id == "apple2" && _meshTab is not null) ApplyPlatformEditors();
        if (!_loadingProject && e.RemovedItems.Count > 0)
        {
            MarkProjectDirty();
        }
    }
}
