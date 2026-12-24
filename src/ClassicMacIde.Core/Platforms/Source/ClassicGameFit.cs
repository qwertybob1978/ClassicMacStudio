namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// Which game templates the Atari 8-bit, ZX Spectrum and VIC-20 machines offer. The lists were measured by building every
/// template with cc65 and Z88DK and adding up the program, its data and its stack (docs/platforms).
/// </summary>
internal static class ClassicGameFit
{
    public static bool Offers(string platformId, string templateId, string? profileId)
    {
        var game = PortableGameTemplate.BaseId(templateId);
        var graphics = PortableGameTemplate.IsGraphics(templateId);
        if (platformId == ClassicComputers.Vic20Id)
        {
            // 22 x 23 characters: only the two puzzles have screens of that width. Depot Shift needs more than the
            // 3 KB expansion gives.
            return !graphics && (game == PortableGameTemplate.PuzzleId ||
                game == PortableGameTemplate.DepotId && profileId is ClassicComputers.Vic20Ram8K or ClassicComputers.Vic20Ram32K);
        }

        // HCM's picture library and Mars Conquest's world do not fit (or build for) either machine; HCM's text edition is
        // laid out for 40 columns and terminal art that was not adapted.
        if (game is PortableGameTemplate.HcmId or PortableGameTemplate.MarsId) return false;
        // Orbit Pinball and Metro Planner overflow the 32 KB below the Atari graphics screen.
        return platformId != ClassicComputers.Atari8Id ||
            game is not (PortableGameTemplate.PinballBaseId or PortableGameTemplate.MetroId);
    }
}
