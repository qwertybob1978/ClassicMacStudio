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

/// <summary>Event handler binding and navigation.</summary>
public partial class MainWindow
{
    private void EventHandlerEditor_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_updatingProperties ||
            sender is not TextBox { Tag: string eventId } editor)
        {
            return;
        }

        var handlerName = editor.Text.Trim();
        if (_selectedNonVisualComponentId is string componentId &&
            FindNonVisualComponent(componentId) is DesignerNonVisualComponent component)
        {
            TryBindNonVisualComponentEventHandler(component, eventId, handlerName);
        }
        else if (_selectedControlId is string controlId &&
                 FindControl(controlId) is DesignerControl control)
        {
            TryBindEventHandler(control, eventId, handlerName);
        }
    }

    private void EventHandlerEditor_MouseDoubleClick(
        object sender,
        MouseButtonEventArgs e)
    {
        if (sender is TextBox { Tag: string eventId })
        {
            OpenEventHandler(eventId);
            e.Handled = true;
        }
    }

    private void OpenEventHandler_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string eventId })
        {
            OpenEventHandler(eventId);
        }
    }

    private void OpenEventHandler(string eventId)
    {
        var component = _selectedNonVisualComponentId is string componentId
            ? FindNonVisualComponent(componentId)
            : null;
        var control = _selectedControlId is string controlId
            ? FindControl(controlId)
            : null;
        if (component is null && control is null)
        {
            return;
        }

        var eventBindings = component?.Events ?? control!.Events;
        var handlerName = eventBindings.GetValueOrDefault(eventId);
        if (string.IsNullOrWhiteSpace(handlerName))
        {
            handlerName = component is not null
                ? CreateDefaultEventHandlerName(component.Id, eventId)
                : CreateDefaultEventHandlerName(control!.Id, eventId);
        }

        var bound = component is not null
            ? TryBindNonVisualComponentEventHandler(component, eventId, handlerName)
            : TryBindEventHandler(control!, eventId, handlerName);
        if (!bound)
        {
            return;
        }

        if (component is not null)
        {
            RefreshNonVisualComponentInspector(
                FindNonVisualComponent(component.Id));
        }
        else
        {
            RefreshPropertyInspector(FindControl(control!.Id));
        }
        var projectDirectory = Path.GetDirectoryName(_projectFilePath!);
        if (projectDirectory is null)
        {
            StatusText.Text = "The project folder is unavailable.";
            return;
        }

        var eventSourcePath = Path.Combine(projectDirectory, "src", "user_events.c");
        if (!ConfirmCodeFileSwitch(eventSourcePath))
        {
            return;
        }

        OpenCodeFile(eventSourcePath);
        if (!string.Equals(
                _openCodeFilePath,
                Path.GetFullPath(eventSourcePath),
                StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        NavigateToEventHandler(handlerName);
    }

    private bool TryBindEventHandler(
        DesignerControl model,
        string eventId,
        string handlerName)
    {
        try
        {
            var previousHandler = model.Events.GetValueOrDefault(eventId);
            if (string.IsNullOrWhiteSpace(handlerName) &&
                string.IsNullOrWhiteSpace(previousHandler))
            {
                return true;
            }

            var updated = model.WithEvent(
                eventId,
                string.IsNullOrWhiteSpace(handlerName) ? null : handlerName);
            _widgetRegistry.ValidateControl(updated);
            if (string.IsNullOrWhiteSpace(handlerName))
            {
                UpdateControlModel(updated);
                MarkProjectDirty();
                StatusText.Text = $"{eventId} handler was cleared.";
                return true;
            }

            if (_projectFilePath is null)
            {
                throw new InvalidOperationException(
                    "Create or open a project before generating an event handler.");
            }

            EnsureEventHandlerImplementation(handlerName);
            if (!string.Equals(previousHandler, handlerName, StringComparison.Ordinal))
            {
                UpdateControlModel(updated);
                MarkProjectDirty();
            }
            StatusText.Text = $"{eventId} is bound to {handlerName}.";
            return true;
        }
        catch (Exception error) when (
            error is ArgumentException or
                InvalidDataException or
                InvalidOperationException or
                IOException or
                UnauthorizedAccessException)
        {
            StatusText.Text = error.Message;
            RefreshPropertyInspector(FindControl(model.Id));
            return false;
        }
    }

    private string CreateDefaultEventHandlerName(
        string componentId,
        string eventId)
    {
        var name = new StringBuilder();
        var capitalizeNext = true;
        foreach (var character in componentId)
        {
            if (!char.IsAsciiLetterOrDigit(character))
            {
                capitalizeNext = true;
                continue;
            }

            name.Append(capitalizeNext ? char.ToUpperInvariant(character) : character);
            capitalizeNext = false;
        }

        if (name.Length == 0 || !char.IsAsciiLetter(name[0]))
        {
            name.Insert(0, "Component");
        }

        var suffix = eventId.StartsWith("On", StringComparison.Ordinal)
            ? eventId[2..]
            : eventId;
        if (suffix.Length >= 31)
        {
            throw new InvalidDataException(
                $"Event '{eventId}' cannot fit in a Macintosh C handler name.");
        }

        var prefix = name.ToString();
        var candidateIndex = 1;
        while (true)
        {
            var collisionSuffix = candidateIndex == 1
                ? string.Empty
                : candidateIndex.ToString(CultureInfo.InvariantCulture);
            var prefixLength = Math.Max(1, 31 - suffix.Length - collisionSuffix.Length);
            var candidate = prefix[..Math.Min(prefix.Length, prefixLength)] +
                collisionSuffix + suffix;
            if (!GetBoundEventHandlerNames().Contains(candidate, StringComparer.Ordinal))
            {
                return candidate;
            }

            candidateIndex++;
        }
    }

    private IEnumerable<string> GetBoundEventHandlerNames() =>
        _controls.SelectMany(control => control.Model.Events.Values)
            .Concat(_nonVisualComponents.SelectMany(component => component.Events.Values));

    private void EnsureEventHandlerImplementation(string handlerName)
    {
        var projectDirectory = Path.GetDirectoryName(_projectFilePath!);
        if (projectDirectory is null)
        {
            throw new InvalidOperationException("The project folder is unavailable.");
        }

        var sourceDirectory = Path.Combine(projectDirectory, "src");
        EnsureUserSourceFiles(sourceDirectory, MacFormCodeGenerator.CreateMainSource());
        var sourcePath = Path.Combine(sourceDirectory, "user_events.c");
        var source = string.Equals(
                _openCodeFilePath,
                Path.GetFullPath(sourcePath),
                StringComparison.OrdinalIgnoreCase)
            ? CodeEditor.Text
            : File.ReadAllText(sourcePath);
        var updatedSource = UsesParameterlessHandlers
            ? DesignerEventCodeSynchronizer.EnsureVoidHandlerImplementation(source, handlerName)
            : DesignerEventCodeSynchronizer.EnsureHandlerImplementation(source, handlerName, _formTypeName);
        if (!string.Equals(source, updatedSource, StringComparison.Ordinal))
        {
            File.WriteAllText(
                sourcePath,
                updatedSource,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            if (string.Equals(
                    _openCodeFilePath,
                    Path.GetFullPath(sourcePath),
                    StringComparison.OrdinalIgnoreCase))
            {
                _loadingCodeFile = true;
                CodeEditor.Text = updatedSource;
                _loadingCodeFile = false;
                _codeFileDirty = false;
                UpdateCodeFileLabel();
                UpdateWindowTitle();
            }
        }

        RefreshProjectTree();
    }

    /// <summary>The petwin and gfxwin forms call handlers as <c>void name(void)</c>; the Mac and LVGL forms pass the form and an item.</summary>
    private bool UsesParameterlessHandlers =>
        (AssetPlatformId == "c64" || Core.Platforms.Source.ClassicComputers.Includes(AssetPlatformId)) &&
        _formTypeName is "GfxWinForm" or "MainForm";

    private void UpdateBoundEventHandlerFormTypes(string oldFormTypeName, string newFormTypeName)
    {
        if (UsesParameterlessHandlers)
        {
            return;
        }

        var handlerNames = _controls
            .SelectMany(control => control.Model.Events.Values)
            .Concat(_nonVisualComponents.SelectMany(component => component.Events.Values))
            .Distinct(StringComparer.Ordinal)
            .ToHashSet(StringComparer.Ordinal);
        if (handlerNames.Count == 0 || _projectFilePath is null)
        {
            return;
        }

        var projectDirectory = Path.GetDirectoryName(_projectFilePath);
        if (projectDirectory is null)
        {
            throw new InvalidDataException("The project folder is unavailable.");
        }

        var sourcePath = Path.Combine(projectDirectory, "src", "user_events.c");
        if (!File.Exists(sourcePath))
        {
            return;
        }

        var fullSourcePath = Path.GetFullPath(sourcePath);
        var source = string.Equals(
                _openCodeFilePath,
                fullSourcePath,
                StringComparison.OrdinalIgnoreCase)
            ? CodeEditor.Text
            : File.ReadAllText(fullSourcePath);
        var updated = DesignerEventCodeSynchronizer.UpdateHandlerFormTypes(
            source,
            handlerNames,
            oldFormTypeName,
            newFormTypeName);
        if (string.Equals(source, updated, StringComparison.Ordinal))
        {
            return;
        }

        File.WriteAllText(
            fullSourcePath,
            updated,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        if (string.Equals(
                _openCodeFilePath,
                fullSourcePath,
                StringComparison.OrdinalIgnoreCase))
        {
            _loadingCodeFile = true;
            CodeEditor.Text = updated;
            _loadingCodeFile = false;
            _codeFileDirty = false;
            UpdateCodeFileLabel();
            UpdateWindowTitle();
        }
    }

    private void NavigateToEventHandler(string handlerName)
    {
        var declaration = CFunctionDeclarationPattern()
            .Matches(CodeEditor.Text)
            .Cast<Match>()
            .FirstOrDefault(match =>
                string.Equals(
                    match.Groups["name"].Value,
                    handlerName,
                    StringComparison.Ordinal) &&
                match.Groups["terminator"].Value == "{");
        if (declaration is null)
        {
            StatusText.Text = $"Could not locate the implementation for {handlerName}.";
            return;
        }

        var line = CodeEditor.Document.GetLineByOffset(declaration.Index);
        CodeEditor.Select(line.Offset, line.Length);
        CodeEditor.ScrollToLine(line.LineNumber);
        WorkspaceTabs.SelectedIndex = 1;
        CodeEditor.Focus();
    }

    private static Regex CFunctionDeclarationPattern() =>
        new(
            @"(?m)^[ \t]*(?<storage>static[ \t]+)?(?<returnType>[A-Za-z_]\w*)[ \t]+" +
            @"(?<name>[A-Za-z_]\w*)[ \t]*\((?<parameters>[^)]*)\)\s*(?<terminator>[;{])",
            RegexOptions.CultureInvariant);
}
