using System.Text.Json;
using System.Text.Json.Nodes;

namespace ClassicMacIde.Mcp;

/// <summary>
/// A minimal Model Context Protocol server (JSON-RPC 2.0, one message per
/// line on stdio). It implements initialize, ping, tools/list and tools/call.
/// </summary>
public sealed class McpServer(IReadOnlyList<McpTool> tools)
{
    public const string ServerName = "classicmacstudio";
    public const string ServerVersion = "0.1";
    private const string DefaultProtocolVersion = "2024-11-05";

    private readonly Dictionary<string, McpTool> _tools = tools.ToDictionary(tool => tool.Name, StringComparer.Ordinal);

    /// <summary>Handles one message and returns the response line, or null for notifications.</summary>
    public string? Handle(string line)
    {
        JsonNode? node;
        try
        {
            node = JsonNode.Parse(line);
        }
        catch (JsonException)
        {
            return Error(null, -32700, "Parse error");
        }

        if (node is not JsonObject request || request["method"]?.GetValue<string>() is not { } method)
        {
            return Error(node is JsonObject o ? o["id"]?.DeepClone() : null, -32600, "Invalid request");
        }

        var id = request["id"]?.DeepClone();
        if (id is null)
        {
            return null; // a notification (for example notifications/initialized)
        }

        var parameters = request["params"] as JsonObject ?? [];
        try
        {
            return method switch
            {
                "initialize" => Result(id, new JsonObject
                {
                    ["protocolVersion"] = parameters["protocolVersion"]?.GetValue<string>() ?? DefaultProtocolVersion,
                    ["capabilities"] = new JsonObject { ["tools"] = new JsonObject() },
                    ["serverInfo"] = new JsonObject { ["name"] = ServerName, ["version"] = ServerVersion },
                }),
                "ping" => Result(id, new JsonObject()),
                "tools/list" => Result(id, new JsonObject
                {
                    ["tools"] = new JsonArray(_tools.Values.Select(tool => (JsonNode)new JsonObject
                    {
                        ["name"] = tool.Name,
                        ["description"] = tool.Description,
                        ["inputSchema"] = tool.InputSchema.DeepClone(),
                        ["annotations"] = new JsonObject { ["readOnlyHint"] = !tool.Mutates },
                    }).ToArray()),
                }),
                "tools/call" => Result(id, CallTool(parameters)),
                _ => Error(id, -32601, $"Method not found: {method}"),
            };
        }
        catch (McpToolException error)
        {
            return Error(id, -32602, error.Message);
        }
    }

    private JsonObject CallTool(JsonObject parameters)
    {
        var name = parameters["name"]?.GetValue<string>();
        if (name is null || !_tools.TryGetValue(name, out var tool))
        {
            throw new McpToolException($"Unknown tool '{name}'.");
        }

        var arguments = parameters["arguments"] as JsonObject ?? [];
        try
        {
            return McpTools.TextResult(tool.Run(arguments));
        }
        catch (McpToolException error)
        {
            return McpTools.TextResult(error.Message, isError: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or FormatException)
        {
            return McpTools.TextResult($"The tool failed: {error.Message}", isError: true);
        }
    }

    private static string Result(JsonNode id, JsonObject result) =>
        new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["result"] = result }.ToJsonString();

    private static string Error(JsonNode? id, int code, string message) =>
        new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id,
            ["error"] = new JsonObject { ["code"] = code, ["message"] = message },
        }.ToJsonString();
}
