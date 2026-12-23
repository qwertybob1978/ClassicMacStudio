using System.Text.Json.Nodes;
using System.Windows;
using ClassicMacIde.Core.Ai;
using ClassicMacIde.Mcp;

namespace ClassicMacIde.App;

/// <summary>
/// The Assistant tab: chat with a model that can read and edit the open project through the same tools the MCP server offers.
/// The chat itself is the <see cref="AssistantPanel"/>; this part supplies the project, the settings and the approval dialog.
/// Every change needs the user's approval, and the IDE reloads the project file after an edit.
/// </summary>
public partial class MainWindow
{
    private AssistantPanel? _assistantPanel;

    internal AssistantPanel EnsureAssistantPanel()
    {
        if (_assistantPanel is not null)
        {
            return _assistantPanel;
        }

        _assistantPanel = new AssistantPanel(CreateAssistantHost());
        AssistantTab.Content = _assistantPanel;
        return _assistantPanel;
    }

    private AssistantHost CreateAssistantHost() =>
        new()
        {
            Owner = this,
            GetSettings = () => _settings,
            UpdateSettings = update =>
            {
                _settings = update(_settings);
                PersistSettings();
            },
            ProjectPath = () => _projectFilePath,
            PlatformName = () => _platform.DisplayName,
            SaveProject = () => !_projectDirty || SaveCurrentProject(),
            Tools = CreateAiTools,
            ToolGuidelines = () => _platform.Id == ClassicMacIde.Core.ClassicMacProject.DefaultPlatformId ? McpTools.Guidelines : null,
            Approve = ApproveAiToolAsync,
        };

    private void AssistantPane_Click(object sender, RoutedEventArgs e)
    {
        SetBuildOutputVisible(true);
        BuildPane.SelectedItem = AssistantTab;
        EnsureAssistantPanel().FocusInput();
    }

    private static IReadOnlyList<AiToolDefinition> CreateAiTools() =>
        [.. McpTools.Create().Select(tool => new AiToolDefinition(
            tool.Name, tool.Description, tool.InputSchema, tool.Run, tool.Mutates))];

    private async Task<bool> ApproveAiToolAsync(string tool, JsonObject arguments)
    {
        var shown = arguments.ToJsonString();
        if (shown.Length > 700)
        {
            shown = shown[..700] + "...";
        }

        return await Dispatcher.InvokeAsync(() =>
            MessageBox.Show(
                this,
                $"The assistant wants to run '{tool}':\n\n{shown}\n\nAllow this change to the project?",
                "Assistant request",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) == MessageBoxResult.Yes).Task.ConfigureAwait(false);
    }
}
