using System.Net.Http;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Ai;

namespace ClassicMacIde.App;

/// <summary>What the assistant pane needs from the main window. Everything is a callback so the pane stays a self-contained control.</summary>
internal sealed class AssistantHost
{
    public required Window Owner { get; init; }
    public required Func<ClassicMacIdeSettings> GetSettings { get; init; }
    public required Action<Func<ClassicMacIdeSettings, ClassicMacIdeSettings>> UpdateSettings { get; init; }
    public required Func<string?> ProjectPath { get; init; }
    public required Func<string?> PlatformName { get; init; }
    /// <summary>Saves unsaved project changes before the model reads the file; false when the user cancelled.</summary>
    public required Func<bool> SaveProject { get; init; }
    public required Func<IReadOnlyList<AiToolDefinition>> Tools { get; init; }
    public required Func<string?> ToolGuidelines { get; init; }
    public required Func<string, JsonObject, Task<bool>> Approve { get; init; }
}

/// <summary>
/// The Assistant tab: a chat with a model that can read and edit the open project through the same tools the MCP server
/// offers. Answers stream in as Markdown; every change needs the user's approval; personality levels and the optional pet
/// Codifractic are set here. Keys are only read from the credential store at the moment of a request.
/// </summary>
internal sealed class AssistantPanel : UserControl
{
    private const string LegacyAiKeyTarget = "ClassicMacStudio/ai-key"; // before the rename

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(5) };

    private readonly AssistantHost _host;
    private readonly ComboBox _provider = new() { ItemsSource = AiProviderCatalog.All, DisplayMemberPath = nameof(AiProviderChoice.Label), MinWidth = 150 };
    private readonly TextBlock _connection = new();
    private readonly AiPersonalityPicker _personalities = new();
    private readonly CheckBox _projectTools = new() { Content = "Enable project tools", Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly CheckBox _showPet = new() { Content = "Show Codifractic", VerticalAlignment = VerticalAlignment.Center, ToolTip = "Show the animated assistant pet Codifractic in the chat." };
    private readonly StackPanel _messages = new();
    private readonly ScrollViewer _transcript = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
    private readonly CodifracticOverlay _pet = new() { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 18, 10), Visibility = Visibility.Collapsed };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4) };
    private readonly TextBox _input = new() { MinHeight = 40, MaxHeight = 120, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(6) };
    private readonly Button _send = new() { Content = "Send", Padding = new Thickness(14, 4, 14, 4), IsDefault = false };
    private readonly Button _stop = new() { Content = "Stop", Padding = new Thickness(10, 4, 10, 4), IsEnabled = false, Margin = new Thickness(0, 0, 6, 0) };
    private readonly Button _newChat = new() { Content = "New chat", Padding = new Thickness(10, 4, 10, 4) };
    private readonly Button _settingsButton = new() { Content = "Settings...", Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(6, 0, 0, 0) };

    private AiAgent? _agent;
    private string? _agentKey;
    private CancellationTokenSource? _cancel;
    private ChatMarkdownView? _reply;
    private bool _ready;

    public AssistantPanel(AssistantHost host)
    {
        _host = host;
        var top = new StackPanel { Margin = new Thickness(0, 0, 0, 4) };
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };
        DockPanel.SetDock(_settingsButton, Dock.Right);
        row.Children.Add(_settingsButton);
        _provider.Margin = new Thickness(0, 0, 8, 0);
        _provider.MinWidth = 130;
        DockPanel.SetDock(_provider, Dock.Left);
        row.Children.Add(_provider);
        _personalities.Margin = new Thickness(0, 0, 8, 0);
        DockPanel.SetDock(_personalities, Dock.Left);
        row.Children.Add(_personalities);
        _connection.Margin = new Thickness(0);
        _connection.VerticalAlignment = VerticalAlignment.Center;
        _connection.TextTrimming = TextTrimming.CharacterEllipsis;
        _connection.TextWrapping = TextWrapping.NoWrap;
        _connection.SetResourceReference(TextBlock.ForegroundProperty, "Theme.MutedText");
        row.Children.Add(_connection);
        top.Children.Add(row);
        var options = new WrapPanel();
        options.Children.Add(_projectTools);
        options.Children.Add(_showPet);
        top.Children.Add(options);

        var bottom = new StackPanel();
        _status.SetResourceReference(TextBlock.ForegroundProperty, "Theme.MutedText");
        bottom.Children.Add(_status);
        bottom.Children.Add(_input);
        var buttons = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 6, 0, 0) };
        DockPanel.SetDock(_send, Dock.Right);
        DockPanel.SetDock(_stop, Dock.Right);
        DockPanel.SetDock(_newChat, Dock.Left);
        buttons.Children.Add(_send);
        buttons.Children.Add(_stop);
        buttons.Children.Add(_newChat);
        buttons.Children.Add(new TextBlock
        {
            Text = "Enter sends, Shift+Enter adds a line. Each change needs your approval.",
            Margin = new Thickness(12, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Brush)(Application.Current.TryFindResource("Theme.MutedText") ?? Brushes.Gray),
        });
        bottom.Children.Add(buttons);

        _transcript.Content = _messages;
        var center = new Grid();
        center.Children.Add(_transcript);
        center.Children.Add(_pet);

        var root = new DockPanel { Margin = new Thickness(8) };
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(top);
        root.Children.Add(bottom);
        root.Children.Add(center);
        Content = root;

        _provider.SelectionChanged += (_, _) =>
        {
            if (_ready && _provider.SelectedItem is AiProviderChoice choice)
            {
                _host.UpdateSettings(s => ApplyProviderChoice(s, choice));
                NewChat();
                RefreshConnection();
            }
        };
        _settingsButton.Click += (_, _) => OpenSettings();
        _personalities.SelectionChanged += (_, _) =>
        {
            if (_ready)
            {
                _host.UpdateSettings(s => s with { AiPersonalities = _personalities.SelectedIds });
                _pet.SetPersonalities(_personalities.SelectedIds);
                NewChat();
            }
        };
        _projectTools.Click += (_, _) =>
        {
            if (_ready)
            {
                _host.UpdateSettings(s => s with { AiProjectTools = _projectTools.IsChecked == true });
                NewChat();
            }
        };
        _showPet.Click += (_, _) =>
        {
            if (_ready)
            {
                _host.UpdateSettings(s => s with { AiShowPet = _showPet.IsChecked == true });
                RefreshPet();
            }
        };
        _newChat.Click += (_, _) => NewChat();
        _stop.Click += (_, _) => _cancel?.Cancel();
        _send.Click += async (_, _) => await SendAsync();
        _input.PreviewKeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None)
            {
                e.Handled = true;
                await SendAsync();
            }
        };
        LoadFromSettings();
    }

    /// <summary>Re-reads the settings (after they changed elsewhere, for example in settings.json via a reload).</summary>
    public void LoadFromSettings()
    {
        _ready = false;
        var settings = _host.GetSettings();
        _provider.SelectedItem = AiProviderCatalog.Get(settings.AiProvider);
        _personalities.SetSelected(settings.AiPersonalities);
        _projectTools.IsChecked = settings.AiProjectTools;
        _showPet.IsChecked = settings.AiShowPet;
        _ready = true;
        RefreshConnection();
        RefreshPet();
    }

    public void FocusInput() => _input.Focus();

    /// <summary>The pet overlay (for the smoke test).</summary>
    internal CodifracticOverlay Pet => _pet;

    internal string ConnectionText => _connection.Text;

    /// <summary>Fills the pane with a sample exchange and shows the pet (used for the documentation screenshot).</summary>
    internal void PrepareSample()
    {
        _showPet.IsChecked = true;
        RefreshPet();
        AddCard("You", PlainText("How do I keep the sprite animation within the C64 raster budget?"));
        var answer = new ChatMarkdownView();
        answer.Complete(
            "Keep the work per frame small and do it in the vertical blank:\n\n" +
            "- Update sprite registers **once per frame**, from the raster interrupt.\n" +
            "- Precompute frame tables in the **Sprites** editor instead of calculating positions at run time.\n" +
            "- Check the cycle count in the emulator before adding more sprites.\n\n" +
            "```c\nvoid irq(void) {\n    VIC.spr0_x = path_x[frame];\n}\n```");
        AddCard("Claude", answer);
        SetPetState("celebrate");
    }

    private static ClassicMacIdeSettings ApplyProviderChoice(ClassicMacIdeSettings settings, AiProviderChoice choice)
    {
        // Remember what the old provider used, then bring back what the new one used last time.
        var connections = new Dictionary<string, AiConnectionSetting>(settings.AiConnections, StringComparer.Ordinal)
        {
            [AiProviderCatalog.Normalize(settings.AiProvider)] = new AiConnectionSetting(settings.AiModel, settings.AiBaseUrl),
        };
        var saved = connections.TryGetValue(choice.Id, out var value) ? value : new AiConnectionSetting();
        return settings with { AiProvider = choice.Id, AiModel = saved.Model, AiBaseUrl = saved.BaseUrl, AiConnections = connections };
    }

    private void RefreshConnection()
    {
        var settings = _host.GetSettings();
        var choice = AiProviderCatalog.Get(settings.AiProvider);
        var model = string.IsNullOrWhiteSpace(settings.AiModel) ? choice.DefaultModel : settings.AiModel;
        _connection.Text = string.IsNullOrWhiteSpace(model) ? "Choose a model in Settings..." : model;
        if (choice.Id != AiProviderCatalog.Anthropic)
        {
            _connection.Text += "  " + AiProviderCatalog.EffectiveBaseUrl(choice.Id, settings.AiBaseUrl);
        _connection.ToolTip = _connection.Text;
        }
    }

    private void RefreshPet()
    {
        _pet.Visibility = _showPet.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        _pet.SetPersonalities(_personalities.SelectedIds);
    }

    private void SetPetState(string state)
    {
        _pet.SetActivity(state);
        _personalities.SetActivity(state);
    }

    internal static string? ReadKey(string providerId, string? baseUrl)
    {
        try
        {
            var key = CredentialStore.Read(AiProviderCatalog.CredentialTarget(providerId, baseUrl));
            if (key is null && providerId == AiProviderCatalog.Anthropic)
            {
                key = CredentialStore.Read(LegacyAiKeyTarget);
            }

            return key;
        }
        catch (Exception error) when (error is System.Runtime.InteropServices.COMException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    private void OpenSettings()
    {
        if (_cancel is not null)
        {
            return;
        }

        var dialog = new AssistantSettingsWindow(_host.GetSettings(), (provider, url) => !string.IsNullOrEmpty(ReadKey(provider, url)))
        {
            Owner = _host.Owner,
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var target = AiProviderCatalog.CredentialTarget(dialog.Provider, dialog.BaseUrl);
        try
        {
            if (dialog.ForgetKey)
            {
                CredentialStore.Delete(target);
            }
            else if (dialog.NewKey is { } key)
            {
                CredentialStore.Write(target, key);
            }
        }
        catch (System.ComponentModel.Win32Exception error)
        {
            _status.Text = "Could not update the API key: " + error.Message;
        }

        _host.UpdateSettings(dialog.Apply);
        _ready = false;
        _provider.SelectedItem = AiProviderCatalog.Get(dialog.Provider);
        _ready = true;
        NewChat();
        RefreshConnection();
        _status.Text = "Assistant settings saved.";
    }

    private void NewChat()
    {
        _agent?.Reset();
        _agent = null;
        _agentKey = null;
        if (_cancel is null)
        {
            _messages.Children.Clear();
            _status.Text = string.Empty;
            SetPetState("idle");
        }
    }

    /// <summary>Starts a new chat and clears the transcript (used by the toolbar and tests).</summary>
    public void Clear()
    {
        _cancel?.Cancel();
        NewChat();
    }

    private async Task SendAsync()
    {
        var text = _input.Text.Trim();
        if (text.Length == 0 || _cancel is not null)
        {
            return;
        }

        var settings = _host.GetSettings();
        var projectPath = _host.ProjectPath();
        var useTools = settings.AiProjectTools && projectPath is not null;
        var key = ReadKey(settings.AiProvider, settings.AiBaseUrl);
        var provider = AiProviderCatalog.Create(Http, settings.AiProvider, settings.AiModel, settings.AiBaseUrl, key, out var problem);
        if (provider is null)
        {
            _status.Text = problem ?? "The assistant is not configured.";
            return;
        }

        if (useTools && !_host.SaveProject())
        {
            return;
        }

        var agentKey = string.Join('|', settings.AiProvider, settings.AiModel, settings.AiBaseUrl, projectPath, useTools, string.Join(',', settings.AiPersonalities));
        if (_agent is null || _agentKey != agentKey)
        {
            var local = settings.AiProvider == AiProviderCatalog.OpenAiCompatible &&
                        AiProviderCatalog.TryValidateEndpoint(AiProviderCatalog.EffectiveBaseUrl(settings.AiProvider, settings.AiBaseUrl), out var endpoint, out _) &&
                        AiProviderCatalog.IsOwnNetwork(endpoint!);
            var prompt = AssistantPrompts.Build(new AssistantPromptOptions
            {
                ProjectPath = projectPath,
                PlatformName = _host.PlatformName(),
                ProjectTools = useTools,
                Personalities = settings.AiPersonalities,
                LocalModel = local,
                ToolGuidelines = _host.ToolGuidelines(),
            });
            _agent = new AiAgent(provider, useTools ? _host.Tools() : [], prompt);
            _agentKey = agentKey;
        }

        _input.Clear();
        AddCard("You", PlainText(text));
        _reply = null;
        _cancel = new CancellationTokenSource();
        _send.IsEnabled = false;
        _stop.IsEnabled = true;
        _status.Text = "Sending...";
        SetPetState("thinking");
        var failed = false;
        try
        {
            var final = await _agent.SendAsync(
                text, _host.Approve, ReportEvent, _cancel.Token, onTextDelta: Delta);
            _reply?.Complete();
            _status.Text = final.Length == 0 ? "The model returned no text." : string.Empty;
        }
        catch (OperationCanceledException)
        {
            _reply?.Complete();
            _status.Text = "Stopped.";
            _agent?.Reset();
            _agent = null;
        }
        catch (Exception error) when (error is AiProviderException or HttpRequestException or TaskCanceledException)
        {
            failed = true;
            _reply?.Complete();
            _status.Text = error is AiProviderException ? error.Message : "Network error: " + error.Message;
            _agent?.Reset();
            _agent = null;
            _input.Text = text;
        }
        finally
        {
            _cancel.Dispose();
            _cancel = null;
            _send.IsEnabled = true;
            _stop.IsEnabled = false;
            SetPetState(failed ? "error" : "celebrate");
        }
    }

    private void Delta(string text) =>
        Dispatcher.BeginInvoke(() =>
        {
            EnsureReply().Append(text);
            SetPetState("coding");
            _transcript.ScrollToEnd();
        });

    private ChatMarkdownView EnsureReply()
    {
        if (_reply is null)
        {
            _reply = new ChatMarkdownView();
            AddCard(AiProviderCatalog.Get(_host.GetSettings().AiProvider).Label, _reply);
        }

        return _reply;
    }

    private void ReportEvent(AiAgentEvent item) =>
        Dispatcher.BeginInvoke(() =>
        {
            switch (item.Kind)
            {
                case AiAgentEventKind.AssistantText:
                    EnsureReply().Complete(item.Text);
                    _reply = null; // the next text (after tools) starts a new card
                    break;
                case AiAgentEventKind.ToolRequested:
                    AddNote("> " + Shorten(item.Text));
                    SetPetState("reading");
                    _status.Text = "Using a project tool...";
                    break;
                case AiAgentEventKind.ToolDenied:
                    AddNote("x denied: " + item.Text);
                    SetPetState("error");
                    break;
                case AiAgentEventKind.ToolResult:
                    AddNote("= " + Shorten(item.Text));
                    SetPetState("thinking");
                    break;
            }
        });

    private void AddNote(string text)
    {
        var note = new TextBlock { Text = text, FontFamily = new FontFamily("Consolas"), FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6, 0, 0, 4) };
        note.SetResourceReference(TextBlock.ForegroundProperty, "Theme.MutedText");
        _messages.Children.Add(note);
        _transcript.ScrollToEnd();
    }

    private static string Shorten(string text)
    {
        var line = text.ReplaceLineEndings(" ");
        return line.Length > 160 ? line[..160] + "..." : line;
    }

    private static TextBox PlainText(string text) => new()
    {
        Text = text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, BorderThickness = new Thickness(0),
        Background = Brushes.Transparent, AcceptsReturn = true,
    };

    private void AddCard(string heading, UIElement content)
    {
        var body = new StackPanel();
        body.Children.Add(new TextBlock { Text = heading, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 3) });
        body.Children.Add(content);
        var border = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = new Thickness(7), Margin = new Thickness(0, 0, 0, 6), Child = body };
        border.SetResourceReference(Border.BorderBrushProperty, "Theme.SurfaceBorder");
        _messages.Children.Add(border);
        _transcript.ScrollToEnd();
    }
}
