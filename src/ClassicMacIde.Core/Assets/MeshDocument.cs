
using System.Globalization;
using System.Text.Json;

namespace ClassicMacIde.Core.Assets;

public readonly record struct MeshVertex(int X, int Y, int Z);
public readonly record struct MeshEdge(int A, int B, int Color = 1);
public sealed class MeshFace
{
    public List<int> V { get; set; } = [];
    public int Color { get; set; } = 1;
    public bool Visible { get; set; } = true;
}

public sealed class MeshInstance
{
    public string Mesh { get; set; } = "ship";
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; } = 400;
    public int Ax { get; set; }
    public int Ay { get; set; }
    public int Az { get; set; }
}

public sealed class MeshCamera
{
    public int Fov { get; set; } = 90;
    public int Near { get; set; } = 16;
    public int Far { get; set; } = 4000;

    public int FocalLength(int width) => (int)Math.Round(width / 2.0 / Math.Tan(Fov * Math.PI / 360), MidpointRounding.AwayFromZero);
}

public sealed class MeshDocument
{
    public const int CurrentVersion = 1;
    public const string FileExtension = ".cmmesh";

    public int Version { get; set; } = CurrentVersion;
    public string Name { get; set; } = "ship";
    public List<MeshVertex> Vertices { get; set; } = [];
    public List<MeshEdge> Edges { get; set; } = [];
    public List<MeshFace> Faces { get; set; } = [];
    public List<MeshInstance> Scene { get; set; } = [];
    public MeshCamera Camera { get; set; } = new();

    public string ToJson() => JsonSerializer.Serialize(this, GameAssetJson.CamelCaseOptions);
    public static MeshDocument FromJson(string json)
    {
        var mesh = GameAssetJson.Read<MeshDocument>(json, "mesh", d => d.Version, CurrentVersion);
        if (mesh.Name is null || mesh.Camera is null || mesh.Vertices is null || mesh.Edges is null ||
            mesh.Faces is null || mesh.Faces.Any(f => f?.V is null) || mesh.Scene is null ||
            mesh.Scene.Any(i => i?.Mesh is null))
            throw new InvalidDataException("A mesh needs its name, camera, geometry tables and scene table.");
        return mesh;
    }
    public static MeshDocument Load(string path) => FromJson(File.ReadAllText(path));
    public void Save(string path) => File.WriteAllText(path, ToJson());

    public static bool Supports(string platformId, string? hardwareId = null) =>
        Platforms.PlatformFamily.Base(platformId) is "mac" or "dos-x86" or "amiga" or "c64" or "c128" or "msx" or "atari8" or "zx-spectrum" or "atari-st" or "archimedes" or "nes" or "sms" or "gamegear" or "lynx" or "megadrive" ||
        (platformId == "apple2" && (hardwareId is null || Platforms.Source.AppleGraphics.Is128K(hardwareId)));

    public static int VertexLimit(string platformId) => GameAssetJson.IsEightBit(platformId) ? 64 : 256;
    public static int RecommendedLines(string platformId) => GameAssetJson.IsEightBit(platformId) ? 64 : 256;
    public int StaticBytes() => Vertices.Count * 6 + Math.Max(1, Edges.Count) * 3 +
        Math.Max(1, Faces.Where(f => f.Visible).Sum(f => 2 + f.V.Count)) + Scene.Count * 14 + 32;

    public IReadOnlyList<string> Validate(string? platformId = null, string? hardwareId = null, IEnumerable<string>? projectMeshes = null)
    {
        var errors = new List<string>();
        var limit = platformId is null ? 256 : VertexLimit(platformId);
        if (!GameAssetJson.IsIdentifier(Name)) errors.Add("The mesh name must be a C identifier.");
        if (platformId is not null && !Supports(platformId, hardwareId)) errors.Add("Mesh rendering is unavailable on this target.");
        if (Vertices.Count < 3 || Vertices.Count > limit) errors.Add($"Use 3 to {limit} vertices on this target.");
        if (Edges.Count > 512) errors.Add("Use at most 512 edges.");
        if (Faces.Count > 256) errors.Add("Use at most 256 faces.");
        if (Scene.Count > 32) errors.Add("Use at most 32 scene instances.");
        for (var i = 0; i < Vertices.Count; i++)
        {
            var vertex = Vertices[i];
            if (vertex.X is < -2048 or > 2047 || vertex.Y is < -2048 or > 2047 || vertex.Z is < -2048 or > 2047)
                errors.Add($"Vertex {i + 1}: coordinates must be between -2048 and 2047.");
        }

        bool ValidIndex(int index) => index >= 0 && index < Vertices.Count;
        var pairs = new HashSet<(int, int)>();
        for (var i = 0; i < Edges.Count; i++)
        {
            var edge = Edges[i];
            if (!ValidIndex(edge.A) || !ValidIndex(edge.B) || edge.A == edge.B)
                errors.Add($"Edge {i + 1}: use two different vertex indices that exist.");
            if (!pairs.Add((Math.Min(edge.A, edge.B), Math.Max(edge.A, edge.B))))
                errors.Add($"Edge {i + 1}: this pair already has an edge.");
            if (edge.Color is < 0 or > 15) errors.Add($"Edge {i + 1}: use a palette index from 0 to 15.");
        }

        for (var i = 0; i < Faces.Count; i++)
        {
            var face = Faces[i];
            if (face.V.Count is < 3 or > 8 || face.V.Any(index => !ValidIndex(index)) || face.V.Distinct().Count() != face.V.Count)
                errors.Add($"Face {i + 1}: use 3 to 8 distinct vertex indices that exist.");
            if (face.Color is < 0 or > 15) errors.Add($"Face {i + 1}: use a palette index from 0 to 15.");
        }

        var names = (projectMeshes ?? []).Append(Name).ToHashSet(StringComparer.Ordinal);
        for (var i = 0; i < Scene.Count; i++)
        {
            var item = Scene[i];
            if (!GameAssetJson.IsIdentifier(item.Mesh) || !names.Contains(item.Mesh)) errors.Add($"Scene instance {i + 1}: choose an existing mesh by name.");
            if (item.Ax is < 0 or > 255 || item.Ay is < 0 or > 255 || item.Az is < 0 or > 255)
                errors.Add($"Scene instance {i + 1}: angles must be between 0 and 255.");
            if (item.X is < -32768 or > 32767 || item.Y is < -32768 or > 32767 || item.Z is < -32768 or > 32767)
                errors.Add($"Scene instance {i + 1}: positions must fit signed 16-bit coordinates.");
        }

        if (Camera.Fov is < 30 or > 150) errors.Add("Camera field of view must be between 30 and 150 degrees.");
        if (Camera.Near is < 1 or > 255) errors.Add("The near plane must be between 1 and 255.");
        if (Camera.Far is < 256 or > 32000 || Camera.Far <= Camera.Near) errors.Add("The far plane must be between 256 and 32000 and beyond the near plane.");
        EditorAssetExport.CheckBudget(errors, StaticBytes() + 512, platformId);
        return errors;
    }

    public IReadOnlyList<string> Warnings()
    {
        var warnings = new List<string>();
        for (var i = 0; i < Faces.Count; i++)
        {
            var indices = Faces[i].V;
            if (indices.Count < 4 || indices.Any(index => index < 0 || index >= Vertices.Count)) continue;
            var a = Vertices[indices[0]];
            var b = Vertices[indices[1]];
            long nx = 0, ny = 0, nz = 0;
            foreach (var index in indices.Skip(2))
            {
                var c = Vertices[index];
                nx = (long)(b.Y - a.Y) * (c.Z - a.Z) - (long)(b.Z - a.Z) * (c.Y - a.Y);
                ny = (long)(b.Z - a.Z) * (c.X - a.X) - (long)(b.X - a.X) * (c.Z - a.Z);
                nz = (long)(b.X - a.X) * (c.Y - a.Y) - (long)(b.Y - a.Y) * (c.X - a.X);
                if (nx != 0 || ny != 0 || nz != 0) break;
            }

            var tolerance = Math.Abs(nx) + Math.Abs(ny) + Math.Abs(nz);
            if (indices.Any(index =>
            {
                var v = Vertices[index];
                return Math.Abs(nx * (v.X - a.X) + ny * (v.Y - a.Y) + nz * (v.Z - a.Z)) > tolerance;
            })) warnings.Add($"Face {i + 1}: vertices are not coplanar within one grid unit per axis.");
        }

        return warnings;
    }

    public void RemoveVertex(int index)
    {
        Vertices.RemoveAt(index);
        Edges.RemoveAll(edge => edge.A == index || edge.B == index);
        for (var i = 0; i < Edges.Count; i++)
        {
            var edge = Edges[i];
            Edges[i] = edge with { A = edge.A > index ? edge.A - 1 : edge.A, B = edge.B > index ? edge.B - 1 : edge.B };
        }
        Faces.RemoveAll(face => face.V.Contains(index));
        foreach (var face in Faces)
            for (var i = 0; i < face.V.Count; i++)
                if (face.V[i] > index) face.V[i]--;
    }

    public static MeshDocument Sample() => Primitive("ship");

    public static MeshDocument Primitive(string kind, int sides = 8)
    {
        var mesh = new MeshDocument { Name = kind };
        if (kind is "ship" or "pyramid")
        {
            mesh.Vertices = kind == "ship"
                ? [new(0, 0, 84), new(-48, -12, -48), new(48, -12, -48), new(0, 27, -35), new(0, -18, -38)]
                : [new(-48, -32, -48), new(48, -32, -48), new(48, -32, 48), new(-48, -32, 48), new(0, 62, 0)];
            mesh.Faces = kind == "ship"
                ? [Face(0, 3, 1), Face(0, 2, 3), Face(0, 1, 4), Face(0, 4, 2), Face(1, 3, 2), Face(1, 2, 4)]
                : [Face(0, 1, 2, 3), Face(1, 0, 4), Face(2, 1, 4), Face(3, 2, 4), Face(0, 3, 4)];
        }
        else
        {
            sides = kind switch { "cube" or "tank" => 4, "prism" => 3, _ => Math.Clamp(sides, 3, 32) };
            for (var ring = 0; ring < 2; ring++)
            for (var i = 0; i < sides; i++)
            {
                var angle = i * 256 / sides + (sides == 4 ? 32 : 0);
                var radius = kind == "asteroid" ? 45 + (i * 17 + ring * 7) % 18 : 64;
                var x = MeshProjection.Sin(angle + 64) * radius / 256;
                var z = MeshProjection.Sin(angle) * radius / 256;
                mesh.Vertices.Add(new(x, (ring * 2 - 1) * (kind == "tank" ? 23 : 45), kind == "tank" ? z * 3 / 2 : z));
            }
            for (var i = 0; i < sides; i++)
            {
                var next = (i + 1) % sides;
                mesh.Faces.Add(Face(next, i, i + sides, next + sides));
            }
            AddCap(Enumerable.Range(0, sides).ToList());
            AddCap(Enumerable.Range(sides, sides).Reverse().ToList());
        }

        var edges = new HashSet<(int, int)>();
        foreach (var face in mesh.Faces)
        for (var i = 0; i < face.V.Count; i++)
        {
            var a = face.V[i];
            var b = face.V[(i + 1) % face.V.Count];
            if (edges.Add((Math.Min(a, b), Math.Max(a, b)))) mesh.Edges.Add(new(a, b));
        }
        return mesh;

        void AddCap(List<int> cap)
        {
            if (cap.Count <= 8) mesh.Faces.Add(Face([.. cap]));
            else while (cap.Count > 2)
            {
                var count = Math.Min(8, cap.Count);
                mesh.Faces.Add(Face([.. cap.Take(count)]));
                cap.RemoveRange(1, count - 2);
            }
        }
        static MeshFace Face(params int[] indices) => new() { V = [.. indices], Color = 3 };
    }

    public static (MeshDocument Mesh, IReadOnlyList<string> Warnings) ImportObj(string name, string text)
    {
        var mesh = new MeshDocument { Name = name };
        var warnings = new List<string>();
        var vertices = new List<(double X, double Y, double Z)?>();
        var pairs = new HashSet<(int, int)>();
        var lineNumber = 0;
        using var reader = new StringReader(text);
        while (reader.ReadLine() is { } line)
        {
            lineNumber++;
            var parts = line.Split('#', 2)[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) continue;
            bool Number(int index, out double value) =>
                double.TryParse(parts[index], NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);
            if (parts[0] == "v")
            {
                if (parts.Length >= 4 && vertices.Count < 256 && Number(1, out var x) && Number(2, out var y) && Number(3, out var z))
                    vertices.Add((x, y, z));
                else
                {
                    vertices.Add(null);
                    warnings.Add($"Line {lineNumber}: dropped invalid or excess vertex.");
                }
            }
            else if (parts[0] is "l" or "f")
            {
                var indices = parts.Skip(1).Select(part =>
                {
                    if (!int.TryParse(part.Split('/')[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) || index == 0) return -1;
                    return index < 0 ? vertices.Count + index : index - 1;
                }).ToArray();
                if (indices.Length < 2 || indices.Any(index => index < 0 || index >= vertices.Count || vertices[index] is null))
                {
                    warnings.Add($"Line {lineNumber}: dropped geometry with invalid vertex references.");
                    continue;
                }
                if (parts[0] == "f")
                {
                    if (indices.Length is < 3 or > 8 || mesh.Faces.Count == 256 || indices.Distinct().Count() != indices.Length)
                    {
                        warnings.Add($"Line {lineNumber}: dropped invalid or excess face.");
                        continue;
                    }
                    mesh.Faces.Add(new() { V = [.. indices] });
                }
                for (var i = 0; i < indices.Length - (parts[0] == "l" ? 1 : 0); i++)
                {
                    var a = indices[i];
                    var b = indices[(i + 1) % indices.Length];
                    if (a == b || !pairs.Add((Math.Min(a, b), Math.Max(a, b)))) continue;
                    if (mesh.Edges.Count == 512)
                    {
                        warnings.Add($"Line {lineNumber}: dropped excess edge.");
                        continue;
                    }
                    mesh.Edges.Add(new(a, b));
                }
            }
            else warnings.Add($"Line {lineNumber}: ignored '{parts[0]}'.");
        }

        var valid = vertices.OfType<(double X, double Y, double Z)>().ToArray();
        var max = valid.Select(v => Math.Max(Math.Abs(v.X), Math.Max(Math.Abs(v.Y), Math.Abs(v.Z)))).DefaultIfEmpty(0).Max();
        int Coordinate(double value) => (int)Math.Round(max > 2047 ? value / max * 2047 : value, MidpointRounding.AwayFromZero);
        mesh.Vertices = valid.Select(v => new MeshVertex(Coordinate(v.X), Coordinate(v.Y), Coordinate(v.Z))).ToList();
        var remap = new int[vertices.Count];
        var next = 0;
        for (var i = 0; i < vertices.Count; i++) if (vertices[i] is not null) remap[i] = next++;
        mesh.Edges = mesh.Edges.Select(e => e with { A = remap[e.A], B = remap[e.B] }).ToList();
        foreach (var face in mesh.Faces) face.V = face.V.Select(i => remap[i]).ToList();
        return (mesh, warnings);
    }
}
