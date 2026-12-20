using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core;

namespace ClassicMacIde.App;

/// <summary>Finder identity: creator code, version, memory, icon (W1 M3).</summary>
public partial class MainWindow
{
    /// <summary>Null means the project has no application settings (original defaults).</summary>
    private MacApplicationInfo? _applicationInfo;

    private MacApplicationInfo EffectiveApplicationInfo =>
        _applicationInfo ?? MacApplicationInfo.Default;

    private void RefreshApplicationInfoInspector()
    {
        if (AppCreatorEditor is null)
        {
            return;
        }

        var info = EffectiveApplicationInfo;
        var was = _updatingProperties;
        _updatingProperties = true;
        AppCreatorEditor.Text = info.CreatorCode;
        AppVersionEditor.Text = info.Version;
        AppVersionNoteEditor.Text = info.VersionNote;
        AppPreferredMemoryEditor.Text = info.PreferredMemoryKb.ToString(CultureInfo.InvariantCulture);
        AppMinimumMemoryEditor.Text = info.MinimumMemoryKb.ToString(CultureInfo.InvariantCulture);
        AppBackgroundEditor.IsChecked = info.CanRunInBackground;
        App32BitEditor.IsChecked = info.Is32BitClean;
        AppIconEditor.IsChecked = info.IncludeFinderIcon;
        _updatingProperties = was;
    }

    private void ApplicationInfoText_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_updatingProperties ||
            sender is not TextBox { Tag: string key } editor)
        {
            return;
        }

        var current = EffectiveApplicationInfo;
        MacApplicationInfo updated;
        switch (key)
        {
            case "creator":
                updated = current with { CreatorCode = editor.Text };
                break;
            case "version":
                updated = current with { Version = editor.Text.Trim() };
                break;
            case "note":
                updated = current with { VersionNote = editor.Text };
                break;
            case "preferred":
            case "minimum":
                if (!int.TryParse(editor.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var kb))
                {
                    StatusText.Text = "Memory sizes must be whole numbers of KB.";
                    RefreshApplicationInfoInspector();
                    return;
                }

                updated = key == "preferred"
                    ? current with { PreferredMemoryKb = kb }
                    : current with { MinimumMemoryKb = kb };
                break;
            default:
                return;
        }

        ApplyApplicationInfo(updated);
    }

    private void ApplicationInfoCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_updatingProperties || sender is not CheckBox { Tag: string key } box)
        {
            return;
        }

        var on = box.IsChecked == true;
        var current = EffectiveApplicationInfo;
        ApplyApplicationInfo(key switch
        {
            "background" => current with { CanRunInBackground = on },
            "bit32" => current with { Is32BitClean = on },
            "icon" => current with { IncludeFinderIcon = on },
            _ => current,
        });
    }

    /// <summary>Startup self-check used by <c>--smoke-test</c>. Returns null on success.</summary>
    internal string? SelfTestApplicationInfo()
    {
        var wasDirty = _projectDirty;
        var before = _applicationInfo;
        ApplyApplicationInfo(EffectiveApplicationInfo with { CreatorCode = "MSdk", Version = "2.0" });
        if (_applicationInfo?.CreatorCode != "MSdk" || AppCreatorEditor.Text != "MSdk")
        {
            return "applying application settings did not take effect";
        }

        ApplyApplicationInfo(EffectiveApplicationInfo with { CreatorCode = "ab" });
        if (_applicationInfo?.CreatorCode != "MSdk")
        {
            return "an invalid creator code was accepted";
        }

        UndoDesigner();
        if (_applicationInfo != before)
        {
            return "undo did not restore the application settings";
        }

        RedoDesigner();
        if (_applicationInfo?.Version != "2.0")
        {
            return "redo did not restore the application settings";
        }

        UndoDesigner();
        if (_applicationInfo != before || AppCreatorEditor.Text != EffectiveApplicationInfo.CreatorCode)
        {
            return "final undo left stale settings in the inspector";
        }

        _projectDirty = wasDirty;
        UpdateWindowTitle();
        return null;
    }

    private void ApplyApplicationInfo(MacApplicationInfo updated)
    {
        try
        {
            updated.Validate();
        }
        catch (ArgumentException error)
        {
            StatusText.Text = error.Message;
            RefreshApplicationInfoInspector();
            return;
        }

        if (updated == EffectiveApplicationInfo)
        {
            return;
        }

        // Keep "no settings" for a project whose values are all defaults.
        _applicationInfo = updated == MacApplicationInfo.Default ? null : updated;
        RefreshApplicationInfoInspector();
        MarkProjectDirty();
    }
}
