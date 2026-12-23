using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ClassicMacIde.Core.Ai;

namespace ClassicMacIde.App;

/// <summary>
/// The personality dropdown of the Assistant pane: one card per level with Codifractic in that level's rest pose. Several
/// levels can be selected at once; at least one always stays selected.
/// </summary>
internal sealed class AiPersonalityPicker : UserControl
{
    private readonly ToggleButton _button = new() { Padding = new Thickness(8, 3, 8, 3), MinWidth = 160 };
    private readonly Popup _popup = new() { Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true };
    private readonly UniformGrid _cards = new() { Columns = 3, Rows = 2 };
    private readonly HashSet<string> _selected = new(AiPersonalityCatalog.Defaults, StringComparer.Ordinal);
    private readonly Dictionary<string, (Border Card, TextBlock Check, CodifracticPet Pet)> _parts = new(StringComparer.Ordinal);

    public event EventHandler? SelectionChanged;

    public IReadOnlyList<string> SelectedIds => AiPersonalityCatalog.All.Where(p => _selected.Contains(p.Id)).Select(p => p.Id).ToArray();

    public AiPersonalityPicker()
    {
        System.Windows.Automation.AutomationProperties.SetName(_button, "Assistant personalities");
        var surface = new Border
        {
            Width = 600,
            Height = 220,
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(6),
            Child = _cards,
            Margin = new Thickness(0, 2, 0, 0),
        };
        surface.SetResourceReference(Border.BackgroundProperty, "Theme.Surface");
        surface.SetResourceReference(Border.BorderBrushProperty, "Theme.SurfaceBorder");
        _popup.Child = surface;
        _popup.PlacementTarget = _button;
        _button.Click += (_, _) => _popup.IsOpen = _button.IsChecked == true;
        _popup.Closed += (_, _) => _button.IsChecked = false;
        Content = new Grid { Children = { _button, _popup } };
        BuildCards();
        Refresh();
    }

    public void SetSelected(IEnumerable<string>? ids)
    {
        _selected.Clear();
        foreach (var personality in AiPersonalityCatalog.Resolve(ids))
        {
            _selected.Add(personality.Id);
        }

        Refresh();
    }

    public void SetActivity(string state)
    {
        foreach (var part in _parts.Values)
        {
            part.Pet.SetActivity(state);
        }
    }

    private void BuildCards()
    {
        foreach (var personality in AiPersonalityCatalog.All)
        {
            var pet = new CodifracticPet(personality.PetState) { Width = 58, Height = 64 };
            var check = new TextBlock { Text = "\u2713", FontSize = 14, Foreground = Brushes.DodgerBlue, HorizontalAlignment = HorizontalAlignment.Right };
            var title = new TextBlock { Text = personality.Name, FontSize = 12, FontWeight = FontWeights.SemiBold };
            var description = new TextBlock { Text = personality.Description, FontSize = 10, TextWrapping = TextWrapping.Wrap };
            title.SetResourceReference(TextBlock.ForegroundProperty, "Theme.WindowText");
            description.SetResourceReference(TextBlock.ForegroundProperty, "Theme.MutedText");
            var text = new StackPanel { Children = { check, title, description } };
            var layout = new Grid { Margin = new Thickness(3) };
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(text, 1);
            layout.Children.Add(pet);
            layout.Children.Add(text);
            var card = new Border
            {
                Child = layout,
                Margin = new Thickness(3),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Cursor = Cursors.Hand,
                Background = Brushes.Transparent,
                ToolTip = personality.Instruction,
            };
            var id = personality.Id;
            card.MouseLeftButtonUp += (_, _) => Toggle(id);
            _parts[id] = (card, check, pet);
            _cards.Children.Add(card);
        }
    }

    private void Toggle(string id)
    {
        if (!_selected.Remove(id))
        {
            _selected.Add(id);
        }

        if (_selected.Count == 0)
        {
            _selected.Add(AiPersonalityCatalog.Defaults[0]);
        }

        Refresh();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Refresh()
    {
        foreach (var (id, part) in _parts)
        {
            var on = _selected.Contains(id);
            part.Check.Visibility = on ? Visibility.Visible : Visibility.Hidden;
            if (on)
            {
                part.Card.BorderBrush = new SolidColorBrush(Color.FromRgb(0x33, 0x8F, 0xE6));
            }
            else
            {
                part.Card.SetResourceReference(Border.BorderBrushProperty, "Theme.SurfaceBorder");
            }
        }

        var names = AiPersonalityCatalog.Resolve(SelectedIds).Select(p => p.Name).ToArray();
        _button.Content = names.Length <= 2
            ? "Personality: " + string.Join(", ", names)
            : $"Personality: {names[0]} +{names.Length - 1}";
    }
}
