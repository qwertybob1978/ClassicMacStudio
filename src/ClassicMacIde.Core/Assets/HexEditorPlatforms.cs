namespace ClassicMacIde.Core.Assets;

/// <summary>Which platforms show the Map strategy tab (hex/grid maps and scenarios).</summary>
public static class HexEditorPlatforms
{
    public static bool IsVisible(string platformId) => HexMapExporters.Supports(platformId);
}
