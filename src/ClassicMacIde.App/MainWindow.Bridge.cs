using System.Text.Json.Nodes;
using System.Windows;
using ClassicMacIde.Core;

namespace ClassicMacIde.App;

/// <summary>
/// The IDE end of the named-pipe bridge (plan item A0): tools such as the MCP server read the live IDE state and ask
/// it to build and run. Reading is always allowed; Build &amp; Run asks the person first unless CMS_BRIDGE_AUTOAPPROVE=1.
/// </summary>
public partial class MainWindow
{
    private IdeBridgeServer? _bridge;
    private bool _bridgeBuilding;

    /// <summary>Starts the bridge (the normal start-up path only; the smoke test never opens a pipe).</summary>
    internal void StartBridge()
    {
        _bridge ??= new IdeBridgeServer((op, args) => Dispatcher.InvokeAsync(() => HandleBridgeAsync(op, args)).Task.Unwrap());
        _bridge.Start();
        Closed += (_, _) => _bridge.Dispose();
    }

    private async Task<JsonObject> HandleBridgeAsync(string op, JsonObject args)
    {
        switch (op)
        {
            case "status":
                return BridgeStatus();
            case "output":
            {
                var lines = Math.Clamp(args["lines"]?.GetValue<int>() ?? 80, 1, 2000);
                return new JsonObject { ["output"] = LastLines(BuildOutput.Text, lines) };
            }

            case "problems":
                return new JsonObject
                {
                    ["problems"] = new JsonArray((ProblemsList.ItemsSource as IEnumerable<ProblemRow> ?? [])
                        .Select(row => (JsonNode)new JsonObject
                        {
                            ["severity"] = row.SeverityText,
                            ["message"] = row.Message,
                            ["file"] = row.Diagnostic.File,
                            ["line"] = row.Diagnostic.Line,
                        }).ToArray()),
                };
            case "build_and_run":
            {
                if (_projectFilePath is null)
                {
                    throw new IdeBridgeException("No project is open in the IDE.");
                }

                if (_bridgeBuilding || !BuildRunButton.IsEnabled)
                {
                    throw new IdeBridgeException("Build & Run is not available right now (a build is running or the profile cannot build).");
                }

                if (Environment.GetEnvironmentVariable("CMS_BRIDGE_AUTOAPPROVE") != "1" &&
                    MessageBox.Show(this, "A connected tool asks the IDE to build and run this project. Allow it?",
                        "Build & Run request", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                {
                    throw new IdeBridgeException("The person declined the Build & Run request.");
                }

                _bridgeBuilding = true;
                try
                {
                    await BuildFormAsync(runTests: false);
                }
                finally
                {
                    _bridgeBuilding = false;
                }

                var result = BridgeStatus();
                result["output"] = LastLines(BuildOutput.Text, 40);
                return result;
            }

            default:
                throw new IdeBridgeException($"Unknown operation '{op}'. Use status, output, problems or build_and_run.");
        }
    }

    private JsonObject BridgeStatus() => new()
    {
        ["project"] = _projectFilePath,
        ["platform"] = _platform.Id,
        ["profile"] = (TargetProfileSelector.SelectedItem as MacTargetProfile)?.Id,
        ["status"] = StatusText.Text,
        ["building"] = _bridgeBuilding,
        ["canBuildAndRun"] = BuildRunButton.IsEnabled,
    };

    private static string LastLines(string text, int count)
    {
        var lines = text.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');
        return string.Join('\n', lines.Skip(Math.Max(0, lines.Length - count)));
    }
}
