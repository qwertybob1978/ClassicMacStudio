using System.Text.Json.Nodes;

namespace ClassicMacIde.Mcp;

/// <summary>A tool exposed to MCP clients. <see cref="Mutates"/> marks tools that change files.</summary>
public sealed record McpTool(
    string Name,
    string Description,
    JsonObject InputSchema,
    Func<JsonObject, string> Run,
    bool Mutates = false);

/// <summary>Raised for bad arguments; reported to the client as a tool error.</summary>
public sealed class McpToolException(string message) : Exception(message);
