
using System.Globalization;
using System.Text;

namespace ClassicMacIde.Core.Assets;

public static class MeshExporters
{
    public static (string Header, string Source) ToC(MeshDocument document, string platformId, string? hardwareId = null, IEnumerable<string>? projectMeshes = null)
    {
        EditorAssetExport.RequireValid(document.Validate(platformId, hardwareId, projectMeshes));
        var name = document.Name;
        var stem = "mesh_" + name;
        var prefix = "CMS_MESH_" + name;
        var visible = document.Faces.Where(f => f.Visible).ToArray();
        var header = FormattableString.Invariant($"""
            #ifndef {prefix}_H
            #define {prefix}_H
            #include "retro_mesh.h"
            #define {prefix}_VERTS {document.Vertices.Count}
            #define {prefix}_EDGES {document.Edges.Count}
            #define {prefix}_FACES {visible.Length}
            #define {prefix}_INSTANCES {document.Scene.Count}
            extern const RetroMesh {stem};
            extern const RetroMeshCamera {stem}_camera;
            extern const RetroMeshInstance {stem}_scene[];
            #endif
            """);
        var c = new StringBuilder();
        void Line(FormattableString line) => c.Append(line.ToString(CultureInfo.InvariantCulture)).Append('\n');
        Line($"/* {EditorAssetExport.SizeLine(document.StaticBytes() + 512, platformId)}. {document.Vertices.Count} vertices, {document.Edges.Count} edges; recommended {MeshDocument.RecommendedLines(platformId)} lines per frame. */");
        Line($"#include \"{stem}.h\"");
        foreach (var external in document.Scene.Select(i => i.Mesh).Where(mesh => mesh != name).Distinct(StringComparer.Ordinal))
            Line($"#include \"mesh_{external}.h\"");
        Line($"static const signed short {name}_v[][3] = {{");
        foreach (var v in document.Vertices) Line($"    {{ {v.X}, {v.Y}, {v.Z} }},");
        Line($"}};");
        Line($"static const unsigned char {name}_e[][3] = {{");
        if (document.Edges.Count == 0) Line($"    {{ 0, 0, 0 }},");
        foreach (var e in document.Edges) Line($"    {{ {e.A}, {e.B}, {e.Color} }},");
        Line($"}};");
        c.Append(GameAssetJson.Bytes(name + "_f", visible.SelectMany(f => new[] { (byte)f.V.Count, (byte)f.Color }.Concat(f.V.Select(i => (byte)i))).ToArray()));
        Line($"const RetroMesh {stem} = {{ {document.Vertices.Count}, {document.Edges.Count}, {visible.Length}, {name}_v, {name}_e, {name}_f }};");
        Line($"const RetroMeshCamera {stem}_camera = {{ 256, 192, {document.Camera.FocalLength(256)}, {document.Camera.Near}, {document.Camera.Far} }};");
        Line($"const RetroMeshInstance {stem}_scene[] = {{");
        if (document.Scene.Count == 0) Line($"    {{ 0, 0, 0, 0, 0, 0, 0 }},");
        foreach (var item in document.Scene) Line($"    {{ &mesh_{item.Mesh}, {item.X}, {item.Y}, {item.Z}, {item.Ax}, {item.Ay}, {item.Az} }},");
        Line($"}};");
        return EditorAssetExport.Pair(stem, header, c.ToString());
    }

    public static string TablesToC()
    {
        const string file = "retro_mesh_tables.c";
        var lines = Enumerable.Range(0, 256).Chunk(16).Select(row =>
            "    " + string.Join(", ", row.Select(i => MeshProjection.Sin(i).ToString(CultureInfo.InvariantCulture))) + ",");
        var reciprocal = Enumerable.Range(0, 256).Chunk(16).Select(row => "    " + string.Join(", ",
            row.Select(i => i < 2 ? "0" : (65536 / i).ToString(CultureInfo.InvariantCulture))) + ",");
        var quarterSquare = Enumerable.Range(0, 511).Chunk(16).Select(row => "    " + string.Join(", ",
            row.Select(i => (i * i / 4).ToString(CultureInfo.InvariantCulture))) + ",");
        return LicenseHeader.Apply(file, "#include \"retro_mesh.h\"\n\nconst signed short retro_mesh_sine[256] = {\n" +
            string.Join("\n", lines) + "\n};\n#ifdef RETRO_MESH_RECIP_TABLE\nconst unsigned short retro_mesh_recip[256] = {\n" +
            string.Join("\n", reciprocal) + "\n};\n#endif\n" +
            "#ifdef RETRO_MESH_QS_TABLE\nconst unsigned short retro_mesh_quarter_square[511] = {\n" +
            string.Join("\n", quarterSquare) + "\n};\n#endif\n");
    }
}
