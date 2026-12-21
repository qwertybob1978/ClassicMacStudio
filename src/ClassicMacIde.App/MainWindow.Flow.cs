using System.IO;
using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core;

namespace ClassicMacIde.App;

/// <summary>
/// The Flow tab hosts the node editor for the text-game flow graph. The graph
/// lives in <c>flow.graph.json</c> beside the project file and saves on every edit.
/// </summary>
public partial class MainWindow
{
    private bool _flowWired;
    private string? _flowLoadedFor;

    private string? FlowPath =>
        _projectFilePath is null
            ? null
            : Path.Combine(Path.GetDirectoryName(_projectFilePath)!, "flow.graph.json");

    private void WireFlowEditor()
    {
        if (_flowWired)
        {
            return;
        }

        _flowWired = true;
        FlowEditor.GraphChanged += (_, graph) => SaveFlow(graph);
        WorkspaceTabs.SelectionChanged += (_, e) =>
        {
            if (ReferenceEquals(e.OriginalSource, WorkspaceTabs) && ReferenceEquals(WorkspaceTabs.SelectedItem, FlowTab))
            {
                LoadFlow();
            }
        };
    }

    private void LoadFlow()
    {
        var path = FlowPath;
        if (path is null)
        {
            FlowStatusText.Text = "Open a project to edit its flow graph.";
            return;
        }

        if (string.Equals(_flowLoadedFor, path, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            FlowEditor.Graph = File.Exists(path) ? NodeGraph.FromJson(File.ReadAllText(path)) : NodeGraph.Empty;
            _flowLoadedFor = path;
            ShowFlowProblems(FlowEditor.Graph);
        }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException or IOException)
        {
            FlowStatusText.Text = "Could not load flow graph: " + error.Message;
        }
    }

    private void SaveFlow(NodeGraph graph)
    {
        var path = FlowPath;
        if (path is null)
        {
            FlowStatusText.Text = "Open a project to save the flow graph.";
            return;
        }

        try
        {
            File.WriteAllText(path, graph.ToJson());
            ShowFlowProblems(graph);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            FlowStatusText.Text = "Could not save flow graph: " + error.Message;
        }
    }

    private void ShowFlowProblems(NodeGraph graph)
    {
        var problems = graph.Validate(TextGameFlowKinds.All);
        var starts = graph.Nodes.Where(node => node.KindId == "start").Select(node => node.Id).ToArray();
        var unreachable = starts.Length == 0 ? [] : graph.FindUnreachable(starts);
        FlowStatusText.Text = problems.Count > 0
            ? problems[0]
            : unreachable.Count > 0
                ? $"{unreachable.Count} node(s) cannot be reached from Start."
                : $"{graph.Nodes.Count} node(s), {graph.Edges.Count} link(s).";
    }

    private void FlowAddNode_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string kind })
        {
            FlowEditor.AddNode(kind);
        }
    }

    private void FlowGenerate_Click(object sender, RoutedEventArgs e)
    {
        if (_projectFilePath is null)
        {
            FlowStatusText.Text = "Open a project first; the code is written into its src folder.";
            return;
        }

        try
        {
            var code = TextGameCodeGenerator.Generate(FlowEditor.Graph);
            var directory = Path.Combine(Path.GetDirectoryName(_projectFilePath)!, "src");
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "flow_game.c"), code);
            FlowStatusText.Text = "Wrote src/flow_game.c: call flow_game_run() from main().";
            RefreshProjectTree();
        }
        catch (Exception error) when (error is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            FlowStatusText.Text = "Cannot generate: " + error.Message;
        }
    }
}
