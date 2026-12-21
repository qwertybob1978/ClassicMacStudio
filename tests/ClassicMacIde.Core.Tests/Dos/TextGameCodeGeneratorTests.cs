using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms.Toolchains;
using Xunit;

namespace ClassicMacIde.Core.Tests.Dos;

public sealed class TextGameCodeGeneratorTests
{
    private static NodeGraph Sample()
    {
        GraphNode Node(string id, string kind, string title, string key, string text) =>
            new(id, kind, title, 0, 0, new Dictionary<string, string> { [key] = text });
        return NodeGraph.Empty
            .AddNode(new GraphNode("start1", "start", "Start", 0, 0, new Dictionary<string, string>()))
            .AddNode(Node("room1", "room", "Hall", "description", "A \"dark\" hall.\nCold."))
            .AddNode(Node("choice1", "choice", "Door", "prompt", "Open the door?"))
            .AddNode(Node("ending1", "ending", "Win", "text", "You win!"))
            .Connect(new GraphEdge("start1", "next", "room1", "in"))
            .Connect(new GraphEdge("room1", "north", "choice1", "in"))
            .Connect(new GraphEdge("choice1", "yes", "ending1", "in"));
    }

    [Fact]
    public void GeneratesTablesStartingAtTheRoomAfterStart()
    {
        var code = TextGameCodeGenerator.Generate(Sample());
        Assert.Contains("int here = 0;", code);
        Assert.Contains("{ KIND_ROOM, \"A \\\"dark\\\" hall.\\nCold.\", { 1, -1, -1, -1 } }", code);
        Assert.Contains("{ KIND_CHOICE, \"Open the door?\", { 2, -1, -1, -1 } }", code);
        Assert.Contains("{ KIND_ENDING, \"You win!\", { -1, -1, -1, -1 } }", code);
        Assert.Contains("void flow_game_run(void)", code);
    }

    [Fact]
    public void RejectsFlowsWithoutAStartOrConnection()
    {
        Assert.Throws<InvalidOperationException>(() => TextGameCodeGenerator.Generate(NodeGraph.Empty));
        var unconnected = NodeGraph.Empty.AddNode(new GraphNode("start1", "start", "Start", 0, 0, new Dictionary<string, string>()));
        Assert.Throws<InvalidOperationException>(() => TextGameCodeGenerator.Generate(unconnected));
    }

    [Fact]
    public void GeneratedCodeCompilesWithCc65WhenInstalled()
    {
        var root = AppContext.BaseDirectory;
        while (root is not null && !Directory.Exists(Path.Combine(root, ".local-tools"))) root = Path.GetDirectoryName(root);
        if (root is null || Cc65Toolchain.Locate(root) is not { } cc65) return;
        var dir = Path.Combine(Path.GetTempPath(), "flow-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var flow = Path.Combine(dir, "flow_game.c");
            var main = Path.Combine(dir, "main.c");
            File.WriteAllText(flow, TextGameCodeGenerator.Generate(Sample()));
            File.WriteAllText(main, "void flow_game_run(void);\nint main(void){flow_game_run();return 0;}\n");
            var command = cc65.CreateBuild("c64", [flow, main], Path.Combine(dir, "g.prg"), dir);
            var start = new System.Diagnostics.ProcessStartInfo(command.FileName) { WorkingDirectory = dir, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in command.Arguments) start.ArgumentList.Add(argument);
            using var process = System.Diagnostics.Process.Start(start)!;
            var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, output);
            Assert.True(File.Exists(Path.Combine(dir, "g.prg")));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}
