namespace ClassicMacIde.Core.Platforms;

/// <summary>The registry of platform modules.</summary>
public sealed class RetroPlatformCatalog
{
    private readonly List<IRetroPlatform> _platforms = [];

    /// <summary>Gets the registered platforms in registration order.</summary>
    public IReadOnlyList<IRetroPlatform> All => _platforms;

    /// <summary>Creates the catalog with the built-in platform modules.</summary>
    public static RetroPlatformCatalog CreateDefault()
    {
        var catalog = new RetroPlatformCatalog();
        catalog.Register(new MacRetroPlatform());
        catalog.Register(new Dos.DosRetroPlatform());
        catalog.Register(new Dos.DosDesktopRetroPlatform());
        catalog.Register(new AmigaPanelsPlatform());
        catalog.Register(Source.SourceRetroPlatform.CreateAmiga());
        catalog.Register(Source.SourceRetroPlatform.CreateCommodore64());
        catalog.Register(Source.SourceRetroPlatform.CreateCommodore64Ultimate());
        catalog.Register(Source.SourceRetroPlatform.CreateAppleII());
        catalog.Register(Source.SourceRetroPlatform.CreateCpmZ80());
        catalog.Register(Source.ClassicComputers.CreateAtari8());
        catalog.Register(Source.ClassicComputers.CreateSpectrum());
        catalog.Register(Source.ClassicComputers.CreateVic20());
        catalog.Register(Source.AtariSt.CreatePlatform());
        catalog.Register(Source.AcornComputers.CreateArchimedes());
        catalog.Register(Source.AcornComputers.CreateRiscPc());
        catalog.Register(Source.Msx.Create());
        catalog.Register(Source.Nes.Create());
        catalog.Register(Source.MegaDrive.Create());
        catalog.Register(Source.GameBoy.Create());
        catalog.Register(Source.Sega.CreateMasterSystem());
        catalog.Register(Source.Sega.CreateGameGear());
        catalog.Register(Source.Lynx.Create());

        foreach (var machine in Source.RetroMachines.All)
        {
            catalog.Register(Source.RetroMachines.Create(machine));
        }
        return catalog;
    }

    /// <summary>Adds a platform module; the ID must be unique.</summary>
    public void Register(IRetroPlatform platform)
    {
        ArgumentNullException.ThrowIfNull(platform);
        if (_platforms.Any(existing => existing.Id == platform.Id))
        {
            throw new ArgumentException($"A platform with ID '{platform.Id}' is already registered.", nameof(platform));
        }

        if (platform.Versions.Count == 0 || platform.Versions.Any(version => version.Hardware.Count == 0))
        {
            throw new ArgumentException($"Platform '{platform.Id}' needs versions that each list hardware.", nameof(platform));
        }

        _platforms.Add(platform);
    }

    /// <summary>Returns a platform by ID or throws.</summary>
    public IRetroPlatform Get(string id) =>
        _platforms.FirstOrDefault(platform => platform.Id == id) ??
        throw new ArgumentException($"Unknown platform '{id}'.", nameof(id));
}
