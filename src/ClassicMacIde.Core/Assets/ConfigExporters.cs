
using System.Globalization;
using System.Text;

namespace ClassicMacIde.Core.Assets;

public static class ConfigExporters
{
    public static (string Header, string Source) ToC(ConfigDocument document, string platformId)
    {
        EditorAssetExport.RequireValid(document.Validate(platformId));
        var name = document.Name;
        var stem = "cfg_" + name;
        var h = new StringBuilder($"#ifndef CMS_{stem}_H\n#define CMS_{stem}_H\n#include \"retro_input.h\"\nenum {{\n");
        for (var i = 0; i < document.Actions.Count; i++)
            h.Append(CultureInfo.InvariantCulture, $"    {stem}_action_{document.Actions[i].Id} = {i}{(i + 1 == document.Actions.Count ? "" : ",")}\n");
        h.Append("};\n");
        for (var i = 0; i < document.Settings.Count; i++)
            h.Append(CultureInfo.InvariantCulture, $"#define {stem}_setting_{document.Settings[i].Id} {i}\n");
        h.Append(CultureInfo.InvariantCulture, $"extern const RetroCfg {stem};\nextern unsigned short {stem}_values[{Math.Max(1, document.Settings.Count)}];\n#endif\n");

        var c = new StringBuilder();
        void Line(FormattableString line) => c.Append(line.ToString(CultureInfo.InvariantCulture)).Append('\n');
        Line($"/* {EditorAssetExport.SizeLine(document.StaticBytes(), platformId)}. */");
        Line($"#include \"{stem}.h\"");
        for (var i = 0; i < document.Settings.Count; i++)
            if (document.Settings[i].Type == "choice") c.Append(GameAssetJson.Strings($"{stem}_choices_{i}", document.Settings[i].Values));
        Line($"static const RetroCfgBinding {name}_bindings[] = {{");
        foreach (var b in document.Bindings)
        {
            var device = ConfigDocument.Devices.ToList().IndexOf(b.Device);
            var action = document.Actions.FindIndex(a => a.Id == b.Action);
            var code = device == 0 ? ConfigDocument.KeyCode(b.Key) : b.Button!.Value;
            Line($"    {{ {b.Player}, {device}, {action}, {code} }},");
        }
        Line($"}};");
        Line($"static const RetroCfgSetting {name}_settings[] = {{");
        if (document.Settings.Count == 0) Line($"    {{ 0, 0, 0, 0, 0, 0 }},");
        for (var i = 0; i < document.Settings.Count; i++)
        {
            var s = document.Settings[i];
            var (type, min, max) = s.Type switch
            {
                "choice" => (0, 0, s.Values.Count - 1),
                "number" => (1, s.Min, s.Max),
                _ => (2, 0, 1),
            };
            Line($"    {{ {GameAssetJson.CString(s.Label)}, {(type == 0 ? $"{stem}_choices_{i}" : "0")}, {min}U, {max}U, {s.Default.Value}U, {type} }},");
        }
        Line($"}};");
        var values = string.Join(", ", document.Settings.Select(s => s.Default.Value.ToString(CultureInfo.InvariantCulture)).DefaultIfEmpty("0"));
        Line($"unsigned short {stem}_values[{Math.Max(1, document.Settings.Count)}] = {{ {values} }};");
        Line($"const RetroCfg {stem} = {{ {name}_bindings, {name}_settings, {stem}_values, {document.Bindings.Count}, {document.Settings.Count}, {document.Players.Min}, {document.Players.Max}, {ConfigDocument.Modes.ToList().IndexOf(document.Players.Mode)}, {(document.Serial.Enabled ? document.Serial.Port : 0)}, {document.Serial.Baud}U }};");
        return EditorAssetExport.Pair(stem, h.ToString(), c.ToString());
    }
}
