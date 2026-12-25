namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// What a Mega Drive project holds besides the shared game sources: the hardware header, the colour data set and the header
/// made from it, the controller mapping of the game and on-screen texts that name the controller instead of a keyboard.
/// </summary>
internal static class MegaDriveProject
{
    /// <summary>The files of a program that is not one of the games: the backend and its headers.</summary>
    public static void AddRuntime(Dictionary<string, string> files)
    {
        foreach (var (name, text) in PortableGameTemplate.Resources("retro_gfx.h", MegaDrive.Backend, "retro_md.h", "retro_hgr_font.h"))
        {
            files[name] = text;
        }

        MegaDrive.AddPalette(files);
    }

    public static void Add(Dictionary<string, string> files, string game)
    {
        foreach (var (name, text) in PortableGameTemplate.Resources("retro_md.h", "retro_hgr_font.h"))
        {
            files[name] = text;
        }

        MegaDrive.AddPalette(files);

        var defines = string.Concat(Keys(game).Select(key => $"#define RETRO_MD_KEY_{key.Button} {key.Value}\n"));
        if (game == PortableGameTemplate.BellrootId) defines += "#define RETRO_MD_SHIFT_A 'f'\n#define RETRO_MD_SHIFT_B 'n'\n";
        if (game == PortableGameTemplate.RaceBaseId) defines += "#define RETRO_MD_REHOLD_A 1\n";
        files[MegaDrive.Backend] = defines + files[MegaDrive.Backend];

        foreach (var (file, from, to) in Texts(game))
        {
            var source = files.GetValueOrDefault(file)?.ReplaceLineEndings("\n");
            if (source is null || !source.Contains(from, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Mega Drive edition of {game}: '{from}' is not in {file}.");
            }

            files[file] = source.Replace(from, to, StringComparison.Ordinal);
        }
    }

    /// <summary>The characters the controller sends where they differ from A = space, B = e, C = r, Start = p.</summary>
    private static (string Button, string Value)[] Keys(string game) => game switch
    {
        PortableGameTemplate.ArcadeBaseId => [("STOP", "'s'")],
        PortableGameTemplate.LedgeBaseId => [("STOP", "'s'"), ("A", "'w'")],
        PortableGameTemplate.CanyonBaseId or PortableGameTemplate.CryptBaseId => [("STOP", "'x'")],
        PortableGameTemplate.CometBaseId => [("STOP", "'s'"), ("A", "'w'"), ("B", "' '")],
        PortableGameTemplate.DepotId => [("B", "'u'"), ("START", "'n'")],
        PortableGameTemplate.FlipId => [("B", "'h'"), ("START", "'2'"), ("C", "'m'")],
        PortableGameTemplate.TwentyOneId => [("B", "'h'")],
        PortableGameTemplate.ReelsId => [("B", "'s'"), ("LEFT", "'1'"), ("DOWN", "'2'"), ("RIGHT", "'3'")],
        PortableGameTemplate.BellrootId => [("B", "'k'"), ("START", "'i'")],
        PortableGameTemplate.FloodplainId => [("B", "'n'")],
        PortableGameTemplate.KilnId => [("B", "'f'"), ("START", "'h'"), ("C", "'m'")],
        PortableGameTemplate.RaceBaseId => [("STOP", "'x'"), ("A", "'w'"), ("B", "'s'")],
        PortableGameTemplate.PinballBaseId => [("B", "'d'")],
        _ => [],
    };

    /// <summary>
    /// Lines of the shared sources that name keys, with what this edition shows instead. The console's own games reuse the
    /// NES wording, with the pad's C button in the place of Select.
    /// </summary>
    private static IEnumerable<(string File, string From, string To)> Texts(string game) => game switch
    {
        // The NES depot list also moves the board for its colour blocks; the Mega Drive needs only the words.
        PortableGameTemplate.DepotId => FromNes(game).Where(text => !text.From.StartsWith("#define", StringComparison.Ordinal)),
        PortableGameTemplate.ReelsId =>
        [
            ("main.c", "SPACE START PLAYING", "A START PLAYING"),
            ("main.c", "P PAY TABLE", "START PAY TABLE"),
            ("main.c", "\"Q QUIT\"", "\"\""),
            ("main.c", "W/S BET  SPACE SPIN", "UP/B BET  A SPIN"),
            ("main.c", "1 2 3 HOLD  P PAYS  Q QUIT", "LEFT DOWN RIGHT HOLD  START PAYS"),
        ],
        PortableGameTemplate.RaceBaseId =>
        [
            ("race_gfx.h", "\"YOU WIN! R\"", "\"YOU WIN! C\""),
            ("race_gfx.h", "\"TIME UP. R\"", "\"TIME UP. C\""),
            ("race_gfx.h", "\"OUT OF PODIUM R\"", "\"OUT OF PODIUM C\""),
            ("race_gfx.h", "\"WRECKED. R\"", "\"WRECKED. C\""),
        ],
        PortableGameTemplate.PinballBaseId =>
        [
            ("pinball_gfx.h", "A D FLIP SPACE PLUNGE W NUDGE PRQ", "PAD FLIP  A PLUNGE  UP NUDGE"),
            ("pinball_gfx.h", "\"R=AGAIN\"", "\"C=AGAIN\""),
        ],
        PortableGameTemplate.CryptDelveId => [("main.c", "WASD move  Space strike  Q quit", "PAD move  A strike")],
        _ => FromNes(game),
    };

    private static IEnumerable<(string File, string From, string To)> FromNes(string game) =>
        NesProject.Texts(game).Select(text => (text.File, text.From, text.To
            .Replace("START  SELECT", "START  C NEW", StringComparison.Ordinal).Replace("START SELECT", "START C NEW", StringComparison.Ordinal)
            .Replace("SELECT", "C", StringComparison.Ordinal).Replace("SEL", "C", StringComparison.Ordinal)));
}
