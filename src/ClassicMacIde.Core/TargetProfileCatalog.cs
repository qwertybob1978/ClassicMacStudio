using ClassicMacIde.Core.Platforms.Dos;

namespace ClassicMacIde.Core;

/// <summary>
/// Every target profile of every platform module, so a project file can name its profile
/// without the loader knowing which platform it belongs to.
/// </summary>
public static class TargetProfileCatalog
{
    public static IReadOnlyList<MacTargetProfile> All { get; } =
        Array.AsReadOnly(MacTargetProfiles.All
            .Concat(FreeRTOSx86TargetProfiles.Hardware)
            .Concat(Platforms.Source.SourceRetroPlatform.AllProfiles)
            .ToArray());

    public static MacTargetProfile? Find(string id) =>
        All.FirstOrDefault(profile => profile.Id == id);
}
