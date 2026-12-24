
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Testing;

namespace ClassicMacIde.Core.Platforms.Source;

internal static class EditorGameAssets
{
    internal static void Add(Dictionary<string, string> files, string game, string backend, string? hardware)
    {
        if (game is not (PortableGameTemplate.VectorArenaId or PortableGameTemplate.CryptDelveId or PortableGameTemplate.PongDuelId)) return;
        var platform = WorkshopGameAssets.PlatformFor(backend, hardware);
        // These games draw lines, filled rectangles and text. Keep room for their runtime data below the VIC bank.
        if (backend == "retro_gfx_c64.c")
            files[backend] = "#define RETRO_C64_MAX_TILES 8\n" + files[backend];
        // Crypt Delve's map is made of characters: multicolour text is only four double pixels wide and unreadable.
        if (backend == "retro_gfx_c64.c" && game == PortableGameTemplate.CryptDelveId)
            files[backend] = "#define RETRO_C64_HIRES 1\n" + files[backend];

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
