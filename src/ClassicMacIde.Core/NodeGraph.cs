using System.Text.Json;

namespace ClassicMacIde.Core;

/// <summary>A connection point on a node kind.</summary>
public sealed record NodePortDefinition(string Name, bool IsOutput);

/// <summary>
/// A kind of node an editor offers (for example "Room" or "Choice" in the
/// text-game flow editor). Platforms and editors register their own kinds.
/// </summary>
public sealed record NodeKindDefinition(
    string Id,
    string DisplayName,
    IReadOnlyList<NodePortDefinition> Ports,
    IReadOnlyList<string> PropertyNames)
{
    public NodePortDefinition? FindPort(string name, bool isOutput) =>
        Ports.FirstOrDefault(port => port.IsOutput == isOutput && port.Name == name);
}

public sealed record GraphNode(
    string Id,
    string KindId,
    string Title,
    double X,
    double Y,
    IReadOnlyDictionary<string, string> Properties);

public sealed record GraphEdge(string FromNode, string FromPort, string ToNode, string ToPort);

/// <summary>
/// An immutable node graph with validation against a set of node kinds.
/// Mutating methods return a new graph, which keeps undo simple.
/// </summary>
public sealed record NodeGraph
{
    public const int CurrentVersion = 1;

    public IReadOnlyList<GraphNode> Nodes { get; init; } = [];

    public IReadOnlyList<GraphEdge> Edges { get; init; } = [];

    public static NodeGraph Empty { get; } = new();

    public GraphNode? FindNode(string id) => Nodes.FirstOrDefault(node => node.Id == id);

    public NodeGraph AddNode(GraphNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (FindNode(node.Id) is not null)
        {
            throw new ArgumentException($"A node with id '{node.Id}' already exists.", nameof(node));
        }

        return this with { Nodes = [.. Nodes, node] };
    }

    public NodeGraph MoveNode(string id, double x, double y) =>
        this with
        {
            Nodes = Nodes.Select(node => node.Id == id ? node with { X = x, Y = y } : node).ToArray(),
        };

    public NodeGraph UpdateNode(string id, Func<GraphNode, GraphNode> change) =>
        this with { Nodes = Nodes.Select(node => node.Id == id ? change(node) : node).ToArray() };

    /// <summary>Removes a node and every edge attached to it.</summary>
    public NodeGraph RemoveNode(string id) =>
        this with
        {
            Nodes = Nodes.Where(node => node.Id != id).ToArray(),
            Edges = Edges.Where(edge => edge.FromNode != id && edge.ToNode != id).ToArray(),
        };

    public NodeGraph Connect(GraphEdge edge) =>
        Edges.Contains(edge) ? this : this with { Edges = [.. Edges, edge] };

    public NodeGraph Disconnect(GraphEdge edge) =>
        this with { Edges = Edges.Where(existing => existing != edge).ToArray() };

    /// <summary>Returns a fresh id of the form <c>prefixN</c> that no node uses.</summary>
    public string NewNodeId(string prefix)
    {
        for (var n = 1; ; n++)
        {
            var id = prefix + n;
            if (FindNode(id) is null)
            {
                return id;
            }
        }
    }

    /// <summary>Lists every problem with the graph; empty means valid.</summary>
    public IReadOnlyList<string> Validate(IReadOnlyDictionary<string, NodeKindDefinition> kinds)
    {
        ArgumentNullException.ThrowIfNull(kinds);
        var problems = new List<string>();
        foreach (var duplicate in Nodes.GroupBy(node => node.Id).Where(group => group.Count() > 1))
        {
            problems.Add($"Node id '{duplicate.Key}' is used more than once.");
        }

        foreach (var node in Nodes.Where(node => !kinds.ContainsKey(node.KindId)))
        {
            problems.Add($"Node '{node.Id}' has unknown kind '{node.KindId}'.");
        }

        foreach (var edge in Edges)
        {
            var from = FindNode(edge.FromNode);
            var to = FindNode(edge.ToNode);
            if (from is null || to is null)
            {
                problems.Add($"Edge {edge.FromNode}.{edge.FromPort} -> {edge.ToNode}.{edge.ToPort} references a missing node.");
                continue;
            }

            if (kinds.TryGetValue(from.KindId, out var fromKind) && fromKind.FindPort(edge.FromPort, true) is null)
            {
                problems.Add($"Node '{from.Id}' has no output port '{edge.FromPort}'.");
            }

            if (kinds.TryGetValue(to.KindId, out var toKind) && toKind.FindPort(edge.ToPort, false) is null)
            {
                problems.Add($"Node '{to.Id}' has no input port '{edge.ToPort}'.");
            }
        }

        return problems;
    }

    /// <summary>Nodes that cannot be reached from any node in <paramref name="roots"/> by following edges.</summary>
    public IReadOnlyList<string> FindUnreachable(IEnumerable<string> roots)
    {
        var reached = new HashSet<string>(roots.Where(root => FindNode(root) is not null));
        var queue = new Queue<string>(reached);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var edge in Edges.Where(edge => edge.FromNode == current))
            {
                if (reached.Add(edge.ToNode))
                {
                    queue.Enqueue(edge.ToNode);
                }
            }
        }

        return Nodes.Select(node => node.Id).Where(id => !reached.Contains(id)).ToArray();
    }

    public string ToJson() => JsonSerializer.Serialize(
        new GraphFile { Version = CurrentVersion, Nodes = [.. Nodes], Edges = [.. Edges] },
        JsonOptions);

    public static NodeGraph FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        GraphFile? file;
        try
        {
            file = JsonSerializer.Deserialize<GraphFile>(json, JsonOptions);
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"The graph file is not valid JSON: {error.Message}", error);
        }

        if (file is null)
        {
            throw new InvalidDataException("The graph file is empty.");
        }

        if (file.Version > CurrentVersion)
        {
            throw new NotSupportedException(
                $"Graph version {file.Version} was written by a newer ClassicMacStudio.");
        }

        return new NodeGraph { Nodes = file.Nodes ?? [], Edges = file.Edges ?? [] };
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    private sealed class GraphFile
    {
        public int Version { get; set; }

        public List<GraphNode>? Nodes { get; set; }

        public List<GraphEdge>? Edges { get; set; }
    }
}

/// <summary>Node kinds for the text-game flow editor (rooms, choices, endings).</summary>
public static class TextGameFlowKinds
{
    public static IReadOnlyDictionary<string, NodeKindDefinition> All { get; } =
        new Dictionary<string, NodeKindDefinition>
        {
            ["start"] = new("start", "Start", [new("next", true)], []),
            ["room"] = new("room", "Room",
                [new("in", false), new("north", true), new("south", true), new("east", true), new("west", true)],
                ["description"]),
            ["choice"] = new("choice", "Choice",
                [new("in", false), new("yes", true), new("no", true)],
                ["prompt"]),
            ["ending"] = new("ending", "Ending", [new("in", false)], ["text"]),
        };
}
