using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using ClassicMacIde.Mcp;

namespace ClassicMacIde.Core.Tests;

public sealed class McpServerTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), "cms-mcp-" + Guid.NewGuid().ToString("N"));

    private McpServer NewServer() =>
        new(McpTools.Create(Path.Combine(_dir, "toolbox-index.json")));

    public McpServerTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static string SamplePath(string name) =>
        Path.Combine(AppContext.BaseDirectory, "Samples", name + ".cmideproj");

    private JsonObject Call(McpServer server, int id, string tool, JsonObject? arguments = null)
    {
        var request = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id,
            ["method"] = "tools/call",
            ["params"] = new JsonObject { ["name"] = tool, ["arguments"] = arguments ?? new JsonObject() },
        };
        return (JsonObject)JsonNode.Parse(server.Handle(request.ToJsonString())!)!;
    }

    private static string Text(JsonObject response) =>
        response["result"]!["content"]![0]!["text"]!.GetValue<string>();

    [Fact]
    public void InitializeEchoesTheProtocolVersionAndAdvertisesTools()
    {
        var reply = (JsonObject)JsonNode.Parse(NewServer().Handle(
            """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-03-26"}}""")!)!;

        Assert.Equal(1, reply["id"]!.GetValue<int>());
        Assert.Equal("2025-03-26", reply["result"]!["protocolVersion"]!.GetValue<string>());
        Assert.NotNull(reply["result"]!["capabilities"]!["tools"]);
        Assert.Equal("classicmacstudio", reply["result"]!["serverInfo"]!["name"]!.GetValue<string>());
    }

    [Fact]
    public void NotificationsGetNoReplyAndPingWorks()
    {
        var server = NewServer();

        Assert.Null(server.Handle("""{"jsonrpc":"2.0","method":"notifications/initialized"}"""));
        Assert.Contains("\"result\"", server.Handle("""{"jsonrpc":"2.0","id":"p","method":"ping"}"""));
    }

    [Fact]
    public void MalformedAndUnknownRequestsGetJsonRpcErrors()
    {
        var server = NewServer();

        Assert.Contains("-32700", server.Handle("{ nope")!);
        Assert.Contains("-32600", server.Handle("""{"jsonrpc":"2.0","id":1}""")!);
        Assert.Contains("-32601", server.Handle("""{"jsonrpc":"2.0","id":2,"method":"nope/nope"}""")!);
    }

    [Fact]
    public void EditToolsChangeTheProjectFileAndRejectBadEdits()
    {
        var path = Path.Combine(_dir, "Edit.cmideproj");
        File.Copy(SamplePath("Notepad"), path);
        var server = NewServer();
        var before = ClassicMacProjectSerializer.Load(path, ClassicMacWidgetCatalog.CreateRegistry());

        var added = Call(server, 1, "add_control", new JsonObject
        {
            ["path"] = path, ["widget"] = "button", ["x"] = 20, ["y"] = 20, ["text"] = "Hi", ["id"] = "hiButton",
        });
        Assert.Contains("Added control 'hiButton'", Text(added), StringComparison.Ordinal);
        var updated = Call(server, 2, "update_control", new JsonObject
        {
            ["path"] = path, ["id"] = "hiButton", ["text"] = "Hello", ["events"] = new JsonObject { ["OnClick"] = "OnHello" },
        });
        Assert.Null(updated["result"]!["isError"]);

        var after = ClassicMacProjectSerializer.Load(path, ClassicMacWidgetCatalog.CreateRegistry());
        Assert.Equal(before.Controls.Count + 1, after.Controls.Count);
        var control = after.Controls.Single(item => item.Id == "hiButton");
        Assert.Equal("Hello", control.Text);
        Assert.Equal("OnHello", control.Events["OnClick"]);

        var bad = Call(server, 3, "update_control", new JsonObject
        {
            ["path"] = path, ["id"] = "hiButton", ["x"] = 99999,
        });
        Assert.True(bad["result"]!["isError"]!.GetValue<bool>());
        Assert.Equal(after.Controls.Count, ClassicMacProjectSerializer.Load(
            path, ClassicMacWidgetCatalog.CreateRegistry()).Controls.Count);
        Assert.Equal(20, ClassicMacProjectSerializer.Load(
            path, ClassicMacWidgetCatalog.CreateRegistry()).Controls.Single(item => item.Id == "hiButton").X);
    }

    [Fact]
    public void GenerateSourcesWritesTheDesignerFiles()
    {
        var path = Path.Combine(_dir, "Gen.cmideproj");
        File.Copy(SamplePath("Notepad"), path);

        var reply = Call(NewServer(), 1, "generate_sources", new JsonObject { ["path"] = path });

        Assert.Null(reply["result"]!["isError"]);
        Assert.True(File.Exists(Path.Combine(_dir, "src", "designer_form.c")));
        Assert.True(File.Exists(Path.Combine(_dir, "src", "main.c")));
    }

    [Fact]
    public void ReadOnlyModeHidesEditToolsAndAnnotationsMarkMutations()
    {
        var readOnly = McpTools.Create(includeEditing: false);
        var full = McpTools.Create();

        Assert.DoesNotContain(readOnly, tool => tool.Mutates);
        Assert.Contains(full, tool => tool.Name == "add_control" && tool.Mutates);
        var reply = (JsonObject)JsonNode.Parse(NewServer().Handle(
            """{"jsonrpc":"2.0","id":1,"method":"tools/list"}""")!)!;
        var addControl = reply["result"]!["tools"]!.AsArray()
            .Single(tool => tool!["name"]!.GetValue<string>() == "add_control")!;
        Assert.False(addControl["annotations"]!["readOnlyHint"]!.GetValue<bool>());
    }

    [Fact]
    public void ToolsListHasSchemasForEveryTool()
    {
        var reply = (JsonObject)JsonNode.Parse(NewServer().Handle(
            """{"jsonrpc":"2.0","id":1,"method":"tools/list"}""")!)!;
        var tools = reply["result"]!["tools"]!.AsArray();

        Assert.True(tools.Count >= 8);
        Assert.All(tools, tool =>
        {
            Assert.False(string.IsNullOrWhiteSpace(tool!["name"]!.GetValue<string>()));
            Assert.False(string.IsNullOrWhiteSpace(tool["description"]!.GetValue<string>()));
            Assert.Equal("object", tool["inputSchema"]!["type"]!.GetValue<string>());
        });
        Assert.Contains(tools, tool => tool!["name"]!.GetValue<string>() == "read_project");
    }

    [Fact]
    public void CatalogToolsDescribeWidgetsComponentsAndProfiles()
    {
        var server = NewServer();

        Assert.Contains("\"id\": \"button\"", Text(Call(server, 1, "list_widgets")));
        var components = Text(Call(server, 2, "list_components"));
        Assert.Contains("\"timer\"", components);
        Assert.Contains("\"alert\"", components);
        Assert.Contains("mac-se-68k", Text(Call(server, 3, "list_target_profiles")));
    }

    [Fact]
    public void ReadProjectSummarizesARealSample()
    {
        var text = Text(Call(NewServer(), 1, "read_project",
            new JsonObject { ["path"] = SamplePath("Notepad") }));

        Assert.Contains("\"NotepadForm\"", text);
        Assert.Contains("NotepadSaveClick", text);
        Assert.Contains("\"SaveButton\"", text);
    }

    [Fact]
    public void ValidateProjectRunsTheRealGenerator()
    {
        var text = Text(Call(NewServer(), 1, "validate_project",
            new JsonObject { ["path"] = SamplePath("TextAdventure") }));

        Assert.Contains("\"valid\": true", text);
        Assert.Contains("designer_form_c", text);
    }

    [Fact]
    public void CheckCodeFindsAdviceInTheProjectsSource()
    {
        var project = Path.Combine(_dir, "P.cmideproj");
        File.Copy(SamplePath("Notepad"), project);
        Directory.CreateDirectory(Path.Combine(_dir, "src"));
        File.WriteAllText(Path.Combine(_dir, "src", "main.c"), "void f(void) { while (1) { x++; } }\n");

        var text = Text(Call(NewServer(), 1, "check_code", new JsonObject { ["path"] = project }));

        Assert.Contains("LOOP001", text);
    }

    [Fact]
    public void ToolErrorsAreReportedAsToolResultsNotCrashes()
    {
        var server = NewServer();

        var missing = Call(server, 1, "read_project", new JsonObject { ["path"] = Path.Combine(_dir, "no.cmideproj") });
        Assert.True(missing["result"]!["isError"]!.GetValue<bool>());
        Assert.Contains("File not found", Text(missing));

        var badExtension = Call(server, 2, "read_project", new JsonObject { ["path"] = Path.Combine(_dir, "x.txt") });
        Assert.Contains(".cmideproj", Text(badExtension));

        var noArgument = Call(server, 3, "read_project");
        Assert.Contains("'path' argument is required", Text(noArgument));

        Assert.Contains("-32602", server.Handle(
            """{"jsonrpc":"2.0","id":4,"method":"tools/call","params":{"name":"nope"}}""")!);
    }

    [Fact]
    public void ToolboxLookupExplainsHowToBuildTheIndexThenSearchesIt()
    {
        var server = NewServer();
        Assert.Contains("Ctrl+Space", Text(Call(server, 1, "toolbox_lookup", new JsonObject { ["query"] = "Param" })));

        ClassicMacIde.Core.ToolboxIndexParser.Save(
            Path.Combine(_dir, "toolbox-index.json"),
            ClassicMacIde.Core.ToolboxIndexParser.Parse(
                "pascal void ParamText(ConstStringPtr p0) M68K_INLINE(0xA98B);\npascal void GetDialogItem(DialogPtr dp) M68K_INLINE(0xA98D);\n"));
        var found = Text(Call(server, 2, "toolbox_lookup", new JsonObject { ["query"] = "paramt" }));

        Assert.Contains("ParamText", found);
        Assert.Contains("0xA98B", found);
        Assert.DoesNotContain("GetDialogItem", found);
        Assert.Contains("at least 2", Text(Call(server, 3, "toolbox_lookup", new JsonObject { ["query"] = "P" })));
    }

    [Fact]
    public void GuidelinesMentionTheClassicMacPitfalls()
    {
        var text = Text(Call(NewServer(), 1, "get_guidelines"));

        Assert.Contains("Pascal string", text);
        Assert.Contains("WaitNextEvent", text);
        Assert.Contains("designer_form", text);
    }

    [Fact]
    public async Task TheBuiltExecutableTalksJsonRpcOverStdio()
    {
        var dll = Path.Combine(AppContext.BaseDirectory, "ClassicMacStudio.Mcp.dll");
        Assert.True(File.Exists(dll), dll);
        var info = new ProcessStartInfo("dotnet")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        info.ArgumentList.Add(dll);
        using var process = Process.Start(info)!;

        await process.StandardInput.WriteLineAsync(
            """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05"}}""");
        await process.StandardInput.WriteLineAsync("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");
        await process.StandardInput.WriteLineAsync("""{"jsonrpc":"2.0","id":2,"method":"tools/list"}""");
        await process.StandardInput.WriteLineAsync(
            "{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/call\",\"params\":{\"name\":\"get_guidelines\"}}");
        process.StandardInput.Close();

        var lines = new List<string>();
        string? line;
        var read = Task.Run(async () =>
        {
            while ((line = await process.StandardOutput.ReadLineAsync()) is not null)
            {
                lines.Add(line);
            }
        });
        Assert.True(await Task.WhenAny(read, Task.Delay(30_000)) == read, "server did not finish");
        await process.WaitForExitAsync();

        // initialize, tools/list and tools/call reply; the notification does not.
        Assert.Equal(3, lines.Count);
        Assert.All(lines, l => Assert.Equal("2.0", JsonNode.Parse(l)!["jsonrpc"]!.GetValue<string>()));
        Assert.Contains("Pascal string", lines[2]);
        Assert.Equal(0, process.ExitCode);
    }
}
