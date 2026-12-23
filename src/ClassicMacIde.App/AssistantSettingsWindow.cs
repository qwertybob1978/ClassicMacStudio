using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Ai;

namespace ClassicMacIde.App;

/// <summary>
/// Connection settings of the assistant: provider kind, model, endpoint and API key. Each provider remembers its own model and
/// endpoint. The key goes to the Windows Credential Manager (one entry per provider, per endpoint for the open protocols).
/// </summary>
public sealed class AssistantSettingsWindow : Window
{
    private readonly ComboBox _provider = new() { ItemsSource = AiProviderCatalog.All, DisplayMemberPath = nameof(AiProviderChoice.Label) };
    private readonly TextBox _model = new();
    private readonly TextBox _baseUrl = new();
    private readonly PasswordBox _key = new();
    private readonly CheckBox _forget = new() { Content = "Forget the stored key", Margin = new Thickness(0, 6, 0, 0) };
    private readonly TextBlock _hint = new() { TextWrapping = TextWrapping.Wrap, Opacity = 0.7, FontSize = 11 };
    private readonly TextBlock _keyStatus = new() { TextWrapping = TextWrapping.Wrap, Opacity = 0.7, FontSize = 11 };
    private readonly TextBlock _problem = new() { TextWrapping = TextWrapping.Wrap, Foreground = System.Windows.Media.Brushes.IndianRed, Margin = new Thickness(0, 8, 0, 0) };
    private readonly Dictionary<string, AiConnectionSetting> _connections;
    private readonly Func<string, string?, bool> _hasKey;
    private readonly ClassicMacIdeSettings _settings;
    private AiProviderChoice _current;

    public AssistantSettingsWindow(ClassicMacIdeSettings settings, Func<string, string?, bool> hasKey)
    {
        _settings = settings;
        _hasKey = hasKey;
        Title = "Assistant settings";
        Width = 500;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        SetResourceReference(BackgroundProperty, "Theme.Window");
        SetResourceReference(ForegroundProperty, "Theme.WindowText");

        _connections = new Dictionary<string, AiConnectionSetting>(settings.AiConnections, StringComparer.Ordinal);
        _current = AiProviderCatalog.Get(settings.AiProvider);
        // Settings written before providers were remembered separately kept one model and URL for the selected provider.
        if (!_connections.ContainsKey(_current.Id))
        {
            _connections[_current.Id] = new AiConnectionSetting(settings.AiModel, _current.Id == AiProviderCatalog.OpenAiCompatible ? settings.AiBaseUrl : string.Empty);
        }

        var ok = new Button { Content = "Save", IsDefault = true, Width = 80, Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += Save_Click;
        var cancel = new Button { Content = "Cancel", IsCancel = true, Width = 80 };
        var panel = new StackPanel { Margin = new Thickness(16) };
        void Add(string label, UIElement control, UIElement? hint = null)
        {
            panel.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 2) });
            panel.Children.Add(control);
            if (hint is not null)
            {
                panel.Children.Add(hint);
            }
        }

        Add("Connection", _provider, _hint);
        Add("Model", _model, new TextBlock { Text = "Leave empty for the default of the connection (required for OpenAI-compatible).", Opacity = 0.7, FontSize = 11, TextWrapping = TextWrapping.Wrap });
        Add("Base URL (OpenAI and compatible)", _baseUrl, new TextBlock
        {
            Text = "HTTPS, or HTTP to this machine or your own network (for example http://127.0.0.1:11434/v1 for Ollama).",
            Opacity = 0.7, FontSize = 11, TextWrapping = TextWrapping.Wrap,
        });
        Add("API key", _key, _keyStatus);
        panel.Children.Add(_forget);
        panel.Children.Add(_problem);
        panel.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 16, 0, 0),
            Children = { ok, cancel },
        });
        Content = panel;

        _provider.SelectedItem = _current;
        LoadFields();
        _provider.SelectionChanged += (_, _) =>
        {
            StoreFields();
            _current = (_provider.SelectedItem as AiProviderChoice) ?? _current;
            LoadFields();
        };
        _baseUrl.LostFocus += (_, _) => RefreshKeyStatus();
        Closed += (_, _) => _key.Clear();
    }

    /// <summary>The selected provider id.</summary>
    public string Provider => _current.Id;

    public string Model => _model.Text.Trim();

    public string BaseUrl => _baseUrl.Text.Trim();

    /// <summary>The per-provider models and endpoints after the dialog (the selected one included).</summary>
    public IReadOnlyDictionary<string, AiConnectionSetting> Connections => _connections;

    /// <summary>A new key, or null when the field was left empty.</summary>
    public string? NewKey => string.IsNullOrWhiteSpace(_key.Password) ? null : _key.Password.Trim();

    public bool ForgetKey => _forget.IsChecked == true;

    private void LoadFields()
    {
        _hint.Text = _current.Hint;
        var saved = _connections.TryGetValue(_current.Id, out var value) ? value : new AiConnectionSetting();
        _model.Text = saved.Model;
        var open = _current.Id != AiProviderCatalog.Anthropic;
        _baseUrl.IsEnabled = open;
        _baseUrl.Text = open ? (string.IsNullOrWhiteSpace(saved.BaseUrl) ? _current.DefaultBaseUrl : saved.BaseUrl) : string.Empty;
        _key.Clear();
        _forget.IsChecked = false;
        RefreshKeyStatus();
    }

    private void StoreFields() =>
        _connections[_current.Id] = new AiConnectionSetting(_model.Text.Trim(), _current.Id == AiProviderCatalog.Anthropic ? string.Empty : _baseUrl.Text.Trim());

    private void RefreshKeyStatus() =>
        _keyStatus.Text = _hasKey(_current.Id, _baseUrl.Text)
            ? "A key is stored in the Windows Credential Manager for this connection. Leave empty to keep it; type a new one to replace it."
            : _current.AlwaysNeedsKey
                ? "Stored in the Windows Credential Manager, never in the settings file."
                : "Stored in the Windows Credential Manager, never in the settings file. Servers on this machine may need none.";

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_current.Id != AiProviderCatalog.Anthropic &&
            !AiProviderCatalog.TryValidateEndpoint(AiProviderCatalog.EffectiveBaseUrl(_current.Id, _baseUrl.Text), out _, out var problem))
        {
            _problem.Text = problem;
            return;
        }

        if (_forget.IsChecked == true && NewKey is not null)
        {
            _problem.Text = "Choose whether to replace or forget the key, not both.";
            return;
        }

        StoreFields();
        DialogResult = true;
    }

    /// <summary>The settings with this dialog's choices applied. The selected provider's model and URL are also kept in the classic fields.</summary>
    public ClassicMacIdeSettings Apply(ClassicMacIdeSettings current) => current with
    {
        AiProvider = Provider,
        AiModel = Model,
        AiBaseUrl = _current.Id == AiProviderCatalog.Anthropic ? current.AiBaseUrl : BaseUrl,
        AiConnections = new Dictionary<string, AiConnectionSetting>(_connections, StringComparer.Ordinal),
    };
}
