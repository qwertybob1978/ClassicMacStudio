using System.Net.Http;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Ai;
using ClassicMacIde.Mcp;

namespace ClassicMacIde.App;

/// <summary>
/// The Assistant tab: chat with a model that can read and edit the open project through the
/// same tools the MCP server offers. Every change needs the user's approval, and the IDE
/// reloads the project file after an edit.
/// </summary>
public partial class MainWindow
{
    private const string AiKeyTarget = "ClassicStudio/ai-key";
    private const string LegacyAiKeyTarget = "ClassicMacStudio/ai-key"; // before the rename

    private static string? ReadAiKey() => CredentialStore.Read(AiKeyTarget) ?? CredentialStore.Read(LegacyAiKeyTarget);

    private static readonly HttpClient AiHttp = new() { Timeout = TimeSpan.FromMinutes(3) };
    private AiAgent? _aiAgent;
    private string? _aiAgentKey;
    private CancellationTokenSource? _aiCancel;

    private void AssistantPane_Click(object sender, RoutedEventArgs e)
    {
        SetBuildOutputVisible(true);
        BuildPane.SelectedItem = AssistantTab;
        AssistantInput.Focus();
    }

    private void AssistantSettings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new AssistantSettingsWindow(
            _settings.AiProvider, _settings.AiModel, _settings.AiBaseUrl,
            !string.IsNullOrEmpty(ReadAiKey()))
        {
            Owner = this,
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        _settings = _settings with { AiProvider = dialog.Provider, AiModel = dialog.Model, AiBaseUrl = dialog.BaseUrl };
        if (dialog.NewKey is { } key)
        {
            try
            {
                CredentialStore.Write(AiKeyTarget, key);
            }
            catch (System.ComponentModel.Win32Exception error)
            {
                StatusText.Text = "Could not store the API key: " + error.Message;
            }
        }

        PersistSettings();
        _aiAgent = null;
        StatusText.Text = "Assistant settings saved.";
    }

    private void AssistantClear_Click(object sender, RoutedEventArgs e)
    {
        _aiAgent?.Reset();
        AssistantTranscript.Clear();
    }

    private void AssistantStop_Click(object sender, RoutedEventArgs e) => _aiCancel?.Cancel();

    private void AssistantInput_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            AssistantSend_Click(sender, e);
        }
    }

    private async void AssistantSend_Click(object sender, RoutedEventArgs e)
    {
        var text = AssistantInput.Text.Trim();
        if (text.Length == 0 || _aiCancel is not null)
        {
            return;
        }

        if (_projectFilePath is null)
        {
            AppendAssistant("Open or create a project first; the assistant works on the open project.");
            return;
        }

        var provider = CreateAiProvider(out var problem);
        if (provider is null)
        {
            AppendAssistant(problem!);
            return;
        }

        if (_projectDirty && !SaveCurrentProject())
        {
            return;
        }

        var agentKey = $"{_settings.AiProvider}|{_settings.AiModel}|{_settings.AiBaseUrl}|{_projectFilePath}";
        if (_aiAgent is null || _aiAgentKey != agentKey)
        {
            _aiAgent = new AiAgent(provider, CreateAiTools(), BuildAssistantPrompt(_projectFilePath));
            _aiAgentKey = agentKey;
        }

        AssistantInput.Clear();
        AppendAssistant("You: " + text);
        _aiCancel = new CancellationTokenSource();
        AssistantSendButton.IsEnabled = false;
        AssistantStopButton.IsEnabled = true;
        try
        {
            var final = await _aiAgent.SendAsync(
                text, ApproveAiToolAsync, ReportAiEvent, _aiCancel.Token);
            AppendAssistant("Assistant: " + final);
        }
        catch (OperationCanceledException)
        {
            AppendAssistant("(Stopped.)");
        }
        catch (AiProviderException error)
        {
            AppendAssistant("Error: " + error.Message);
        }
        catch (HttpRequestException error)
        {
            AppendAssistant("Network error: " + error.Message);
        }
        finally
        {
            _aiCancel.Dispose();
            _aiCancel = null;
            AssistantSendButton.IsEnabled = true;
            AssistantStopButton.IsEnabled = false;
        }
    }

    private IAiProvider? CreateAiProvider(out string? problem)
    {
        problem = null;
        string? key;
        try
        {
            key = ReadAiKey();
        }
        catch (Exception error) when (error is System.Runtime.InteropServices.COMException or System.ComponentModel.Win32Exception)
        {
            key = null;
        }

        if (_settings.AiProvider == "openai")
        {
            if (string.IsNullOrWhiteSpace(_settings.AiModel))
            {
                problem = "Choose a model first (Assistant settings...); the OpenAI-compatible provider needs one.";
                return null;
            }

            return new OpenAiProvider(AiHttp, key, _settings.AiModel, _settings.AiBaseUrl);
        }

        if (string.IsNullOrWhiteSpace(key))
        {
            problem = "No API key yet. Use Settings... in this pane to store your Anthropic key.";
            return null;
        }

        return new AnthropicProvider(
            AiHttp, key, string.IsNullOrWhiteSpace(_settings.AiModel) ? AnthropicProvider.DefaultModel : _settings.AiModel);
    }

    private static IEnumerable<AiToolDefinition> CreateAiTools() =>
        McpTools.Create().Select(tool => new AiToolDefinition(
            tool.Name, tool.Description, tool.InputSchema, tool.Run, tool.Mutates));

    private static string BuildAssistantPrompt(string projectPath) =>
        "You are the assistant inside ClassicStudio, an IDE for classic Macintosh (68k) apps built with Retro68.\n" +
        $"The open project file is: {projectPath}\n" +
        "Use this exact path in every tool call. Read the project first, make changes with the edit tools (the user approves each one), " +
        "and keep answers short. The designer reloads the project after each edit.\n\n" + McpTools.Guidelines;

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

    private void ReportAiEvent(AiAgentEvent item) =>
        Dispatcher.BeginInvoke(() =>
        {
            switch (item.Kind)
            {
                case AiAgentEventKind.ToolRequested:
                    AppendAssistant("  > " + Shorten(item.Text));
                    break;
                case AiAgentEventKind.ToolDenied:
                    AppendAssistant("  x denied: " + item.Text);
                    break;
                case AiAgentEventKind.ToolResult:
                    AppendAssistant("  = " + Shorten(item.Text));
                    break;
            }
        });

    private static string Shorten(string text)
    {
        var line = text.ReplaceLineEndings(" ");
        return line.Length > 160 ? line[..160] + "..." : line;
    }

    private void AppendAssistant(string line)
    {
        AssistantTranscript.AppendText(line + Environment.NewLine + Environment.NewLine);
        AssistantTranscript.ScrollToEnd();
    }
}
