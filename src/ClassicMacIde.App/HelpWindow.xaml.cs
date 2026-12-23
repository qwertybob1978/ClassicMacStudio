using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core.Help;

namespace ClassicMacIde.App;

/// <summary>
/// IDE help: a searchable contents tree built from the manuals' headings on the left and the rendered topic on the
/// right. Opened by Help > IDE Help and by F1 (on the topic of the active editor or pane).
/// </summary>
public partial class HelpWindow : Window
{
    private const string ResourcePrefix = "Help/";
    private static HelpIndex? _index;

    private readonly HelpMarkdownRenderer _renderer;
    private readonly Dictionary<string, TreeViewItem> _items = new(StringComparer.Ordinal);
    private readonly List<string> _history = [];
    private int _position = -1;
    private bool _selecting;
    private HelpHtmlView? _html;

    public HelpWindow(string? topicId = null)
    {
        InitializeComponent();
        _renderer = new HelpMarkdownRenderer(Index, Follow);
        BuildTree();
        ShowTopic(Index.Find(topicId ?? string.Empty)?.Id ?? "user-manual");
        Loaded += async (_, _) => await StartHtmlAsync();
        Closed += (_, _) => Browser.Dispose();
    }

    /// <summary>The HTML viewer (Markdig, Mermaid) once WebView2 is up; null while it starts or when the runtime is missing.</summary>
    internal HelpHtmlView? Html => _html is { IsReady: true } ? _html : null;

    private async Task StartHtmlAsync()
    {
        var view = new HelpHtmlView(Browser, href =>
        {
            var source = CurrentTopicId is { } id && Index.Find(id) is { } topic ? topic.SourceId : "user-manual";
            Follow(Index.ResolveLink(href, source));
        });
        if (await view.InitializeAsync())
        {
            _html = view;
            Display();
        }
    }

    /// <summary>The help of the running IDE, read from the embedded manuals.</summary>
    internal static HelpIndex Index => _index ??= LoadIndex();

    internal string? CurrentTopicId => _position >= 0 ? _history[_position] : null;

    /// <summary>Shows a topic (also while the window is already open).</summary>
    internal void ShowTopic(string topicId)
    {
        if (CurrentTopicId == topicId)
        {
            return;
        }

        if (Index.Find(topicId) is null)
        {
            return;
        }

        _history.RemoveRange(_position + 1, _history.Count - _position - 1);
        _history.Add(topicId);
        _position = _history.Count - 1;
        Display();
    }

    private static HelpIndex LoadIndex()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var names = assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            .ToDictionary(name => name[ResourcePrefix.Length..].Replace('\\', '/'), name => name, StringComparer.OrdinalIgnoreCase);
        var games = names.Keys.Where(path => path.StartsWith("docs/games/", StringComparison.OrdinalIgnoreCase));
        var sources = HelpLibrary.Load(games, path =>
        {
            if (!names.TryGetValue(path, out var resource))
            {
                return null;
            }

            using var stream = assembly.GetManifestResourceStream(resource)!;
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        });
        return HelpIndex.Build(sources);
    }

    private void BuildTree()
    {
        Contents.Items.Clear();
        _items.Clear();
        foreach (var group in Index.Sources.GroupBy(source => source.Group))
        {
            var groupItem = new TreeViewItem { Header = group.Key, FontWeight = FontWeights.SemiBold, IsExpanded = group.Key is "Manuals" };
            foreach (var source in group)
            {
                if (Index.Find(source.Id) is { } root)
                {
                    groupItem.Items.Add(CreateItem(root));
                }
            }

            Contents.Items.Add(groupItem);
        }
    }

    private TreeViewItem CreateItem(HelpTopic topic)
    {
        var item = new TreeViewItem { Header = topic.Title, Tag = topic.Id, FontWeight = FontWeights.Normal };
        _items[topic.Id] = item;
        foreach (var child in Index.ChildrenOf(topic.Id))
        {
            item.Items.Add(CreateItem(child));
        }

        return item;
    }

    private void Display()
    {
        var topic = Index.Find(_history[_position])!;
        if (Html is { } html && topic.Markdown.Length > 0)
        {
            html.Show(topic.Markdown, topic.SourceId);
            Browser.Visibility = Visibility.Visible;
            Viewer.Visibility = Visibility.Collapsed;
        }
        else
        {
            Viewer.Document = _renderer.Render(topic);
            Viewer.Visibility = Visibility.Visible;
            Browser.Visibility = Visibility.Collapsed;
        }

        Breadcrumb.Text = Index.Sources.First(source => source.Id == topic.SourceId).Title + "  >  " + topic.Title;
        BackButton.IsEnabled = _position > 0;
        ForwardButton.IsEnabled = _position < _history.Count - 1;
        Title = "ClassicStudio Help - " + topic.Title;
        SelectInTree(topic.Id);
    }

    private void SelectInTree(string topicId)
    {
        if (!_items.TryGetValue(topicId, out var item))
        {
            return;
        }

        _selecting = true;
        try
        {
            for (var parent = item.Parent as TreeViewItem; parent is not null; parent = parent.Parent as TreeViewItem)
            {
                parent.IsExpanded = true;
            }

            item.IsSelected = true;
            item.BringIntoView();
        }
        finally
        {
            _selecting = false;
        }
    }

    private void Follow(HelpLink link)
    {
        switch (link.Kind)
        {
            case HelpLinkKind.Topic when link.TopicId is not null:
                ShowTopic(link.TopicId);
                break;
            case HelpLinkKind.External:
                try
                {
                    Process.Start(new ProcessStartInfo(link.Target) { UseShellExecute = true });
                }
                catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    Breadcrumb.Text = "Could not open " + link.Target + ": " + error.Message;
                }

                break;
        }
    }

    private void Contents_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (!_selecting && e.NewValue is TreeViewItem { Tag: string id })
        {
            ShowTopic(id);
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var query = SearchBox.Text.Trim();
        if (query.Length == 0)
        {
            BuildTree();
            if (CurrentTopicId is { } id)
            {
                SelectInTree(id);
            }

            return;
        }

        Contents.Items.Clear();
        _items.Clear();
        foreach (var topic in Index.Search(query).Take(200))
        {
            var source = Index.Sources.First(s => s.Id == topic.SourceId).Title;
            var item = new TreeViewItem { Header = $"{topic.Title}   ({source})", Tag = topic.Id, FontWeight = FontWeights.Normal };
            _items[topic.Id] = item;
            Contents.Items.Add(item);
        }

        if (Contents.Items.Count == 0)
        {
            Contents.Items.Add(new TreeViewItem { Header = "No topic contains all of these words.", IsEnabled = false });
        }
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (_position > 0)
        {
            _position--;
            Display();
        }
    }

    private void Forward_Click(object sender, RoutedEventArgs e)
    {
        if (_position < _history.Count - 1)
        {
            _position++;
            Display();
        }
    }
}
