namespace ClassicMacIde.Core.Data;

/// <summary>Decides on which platforms the Data (table) editor tab is shown: every platform that has game editors.</summary>
public static class DataEditorVisibility
{
    public static bool IsVisible(string platformId) => !string.IsNullOrWhiteSpace(platformId);
}
