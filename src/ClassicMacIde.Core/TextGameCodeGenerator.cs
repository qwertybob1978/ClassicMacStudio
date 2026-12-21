using System.Text;

namespace ClassicMacIde.Core;

/// <summary>
/// Turns a text-game flow graph (Start, Room, Choice, Ending nodes) into portable C that only needs
/// <c>stdio.h</c>, so the same file builds with cc65 (C64, Apple II), Z88DK (CP/M) and amiga-gcc.
/// </summary>
public static class TextGameCodeGenerator
{
    /// <summary>
    /// Generates <c>flow_game.c</c>: the node tables and <c>void flow_game_run(void)</c>, which plays the game
    /// (type n, s, e, w to move, y or n at a choice, q to quit). Call it from <c>main</c>.
    /// </summary>
    public static string Generate(NodeGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var problems = graph.Validate(TextGameFlowKinds.All);
        if (problems.Count > 0)
        {
            throw new InvalidOperationException(problems[0]);
        }

        var starts = graph.Nodes.Where(node => node.KindId == "start").ToArray();
        if (starts.Length != 1)
        {
            throw new InvalidOperationException("The flow needs exactly one Start node.");
        }

        var play = graph.Nodes.Where(node => node.KindId != "start").ToArray();
        var index = play.Select((node, position) => (node.Id, position)).ToDictionary(item => item.Id, item => item.position);
        var first = graph.Edges.FirstOrDefault(edge => edge.FromNode == starts[0].Id && edge.FromPort == "next");
        if (first is null || !index.ContainsKey(first.ToNode))
        {
            throw new InvalidOperationException("Connect the Start node to a room.");
        }

        int Target(GraphNode node, string port)
        {
            var edge = graph.Edges.FirstOrDefault(item => item.FromNode == node.Id && item.FromPort == port);
            return edge is not null && index.TryGetValue(edge.ToNode, out var target) ? target : -1;
        }

        var text = new StringBuilder();
        text.AppendLine("/* Generated from flow.graph.json by the text-game flow editor. Do not edit; change the flow instead. */");
        text.AppendLine("#include <stdio.h>");
        text.AppendLine();
        text.AppendLine("#define KIND_ROOM 0");
        text.AppendLine("#define KIND_CHOICE 1");
        text.AppendLine("#define KIND_ENDING 2");
        text.AppendLine();
        text.AppendLine("typedef struct { unsigned char kind; const char *text; signed char go[4]; } FlowNode;");
        text.AppendLine();
        text.AppendLine("/* go[]: north/yes, south/no, east, west; -1 = no exit. */");
        text.AppendLine("static const FlowNode flow_nodes[] = {");
        foreach (var node in play)
        {
            var kind = node.KindId switch { "room" => "KIND_ROOM", "choice" => "KIND_CHOICE", _ => "KIND_ENDING" };
            var property = node.KindId switch { "room" => "description", "choice" => "prompt", _ => "text" };
            node.Properties.TryGetValue(property, out var body);
            body = string.IsNullOrWhiteSpace(body) ? node.Title : body;
            int[] go = node.KindId switch
            {
                "room" => [Target(node, "north"), Target(node, "south"), Target(node, "east"), Target(node, "west")],
                "choice" => [Target(node, "yes"), Target(node, "no"), -1, -1],
                _ => [-1, -1, -1, -1],
            };
            text.AppendLine($"    {{ {kind}, {Quote(body)}, {{ {string.Join(", ", go)} }} }}, /* {Comment(node.Title)} */");
        }

        text.AppendLine("};");
        text.AppendLine();
        text.AppendLine("static char flow_read(void)");
        text.AppendLine("{");
        text.AppendLine("    int c, first = 0;");
        text.AppendLine("    printf(\"> \");");
        text.AppendLine("    while ((c = getchar()) != '\\n' && c != EOF) {");
        text.AppendLine("        if (first == 0 && c != ' ') first = c;");
        text.AppendLine("    }");
        text.AppendLine("    if (c == EOF && first == 0) return 'q';");
        text.AppendLine("    return (char)((first >= 'A' && first <= 'Z') ? first + 32 : first);");
        text.AppendLine("}");
        text.AppendLine();
        text.AppendLine("void flow_game_run(void)");
        text.AppendLine("{");
        text.AppendLine($"    int here = {index[first.ToNode]};");
        text.AppendLine("    for (;;) {");
        text.AppendLine("        const FlowNode *node = &flow_nodes[here];");
        text.AppendLine("        char command;");
        text.AppendLine("        int next = -1;");
        text.AppendLine("        printf(\"\\n%s\\n\", node->text);");
        text.AppendLine("        if (node->kind == KIND_ENDING) return;");
        text.AppendLine("        if (node->kind == KIND_ROOM) {");
        text.AppendLine("            printf(\"Exits:%s%s%s%s\\n\", node->go[0] >= 0 ? \" n\" : \"\", node->go[1] >= 0 ? \" s\" : \"\",");
        text.AppendLine("                   node->go[2] >= 0 ? \" e\" : \"\", node->go[3] >= 0 ? \" w\" : \"\");");
        text.AppendLine("        } else {");
        text.AppendLine("            printf(\"(y/n)\\n\");");
        text.AppendLine("        }");
        text.AppendLine("        command = flow_read();");
        text.AppendLine("        if (command == 'q') return;");
        text.AppendLine("        if (node->kind == KIND_ROOM) {");
        text.AppendLine("            next = command == 'n' ? node->go[0] : command == 's' ? node->go[1] : command == 'e' ? node->go[2] : command == 'w' ? node->go[3] : -1;");
        text.AppendLine("        } else {");
        text.AppendLine("            next = command == 'y' ? node->go[0] : command == 'n' ? node->go[1] : -1;");
        text.AppendLine("        }");
        text.AppendLine("        if (next >= 0) here = next; else printf(\"You cannot do that.\\n\");");
        text.AppendLine("    }");
        text.AppendLine("}");
        return text.ToString();
    }

    private static string Quote(string value)
    {
        var builder = new StringBuilder("\"");
        foreach (var character in value)
        {
            builder.Append(character switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\n' => "\\n",
                '\r' => string.Empty,
                _ when character < ' ' || character > '~' => "?",
                _ => character.ToString(),
            });
        }

        return builder.Append('"').ToString();
    }

    private static string Comment(string value) => value.Replace("*/", "* /", StringComparison.Ordinal).Replace('\n', ' ');
}
