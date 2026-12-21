using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClassicMacIde.Core;
using ICSharpCode.AvalonEdit.Highlighting;

namespace ClassicMacIde.App;

/// <summary>IDE theme selection and editor colors (Phase A: theme support).</summary>
public partial class MainWindow
{
    private IReadOnlyList<IdeTheme> _themes = IdeThemeCatalog.BuiltIn;
    private readonly Dictionary<HighlightingColor, Color?> _originalHighlightColors = [];

    private void InitializeThemes()
    {
        var problems = new List<string>();
        _themes = IdeThemeCatalog.LoadAll(IdeThemeCatalog.DefaultFolder(), problems);
        ThemeManager.ThemeChanged += (_, _) => ApplyEditorTheme();

        ThemeMenuItem.Items.Clear();
        foreach (var theme in _themes)
        {
            var item = new MenuItem
            {
                Header = theme.Name,
                Tag = theme,
                IsCheckable = true,
            };
            item.Click += ThemeItem_Click;
            ThemeMenuItem.Items.Add(item);
        }

        SelectTheme(IdeThemeCatalog.Find(_themes, _settings.Theme));
        if (problems.Count > 0)
        {
            StatusText.Text = "Theme file skipped: " + problems[0];
        }
    }

    private void ThemeItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: IdeTheme theme })
        {
            SelectTheme(theme);
            PersistSettings();
        }
    }

    private void SelectTheme(IdeTheme theme)
    {
        ThemeManager.Apply(theme);
        _settings = _settings with { Theme = theme.Id };
        foreach (var item in ThemeMenuItem.Items.OfType<MenuItem>())
        {
            item.IsChecked = ReferenceEquals(item.Tag, theme);
        }
    }

    private void ApplyEditorTheme()
    {
        var theme = ThemeManager.Current;
        CodeEditor.Background = (Brush)Application.Current.Resources["Theme.EditorBackground"];
        CodeEditor.Foreground = (Brush)Application.Current.Resources["Theme.EditorText"];
        CodeEditor.LineNumbersForeground = (Brush)Application.Current.Resources["Theme.EditorLineNumbers"];
        AdjustHighlighting(CodeEditor.SyntaxHighlighting, theme.IsDark);
        CodeEditor.TextArea.TextView.Redraw();
    }

    /// <summary>
    /// The stock syntax colors are chosen for white backgrounds. On a dark
    /// theme each foreground is brightened; switching back restores the
    /// originals, so the shared definitions are never changed permanently.
    /// </summary>
    private void AdjustHighlighting(IHighlightingDefinition? definition, bool dark)
    {
        if (definition is null)
        {
            return;
        }

        foreach (var color in definition.NamedHighlightingColors)
        {
            if (!_originalHighlightColors.TryGetValue(color, out var original))
            {
                original = (color.Foreground as SimpleHighlightingBrush)?.GetBrush(null) is SolidColorBrush solid
                    ? solid.Color
                    : null;
                _originalHighlightColors[color] = original;
            }

            if (original is not Color source)
            {
                continue;
            }

            color.Foreground = new SimpleHighlightingBrush(dark ? Lighten(source) : source);
        }
    }

    internal static Color Lighten(Color color)
    {
        // Blend toward white, keeping the hue, so dark blues and greens stay
        // readable on a dark background.
        static byte Mix(byte channel) => (byte)(channel + (255 - channel) * 0.55);
        return Color.FromRgb(Mix(color.R), Mix(color.G), Mix(color.B));
    }
}
