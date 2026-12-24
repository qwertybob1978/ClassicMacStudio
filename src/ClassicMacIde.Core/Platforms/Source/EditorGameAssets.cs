
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Testing;

namespace ClassicMacIde.Core.Platforms.Source;

internal static class EditorGameAssets
{
    internal static void Add(Dictionary<string, string> files, string game, string backend, string? hardware)
    {
        if (game is not (PortableGameTemplate.VectorArenaId or PortableGameTemplate.CryptDelveId or PortableGameTemplate.PongDuelId)) return;
        var platform = backend switch
        {
            "retro_gfx_apple2.c" => "apple2",
            "retro_game_cc65.c" when hardware?.StartsWith("apple-", StringComparison.Ordinal) == true => "apple2",
            "retro_gfx_c64.c" or "retro_game_cc65.c" => "c64",
            "retro_gfx_amiga.c" or "retro_game_amiga.c" => "amiga",
            "retro_gfx_dos.c" or "retro_game_dos.c" => "dos-x86",
            "retro_gfx_atarist.c" or "retro_game_atarist.c" => "atari-st",
            "retro_game_cpm.c" => "cpm-z80",
        "retro_gfx_atari.c" or "retro_game_atari.c" => "atari8",
        "retro_gfx_spectrum.c" or "retro_game_spectrum.c" => "zx-spectrum",
        "retro_game_vic20.c" => "vic20",
            "retro_gfx_riscos.c" or "retro_game_riscos.c" => AcornComputers.ArchimedesId,
            "retro_gfx_msx.c" or "retro_game_msx.c" => "msx",
            _ => "mac",
        };
        // These games draw lines, filled rectangles and text. Keep room for their runtime data below the VIC bank.
        if (backend == "retro_gfx_c64.c")
            files[backend] = "#define RETRO_C64_MAX_TILES 8\n" + files[backend];

        switch (game)
        {
            case PortableGameTemplate.VectorArenaId:
                foreach (var mesh in new[] { MeshDocument.Sample(), MeshDocument.Primitive("asteroid", 6) })
                {
                    files[mesh.Name + MeshDocument.FileExtension] = mesh.ToJson();
                    AddPair("mesh_" + mesh.Name, MeshExporters.ToC(mesh, platform, hardware));
                }
                files["retro_mesh_tables.c"] = MeshExporters.TablesToC();
                break;
            case PortableGameTemplate.CryptDelveId:
                var generator = GeneratorDocument.Sample();
                generator.Width = 30;
                generator.Height = 20;
                files["crypt" + GeneratorDocument.FileExtension] = generator.ToJson();
                AddPair("gen_crypt", GeneratorExporters.ToC(generator, platform));
                break;
            case PortableGameTemplate.PongDuelId:
                var config = ConfigDocument.Sample(platform);
                config.Bindings.Add(new() { Player = 2, Action = "up", Key = "I" });
                config.Bindings.Add(new() { Player = 2, Action = "down", Key = "K" });
                if (platform == "apple2")
                {
                    config.Bindings.Add(new() { Player = 1, Action = "up", Device = "paddle", Button = 5 });
                    config.Bindings.Add(new() { Player = 1, Action = "down", Device = "paddle", Button = 6 });
                }
                files["options" + ConfigDocument.FileExtension] = config.ToJson();
                AddPair("cfg_options", ConfigExporters.ToC(config, platform));
                break;
        }

        foreach (var script in GameTestGenerator.ForGame(GameTestGames.Find(game)!, files))
            files[script.Name + GameTestScript.FileExtension] = script.ToJson();

        void AddPair(string stem, (string Header, string Source) pair)
        {
            files.Add(stem + ".h", pair.Header);
            files.Add(stem + ".c", pair.Source);
        }
    }
}
