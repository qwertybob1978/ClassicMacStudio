using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public sealed class NodeGraphTests
{
    private static readonly IReadOnlyDictionary<string, string> NoProps = new Dictionary<string, string>();

    private static NodeGraph Sample() =>
        NodeGraph.Empty
            .AddNode(new GraphNode("s", "start", "Start", 0, 0, NoProps))
            .AddNode(new GraphNode("r1", "room", "Hall", 100, 0, NoProps))
            .AddNode(new GraphNode("e", "ending", "Win", 200, 0, NoProps))
            .AddNode(new GraphNode("lost", "room", "Cellar", 0, 100, NoProps))
            .Connect(new GraphEdge("s", "next", "r1", "in"))
            .Connect(new GraphEdge("r1", "north", "e", "in"));

    [Fact]
    public void ValidGraphHasNoProblems() =>
        Assert.Empty(Sample().Validate(TextGameFlowKinds.All));

    [Fact]
    public void ValidationReportsUnknownKindsPortsAndMissingNodes()
    {
        var graph = Sample()
            .AddNode(new GraphNode("x", "mystery", "?", 0, 0, NoProps))
            .Connect(new GraphEdge("r1", "up", "e", "in"))
            .Connect(new GraphEdge("r1", "south", "gone", "in"));

        var problems = graph.Validate(TextGameFlowKinds.All);

        Assert.Contains(problems, p => p.Contains("unknown kind 'mystery'"));
        Assert.Contains(problems, p => p.Contains("no output port 'up'"));
        Assert.Contains(problems, p => p.Contains("missing node"));
    }

    [Fact]
    public void RemovingANodeRemovesItsEdges()
    {
        var graph = Sample().RemoveNode("r1");

        Assert.Empty(graph.Edges);
        Assert.Null(graph.FindNode("r1"));
    }

    [Fact]
    public void DuplicateNodeIdsAndEdgesAreRejectedOrIgnored()
    {
        var graph = Sample();
        Assert.Throws<ArgumentException>(() => graph.AddNode(new GraphNode("s", "start", "x", 0, 0, NoProps)));
        Assert.Equal(graph.Edges.Count, graph.Connect(graph.Edges[0]).Edges.Count);
        Assert.Equal("room3", graph.AddNode(new GraphNode("room1", "room", "a", 0, 0, NoProps))
            .AddNode(new GraphNode("room2", "room", "b", 0, 0, NoProps)).NewNodeId("room"));
    }

    [Fact]
    public void UnreachableNodesAreFoundFromTheStart() =>
        Assert.Equal(["lost"], Sample().FindUnreachable(["s"]));

    [Fact]
    public void GraphRoundTripsThroughJson()
    {
        var graph = Sample().UpdateNode("r1", node => node with
        {
            Properties = new Dictionary<string, string> { ["description"] = "A dark hall." },
        });

        var copy = NodeGraph.FromJson(graph.ToJson());

        Assert.Equal(graph.Nodes.Count, copy.Nodes.Count);
        Assert.Equal(graph.Edges, copy.Edges);
        Assert.Equal("A dark hall.", copy.FindNode("r1")!.Properties["description"]);
        Assert.Throws<InvalidDataException>(() => NodeGraph.FromJson("{ bad"));
        Assert.Throws<NotSupportedException>(() => NodeGraph.FromJson("""{"version":9}"""));
    }
}
