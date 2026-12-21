using System.Windows;
using System.Windows.Controls;

namespace ClassicMacIde.App;

/// <summary>Provider, model, endpoint and API key for the assistant pane. The key goes to the Credential Manager.</summary>
public sealed class AssistantSettingsWindow : Window
{
    private readonly ComboBox _provider = new() { ItemsSource = new[] { "anthropic", "openai" } };
    private readonly TextBox _model = new();
    private readonly TextBox _baseUrl = new();
    private readonly PasswordBox _key = new();

    public AssistantSettingsWindow(string provider, string model, string baseUrl, bool hasKey)
    {
        Title = "Assistant settings";
        Width = 480;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        _provider.SelectedItem = provider;
        _model.Text = model;
        _baseUrl.Text = baseUrl;

        var ok = new Button { Content = "Save", IsDefault = true, Width = 80, Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) => DialogResult = true;
        var cancel = new Button { Content = "Cancel", IsCancel = true, Width = 80 };
        var panel = new StackPanel { Margin = new Thickness(16) };
        void Add(string label, UIElement control, string? hint = null)
        {
            panel.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 2) });
            panel.Children.Add(control);
            if (hint is not null)
            {
                panel.Children.Add(new TextBlock { Text = hint, Opacity = 0.7, TextWrapping = TextWrapping.Wrap, FontSize = 11 });
            }
        }

        Add("Provider", _provider, "anthropic = Claude. openai = OpenAI or any compatible service (Ollama, LM Studio, OpenRouter...).");
        Add("Model", _model, "Leave empty for the default (claude-sonnet-5-5 for anthropic; required for openai).");
        Add("Base URL (openai provider)", _baseUrl);
        Add("API key", _key, hasKey
            ? "A key is stored in the Windows Credential Manager. Leave empty to keep it; type a new one to replace it."
            : "Stored in the Windows Credential Manager, never in the settings file. Local servers may need none.");
        panel.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 16, 0, 0),
            Children = { ok, cancel },
        });
        Content = panel;
    }

    public string Provider => _provider.SelectedItem as string ?? "anthropic";

    public string Model => _model.Text.Trim();

    public string BaseUrl => _baseUrl.Text.Trim();

    /// <summary>A new key, or null when the field was left empty.</summary>
    public string? NewKey => string.IsNullOrWhiteSpace(_key.Password) ? null : _key.Password.Trim();
}
