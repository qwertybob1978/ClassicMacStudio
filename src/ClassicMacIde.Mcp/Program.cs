using System.Text;
using ClassicMacIde.Mcp;

// MCP over stdio: one JSON-RPC message per line on stdin, one response per line on stdout.
// Nothing else may be written to stdout. Diagnostics go to stderr.
Console.InputEncoding = new UTF8Encoding(false);
Console.OutputEncoding = new UTF8Encoding(false);
var server = new McpServer(McpTools.Create());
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
