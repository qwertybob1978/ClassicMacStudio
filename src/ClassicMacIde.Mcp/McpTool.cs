using System.Text.Json.Nodes;

namespace ClassicMacIde.Mcp;

/// <summary>A read-only tool exposed to MCP clients.</summary>
public sealed record McpTool(
    string Name,
    string Description,
    JsonObject InputSchema,
    Func<JsonObject, string> Run);

/// <summary>Raised for bad arguments; reported to the client as a tool error.</summary>
public sealed class McpToolException(string message) : Exception(message);
