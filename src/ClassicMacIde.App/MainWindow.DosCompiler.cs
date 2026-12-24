using System.IO;
using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms.Dos;

namespace ClassicMacIde.App;

/// <summary>Run menu: the processor and math coprocessor a DOS project is compiled for.</summary>
public partial class MainWindow
{
    private void UpdateDosCompilerMenu(string? platformId)
    {
        var shown = platformId == DosRetroPlatform.PlatformId && _projectFilePath is not null;
        DosProcessorMenuItem.Visibility = DosCoprocessorMenuItem.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        if (!shown) return;
        var options = DosCompilerOptions.Load(Path.GetDirectoryName(_projectFilePath!)!, DosDisplayBackend());
        foreach (var item in DosProcessorMenuItem.Items.OfType<MenuItem>())
        {
            item.IsChecked = (string)item.Tag == options.Processor.ToString();
        }

        foreach (var item in DosCoprocessorMenuItem.Items.OfType<MenuItem>())
        {
            item.IsChecked = (string)item.Tag == options.Coprocessor.ToString();
        }
    }

    private string? DosDisplayBackend() =>
        TargetProfileSelector.SelectedItem is MacTargetProfile profile ? PcemInstall.DisplayBackendFor(profile) : null;

    private void DosProcessor_Click(object sender, RoutedEventArgs e) =>
        SaveDosCompiler(options => options with { Processor = Enum.Parse<DosProcessor>((string)((MenuItem)sender).Tag) });

    private void DosCoprocessor_Click(object sender, RoutedEventArgs e) =>
        SaveDosCompiler(options => options with { Coprocessor = Enum.Parse<DosCoprocessor>((string)((MenuItem)sender).Tag) });

    private void SaveDosCompiler(Func<DosCompilerOptions, DosCompilerOptions> change)
    {
        if (_projectFilePath is null) return;
        var directory = Path.GetDirectoryName(_projectFilePath)!;
        try
        {
            var options = change(DosCompilerOptions.Load(directory, DosDisplayBackend()));
            options.Save(directory);
            AppendBuildOutput($"DOS compiler: processor {options.Processor}, coprocessor {options.Coprocessor}. The next build uses it.");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, error.Message, "DOS compiler", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        UpdateDosCompilerMenu(DosRetroPlatform.PlatformId);
        RefreshProjectTree();
    }
}
