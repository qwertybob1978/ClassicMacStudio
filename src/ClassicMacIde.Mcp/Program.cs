using System.Text;
using ClassicMacIde.Mcp;

// MCP over stdio: one JSON-RPC message per line on stdin, one response per line on stdout.
// Set CMS_MCP_READONLY=1 to hide the tools that edit project files.
// Nothing else may be written to stdout. Diagnostics go to stderr.
Console.InputEncoding = new UTF8Encoding(false);
Console.OutputEncoding = new UTF8Encoding(false);
var server = new McpServer(McpTools.Create(includeEditing: Environment.GetEnvironmentVariable("CMS_MCP_READONLY") != "1"));
string? line;
while ((line = Console.In.ReadLine()) is not null)
{
    if (string.IsNullOrWhiteSpace(line))
    {
        continue;
    }

    var response = server.Handle(line);
    if (response is not null)
    {
        Console.Out.WriteLine(response);
        Console.Out.Flush();
    }
}
