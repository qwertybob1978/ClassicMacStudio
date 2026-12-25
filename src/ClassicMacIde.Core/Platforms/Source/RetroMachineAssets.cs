using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// Regenerates the C headers of the portable text games from their editor documents before a build on a
/// <see cref="RetroMachine"/>, so what was edited in the Data, Rules, Scene, Hex map, Generator or Options editor is
/// what the program compiles. Only headers the project already has are written. The workshop games (Bellroot,
/// Floodplain) are refreshed by <see cref="WorkshopGameAssets"/>.
/// </summary>
internal static class RetroMachineAssets
{
    public static IReadOnlyList<string> Refresh(string projectDirectory, string sourceFolder, RetroMachine machine)
    {
        var source = Path.Combine(projectDirectory, sourceFolder);
        var written = new List<string>();

        Export("harbor.cmdata", "harbor_data.h", text => DataTableExporters.ToC(DataSet.FromJson(text)));
        Export("arena.cmdata", "arena_data.h", text => DataTableExporters.ToC(DataSet.FromJson(text)));
        Export("touchline.cmdata", "touchline_data.h", text => DataTableExporters.ToC(DataSet.FromJson(text)));
        Export("reels.cmdata", "reels_data.h", text => DataTableExporters.ToC(DataSet.FromJson(text)));
        Export("hcm.cmdata", "hcm_data.h", text => DataTableExporters.ToC(DataSet.FromJson(text)));
        Export("depot.cmdata", "depot_data.h", text => DepotLevelPack.Export(DataSet.FromJson(text)));
        Export("watershed.cmhex", "watershed_map.h", text => HexMapExporters.ToC(HexMap.FromJson(text), "mac"));
        Export("flip.cmrules", "flip_rules.h", text => RulesPack.FromJson(text).ToC("mac"));
        Export("twentyone.cmrules", "twentyone_rules.h", text => RulesPack.FromJson(text).ToC("mac"));
        Export("hcm_rooms.cmscene", "hcm_rooms.scene.h", text => SceneDocument.FromJson(text).ToC(machine.TextBackend));
        Pair("crypt" + GeneratorDocument.FileExtension, "gen_crypt", text => GeneratorExporters.ToC(GeneratorDocument.FromJson(text), machine.PlatformId));
        Pair("options" + ConfigDocument.FileExtension, "cfg_options", text => ConfigExporters.ToC(ConfigDocument.FromJson(text), machine.PlatformId));
        if (Read(RetroMachines.SorcererCharset + CharsetDocument.FileExtension, RetroMachines.SorcererCharset + ".h") is { } charset)
        {
            Write(RetroMachines.SorcererCharset + ".h", RetroMachines.SorcererGlyphHeader(charset));
        }

        return written;

        string? Read(string document, string target) =>
            File.Exists(Path.Combine(source, target)) && GameWorkspace.FindData(projectDirectory, sourceFolder, document) is { } path
                ? File.ReadAllText(path)
                : null;

        void Write(string name, string code)
        {
            if (MacProjectSourceWriter.WriteIfChanged(Path.Combine(source, name), LicenseHeader.Apply(name, EditorAssetExport.Normalize(code))))
            {
                written.Add(name);
            }
        }

        void Export(string document, string header, Func<string, string> export)
        {
            if (Read(document, header) is { } text) Write(header, export(text));
        }

        void Pair(string document, string stem, Func<string, (string Header, string Source)> export)
        {
            if (Read(document, stem + ".h") is not { } text) return;
            var pair = export(text);
            Write(stem + ".h", pair.Header);
            Write(stem + ".c", pair.Source);
        }
    }
}
