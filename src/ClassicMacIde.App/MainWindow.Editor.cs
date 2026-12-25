using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ClassicMacIde.Core;
using ICSharpCode.AvalonEdit.Highlighting;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace ClassicMacIde.App;

/// <summary>Code editor tab: open and save source files.</summary>
public partial class MainWindow
{
    private bool ConfirmCodeFileSwitch(string path)
    {
        if (!_codeFileDirty ||
            string.Equals(_openCodeFilePath, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var choice = MessageBox.Show(
            this,
            "Save changes to the open source file before opening another file?",
            "Unsaved code",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Warning);
        if (choice == MessageBoxResult.Cancel)
        {
            return false;
        }
        if (choice == MessageBoxResult.Yes)
        {
            return SaveCurrentCodeFile();
        }

        _codeFileDirty = false;
        UpdateCodeFileLabel();
        UpdateWindowTitle();
        return true;
    }

    private void OpenCodeFile(string path)
    {
        var fullPath = Path.GetFullPath(path);
        if (string.Equals(
                _openCodeFilePath,
                fullPath,
                StringComparison.OrdinalIgnoreCase))
        {
            WorkspaceTabs.SelectedItem = CodeTab;
            CodeEditor.Focus();
            return;
        }

        try
        {
            var file = new FileInfo(fullPath);
            if (file.Length > 2 * 1024 * 1024)
            {
                StatusText.Text = "The code editor only opens files up to 2 MiB.";
                return;
            }

            _loadingCodeFile = true;
            CodeEditor.Text = File.ReadAllText(path);
            CodeEditor.SyntaxHighlighting = FindHighlighting(path);
            AdjustHighlighting(CodeEditor.SyntaxHighlighting, ThemeManager.Current.IsDark);
            UpdateFoldings();
            CodeEditor.IsReadOnly = IsGeneratedSourceFile(path);
            _openCodeFilePath = file.FullName;
            _codeFileDirty = false;
            SaveCodeFileMenuItem.IsEnabled = true;
            UpdateCodeFileLabel();
            WorkspaceTabs.SelectedItem = CodeTab;
            _loadingCodeFile = false;
            CodeEditor.Focus();
            StatusText.Text = $"Opened {Path.GetFileName(path)}";
            UpdateWindowTitle();
            ScheduleBasicCheck();
        }
        catch (Exception error) when (
            error is IOException or
                UnauthorizedAccessException or
                System.Text.DecoderFallbackException)
        {
            _loadingCodeFile = false;
            StatusText.Text = $"Could not open source file: {error.Message}";
        }
    }

    private static IHighlightingDefinition? FindHighlighting(string path)
    {
        if (Path.GetExtension(path).Equals(".bas", StringComparison.OrdinalIgnoreCase))
        {
            return BasicHighlighting();
        }

        var definitionName = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".c" or ".h" or ".r" => "C++",
            ".cs" => "C#",
            ".json" or ".cmideproj" => "JavaScript",
            ".xml" => "XML",
            ".md" => "Markdown",
            ".ps1" => "PowerShell",
            ".sh" => "Bash",
            _ => null,
        };
        return definitionName is null
            ? null
            : HighlightingManager.Instance.GetDefinition(definitionName);
    }

    private static bool IsGeneratedSourceFile(string path) =>
        Path.GetFileName(path) is "designer_form.c" or "designer_form.h" or
            "designer_form.r" or "CMakeLists.txt" or "gui_task.c" or "gui_task.h" or
            "user_events.h" or "lvgl_widget_config.h" or "lvgl_widget_sources.txt" or
            "petwin_form.c" or "petwin_form.h" or "gfxwin_form.c" or "gfxwin_form.h";

    private void CodeEditor_TextChanged(object? sender, EventArgs e)
    {
        if (_loadingCodeFile || _openCodeFilePath is null)
        {
            return;
        }

        _codeFileDirty = true;
        SaveCodeFileMenuItem.IsEnabled = true;
        UpdateCodeFileLabel();
        UpdateWindowTitle();
        ScheduleBasicCheck();
    }

    private void CodeEditor_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (TryHandleAssistKey(e))
        {
            e.Handled = true;
            return;
        }

        if (e.Key == Key.S && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            SaveCurrentCodeFile();
            e.Handled = true;
        }
        else if (e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (IsOpenFileBasic)
            {
                ShowBasicCompletion(forced: true);
            }
            else
            {
                _ = EnsureToolboxLoadedAsync();
                _ = ShowCompletionAsync(forced: true);
            }

            e.Handled = true;
        }
        else if (e.Key == Key.F1)
        {
            ShowToolboxReference();
            e.Handled = true;
        }
    }

    private void SaveCodeFile_Click(object sender, RoutedEventArgs e) =>
        SaveCurrentCodeFile();

    private bool SaveCurrentCodeFile()
    {
        if (_openCodeFilePath is null)
        {
            StatusText.Text = "Open a project source file before saving code.";
            return false;
        }

        try
        {
            File.WriteAllText(
                _openCodeFilePath,
                CodeEditor.Text,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            _codeFileDirty = false;
            UpdateCodeFileLabel();
            UpdateWindowTitle();
            StatusText.Text = $"Saved {Path.GetFileName(_openCodeFilePath)}";
            RefreshAssistIndex();
            return true;
        }
        catch (Exception error) when (
            error is IOException or UnauthorizedAccessException)
        {
            StatusText.Text = $"Could not save source file: {error.Message}";
            return false;
        }
    }

    private void UpdateCodeFileLabel()
    {
        ActiveCodeFileText.Text = _openCodeFilePath is null
            ? "Open a file from Project Explorer"
            : Path.GetFileName(_openCodeFilePath) +
                (_codeFileDirty ? "  (modified)" : string.Empty);
    }
}
