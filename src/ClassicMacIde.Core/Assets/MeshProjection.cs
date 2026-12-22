
namespace ClassicMacIde.Core.Assets;

public enum MeshRenderMode { Wireframe, HiddenLine, Flat }
public readonly record struct MeshPixel(int X, int Y);
public readonly record struct MeshLine(MeshPixel A, MeshPixel B, int Color);
public sealed record MeshFrame(IReadOnlyList<MeshLine> Lines, IReadOnlyList<MeshLine> Spans);

/// <summary>Integer mesh pipeline shared with retro_mesh.c. Rotation rounds down; projection and clipping truncate toward zero.</summary>
public static class MeshProjection
{
    private static readonly short[] QuarterSine = [0, 6, 13, 19, 25, 31, 38, 44, 50, 56, 62, 68, 74, 80, 86, 92, 98, 104, 109, 115, 121, 126, 132, 137, 142, 147, 152, 157, 162, 167, 172, 177, 181, 185, 190, 194, 198, 202, 206, 209, 213, 216, 220, 223, 226, 229, 231, 234, 237, 239, 241, 243, 245, 247, 248, 250, 251, 252, 253, 254, 255, 255, 256, 256, 256];

    public static int Sin(int angle)
    {
        angle &= 255;
        var index = angle & 63;
        var magnitude = QuarterSine[(angle & 64) == 0 ? index : 64 - index];
        return (angle & 128) == 0 ? magnitude : -magnitude;
    }

    public static MeshVertex Transform(MeshVertex v, MeshInstance pose)
    {
        static (int, int) Rotate(int a, int b, int angle)
        {
            var s = Sin(angle);
            var c = Sin(angle + 64);
            return ((a * c - b * s) >> 8, (a * s + b * c) >> 8);
        }

        var (z, x) = Rotate(v.Z, v.X, pose.Ay);
        var (y, pitchedZ) = Rotate(v.Y, z, pose.Ax);
        (x, y) = Rotate(x, y, pose.Az);
        return new(x + pose.X, y + pose.Y, pitchedZ + pose.Z);
    }

    public static bool TryProject(MeshVertex point, MeshCamera camera, int width, int height, out MeshPixel pixel)
    {
        pixel = default;
        if (point.Z < camera.Near || point.Z > camera.Far) return false;
        pixel = Project(point, width, height, camera.FocalLength(width));
        return true;
    }

    private static MeshPixel Project(MeshVertex point, int width, int height, int focal) => new(
        Math.Clamp(width / 2 + point.X * focal / point.Z, -32767, 32767),
        Math.Clamp(height / 2 - point.Y * focal / point.Z, -32767, 32767));

    private static MeshVertex AtDepth(MeshVertex a, MeshVertex b, int plane) => new(
        a.X + (int)((long)(b.X - a.X) * (plane - a.Z) / (b.Z - a.Z)),
        a.Y + (int)((long)(b.Y - a.Y) * (plane - a.Z) / (b.Z - a.Z)), plane);

    public static MeshFrame Render(MeshDocument mesh, MeshInstance pose, int width, int height, MeshRenderMode mode, MeshCamera? camera = null)
    {
        camera ??= mesh.Camera;
        var points = mesh.Vertices.Select(v => Transform(v, pose)).ToArray();
        var focal = camera.FocalLength(width);
        var lines = new List<MeshLine>();
        var spans = new List<MeshLine>();
        var front = new HashSet<(int, int)>();
        var attached = new HashSet<(int, int)>();

        if (mode != MeshRenderMode.Wireframe)
        foreach (var face in mesh.Faces.Where(face => face.Visible).OrderByDescending(face => face.V.Sum(i => points[i].Z) / face.V.Count))
        {
            var boundary = face.V.Select(i => points[i]).ToList();
            var polygon = ClipPolygon(ClipPolygon(boundary, camera.Near, true), camera.Far, false)
                .Select(p => Project(p, width, height, focal)).ToArray();
            long area = 0;
            for (var i = 0; i < polygon.Length; i++)
            {
                var a = polygon[i];
                var b = polygon[(i + 1) % polygon.Length];
                area += (long)a.X * b.Y - (long)b.X * a.Y;
            }
            for (var i = 0; i < face.V.Count; i++)
            {
                var key = Pair(face.V[i], face.V[(i + 1) % face.V.Count]);
                attached.Add(key);
                if (area > 0) front.Add(key);
            }
            if (area <= 0 || mode != MeshRenderMode.Flat) continue;
            for (var y = Math.Max(0, polygon.Min(p => p.Y)); y < Math.Min(height, polygon.Max(p => p.Y)); y++)
            {
                var intersections = new List<int>(polygon.Length);
                for (var i = 0; i < polygon.Length; i++)
                {
                    var a = polygon[i];
                    var b = polygon[(i + 1) % polygon.Length];
                    if (a.Y > b.Y) (a, b) = (b, a);
                    if (a.Y <= y && y < b.Y) intersections.Add(a.X + Interpolate(b.X - a.X, y - a.Y, b.Y - a.Y));
                }
                intersections.Sort();
                for (var i = 0; i + 1 < intersections.Count; i += 2)
                {
                    var left = Math.Max(0, intersections[i]);
                    var right = Math.Min(width - 1, intersections[i + 1]);
                    if (left <= right) spans.Add(new(new(left, y), new(right, y), face.Color));
                }
            }
        }

        foreach (var edge in mesh.Edges)
        {
            var key = Pair(edge.A, edge.B);
            if (attached.Contains(key) && !front.Contains(key)) continue;
            var a = points[edge.A];
            var b = points[edge.B];
            if (!ClipDepth(ref a, ref b, camera.Near, true) || !ClipDepth(ref a, ref b, camera.Far, false)) continue;
            var pa = Project(a, width, height, focal);
            var pb = Project(b, width, height, focal);
            if (ClipScreen(ref pa, ref pb, width, height)) lines.Add(new(pa, pb, edge.Color));
        }
        return new(lines, spans);
    }

    private static (int, int) Pair(int a, int b) => (Math.Min(a, b), Math.Max(a, b));
    private static bool Inside(MeshVertex point, int plane, bool near) => near ? point.Z >= plane : point.Z <= plane;

    private static bool ClipDepth(ref MeshVertex a, ref MeshVertex b, int plane, bool near)
    {
        var insideA = Inside(a, plane, near);
        var insideB = Inside(b, plane, near);
        if (!insideA && !insideB) return false;
        if (!insideA) a = AtDepth(a, b, plane);
        else if (!insideB) b = AtDepth(b, a, plane);
        return true;
    }

    private static List<MeshVertex> ClipPolygon(List<MeshVertex> input, int plane, bool near)
    {
        var result = new List<MeshVertex>();
        if (input.Count == 0) return result;
        var previous = input[^1];
        foreach (var current in input)
        {
            var inside = Inside(current, plane, near);
            if (Inside(previous, plane, near) != inside) result.Add(AtDepth(previous, current, plane));
            if (inside) result.Add(current);
            previous = current;
        }
        return result;
    }

    private static int Interpolate(int delta, int offset, int range) => (int)((long)delta * offset / range);

    private static bool ClipScreen(ref MeshPixel a, ref MeshPixel b, int width, int height)
    {
        int Code(MeshPixel p) => (p.X < 0 ? 1 : p.X >= width ? 2 : 0) | (p.Y < 0 ? 4 : p.Y >= height ? 8 : 0);
        while (true)
        {
            var ca = Code(a);
            var cb = Code(b);
            if ((ca | cb) == 0) return true;
            if ((ca & cb) != 0) return false;
            var code = ca != 0 ? ca : cb;
            MeshPixel p;
            if ((code & 12) != 0)
            {
                var y = (code & 4) != 0 ? 0 : height - 1;
                p = new(a.X + Interpolate(b.X - a.X, y - a.Y, b.Y - a.Y), y);
            }
            else
            {
                var x = (code & 1) != 0 ? 0 : width - 1;
                p = new(x, a.Y + Interpolate(b.Y - a.Y, x - a.X, b.X - a.X));
            }
            if (ca != 0) a = p;
            else b = p;
        }
    }
}
