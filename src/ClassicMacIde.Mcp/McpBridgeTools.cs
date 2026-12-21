using System.Text.Json;
using System.Text.Json.Nodes;
using ClassicMacIde.Core;

namespace ClassicMacIde.Mcp;

/// <summary>Tools that talk to the running IDE over the named-pipe bridge (the IDE must be open).</summary>
public static class McpBridgeTools
{
    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };

    public static IReadOnlyList<McpTool> Create() =>
    [
        new("ide_status",
            "Report what the running IDE has open: project file, platform, target profile, status line, and whether Build & Run is available.",
            Schema(), _ => Call("status")),
        new("ide_output",
            "Read the last lines of the running IDE's Build Output pane.",
            Schema(("lines", "integer", "How many trailing lines to return (default 80).")),
            args => Call("output", args)),
        new("ide_problems",
            "List the build problems (errors and warnings) currently shown in the running IDE's Problems tab.",
            Schema(), _ => Call("problems")),
        new("ide_build_and_run",
            "Ask the running IDE to build the open project and start it in the emulator. The person at the IDE is asked to approve first.",
            Schema(), _ => Call("build_and_run"), Mutates: true),
    ];

    private static string Call(string op, JsonObject? args = null)
    {
        try
        {
            return IdeBridge.Request(op, args).ToJsonString(Pretty);
        }
        catch (IdeBridgeException error)
        {
            throw new McpToolException(error.Message);
        }
    }

    private static JsonObject Schema(params (string Name, string Type, string Description)[] properties)
    {
        var props = new JsonObject();
        foreach (var (name, type, description) in properties)
        {
            props[name] = new JsonObject { ["type"] = type, ["description"] = description };
        }

        return new JsonObject { ["type"] = "object", ["properties"] = props };
    }
}
