
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace ClassicMacIde.Core.Assets;

public sealed class TechPrerequisites
{
    public List<string> All { get; set; } = [];
    public List<string> Any { get; set; } = [];
}

public sealed class TechNode
{
    public string Id { get; set; } = "technology";
    public string Name { get; set; } = "Technology";
    public string Kind { get; set; } = "structure";
    public string DataRef { get; set; } = "";
    public string Producer { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public TechPrerequisites Requires { get; set; } = new();
    public List<int> AvailableIn { get; set; } = [1, 2];
}

public sealed class TechDocument
{
    public const string FileExtension = ".cmtech";
    public const int CurrentVersion = 1;
    public int Version { get; set; } = CurrentVersion;
    public string Mode { get; set; } = "build";
    public List<string> Resources { get; set; } = ["credits", "power"];
    public List<TechNode> Nodes { get; set; } = [];

    public string ToJson() => JsonSerializer.Serialize(this, GameAssetJson.CamelCaseOptions);
    public static TechDocument FromJson(string json) => GameAssetJson.Read<TechDocument>(json, "tech tree", d => d.Version, CurrentVersion);
    public static TechDocument Load(string path) => FromJson(File.ReadAllText(path));
    public void Save(string path) => File.WriteAllText(path, ToJson());

    public IReadOnlyList<string> Validate(IReadOnlySet<string>? dataRefs = null, string? root = null)
    {
        var errors = new List<string>();
        if (Mode != "build") errors.Add("This exporter expects a build tree.");
        if (Nodes is null || Nodes.Count is < 1 or > 255 || Nodes.Any(n => n is null))
            return ["Use 1 to 255 nodes."];
        if (Resources is null || Resources.Count is < 1 or > 8 || Resources.Any(r => !GameAssetJson.IsIdentifier(r)) ||
            Resources.Distinct(StringComparer.Ordinal).Count() != Resources.Count)
            errors.Add("Use 1 to 8 distinct resource identifiers.");
        var ids = new Dictionary<string, TechNode>(StringComparer.Ordinal);
        for (var i = 0; i < Nodes.Count; i++)
        {
            var n = Nodes[i];
            if (!GameAssetJson.IsIdentifier(n.Id) || !ids.TryAdd(n.Id, n))
                errors.Add($"Node {i + 1} needs a unique identifier.");
            if (string.IsNullOrWhiteSpace(n.Name) || n.Kind is not ("unit" or "structure") ||
                n.X is < 0 or > 255 || n.Y is < 0 or > 255)
                errors.Add($"Node {i + 1} needs a label, a kind and a position from 0 to 255.");
            if (dataRefs is not null && !dataRefs.Contains(n.DataRef))
                errors.Add($"{n.Id}: missing data reference '{n.DataRef}'.");
            if (n.AvailableIn is null || n.AvailableIn.Count == 0 || n.AvailableIn.Any(m => m is < 1 or > 8) ||
                n.AvailableIn.Distinct().Count() != n.AvailableIn.Count)
                errors.Add($"{n.Id}: mission numbers must be distinct and between 1 and 8.");
            if (n.Requires?.All is null || n.Requires.Any is null || n.Requires.All.Count > 2 || n.Requires.Any.Count > 2 ||
                n.Requires.All.Concat(n.Requires.Any).Distinct(StringComparer.Ordinal).Count() != n.Requires.All.Count + n.Requires.Any.Count)
                errors.Add($"{n.Id}: use up to two distinct AND and two OR prerequisites.");
        }
        if (errors.Count != 0) return errors;
        if (root is not null && !ids.ContainsKey(root)) errors.Add($"The tree needs a '{root}' root.");
        foreach (var n in Nodes)
        {
            foreach (var dependency in Dependencies(n))
                if (dependency is null || !ids.ContainsKey(dependency)) errors.Add($"{n.Id}: missing prerequisite '{dependency}'.");
            if (n.Kind == "unit" && (!ids.TryGetValue(n.Producer ?? "", out var producer) || producer.Kind != "structure"))
                errors.Add($"{n.Id}: select a producing structure.");
            if (root is not null && n.Id == root && Dependencies(n).Any())
                errors.Add($"{n.Id}: a root cannot have a prerequisite.");
        }
        if (errors.Count != 0) return errors;

        var active = new HashSet<string>();
        var checkedNodes = new HashSet<string>();
        foreach (var node in Nodes) Visit(node);
        for (var mission = 1; mission <= 8; mission++)
        {
            var owned = new HashSet<string>();
            if (root is not null && ids[root].AvailableIn.Contains(mission)) owned.Add(root);
            bool updated;
            do
            {
                updated = false;
                foreach (var node in Nodes)
                    if (node.AvailableIn.Contains(mission) && (root is null || Dependencies(node).Any()) &&
                        CanUnlock(node, mission, owned)) updated |= owned.Add(node.Id);
            } while (updated);
            foreach (var node in Nodes.Where(n => n.AvailableIn.Contains(mission) && !owned.Contains(n.Id)))
                errors.Add($"{node.Id}: unreachable in mission {mission}.");
        }
        return errors.Distinct().ToArray();

        void Visit(TechNode node)
        {
            if (active.Contains(node.Id)) { errors.Add($"Cycle through '{node.Id}'."); return; }
            if (!checkedNodes.Add(node.Id)) return;
            active.Add(node.Id);
            foreach (var id in Dependencies(node)) Visit(ids[id]);
            active.Remove(node.Id);
        }
    }

    private static IEnumerable<string> Dependencies(TechNode node) =>
        node.Requires.All.Concat(node.Requires.Any).Concat(string.IsNullOrEmpty(node.Producer) ? [] : [node.Producer]);

    public static bool CanUnlock(TechNode node, int mission, IReadOnlySet<string> owned) =>
        node.AvailableIn.Contains(mission) && (string.IsNullOrEmpty(node.Producer) || owned.Contains(node.Producer)) &&
        node.Requires.All.All(owned.Contains) && (node.Requires.Any.Count == 0 || node.Requires.Any.Any(owned.Contains));

    public void Arrange()
    {
        if (Validate().Count != 0) return;
        var ids = Nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);
        var depths = new Dictionary<string, int>(StringComparer.Ordinal);
        int Depth(TechNode n)
        {
            if (!depths.TryGetValue(n.Id, out var value)) depths[n.Id] = value = Dependencies(n).Select(d => Depth(ids[d]) + 1).DefaultIfEmpty().Max();
            return value;
        }
        foreach (var tier in Nodes.GroupBy(Depth))
        {
            var row = 0;
            foreach (var n in tier) { n.X = tier.Key; n.Y = row++; }
        }
    }
}

public static class TechExporters
{
    public static string ToHeader(TechDocument doc, IReadOnlySet<string>? dataRefs = null, string? root = null)
    {
        EditorAssetExport.RequireValid(doc.Validate(dataRefs, root));
        var ids = doc.Nodes.Select((n, i) => (n.Id, i)).ToDictionary(n => n.Id, n => n.i, StringComparer.Ordinal);
        var output = new StringBuilder("#ifndef CMS_TECH_TABLE_H\n#define CMS_TECH_TABLE_H\n");
        output.Append(CultureInfo.InvariantCulture, $"#define TECH_COUNT {doc.Nodes.Count}\n");
        foreach (var node in doc.Nodes)
            output.Append(CultureInfo.InvariantCulture, $"#define TECH_{node.Id} {ids[node.Id]}\n");
        void Table(string name, Func<TechNode, List<string>> refs)
        {
            output.Append($"static const unsigned char {name}[TECH_COUNT][2] = {{\n");
            foreach (var n in doc.Nodes)
                output.Append(CultureInfo.InvariantCulture, $"    {{ {Index(refs(n).ElementAtOrDefault(0))}, {Index(refs(n).ElementAtOrDefault(1))} }},\n");
            output.Append("};\n");
        }
        int Index(string? id) => id is null ? 255 : ids.GetValueOrDefault(id, 255);
        Table("tech_requires", n => n.Requires.All);
        Table("tech_any", n => n.Requires.Any);
        output.Append(GameAssetJson.Bytes("tech_producer", doc.Nodes.Select(n => (byte)Index(n.Producer)).ToArray()));
        output.Append(GameAssetJson.Bytes("tech_avail", doc.Nodes.Select(n => (byte)n.AvailableIn.Sum(m => 1 << (m - 1))).ToArray()));
        return LicenseHeader.Apply("tech_table.h", output.Append("#endif\n").ToString());
    }
}
