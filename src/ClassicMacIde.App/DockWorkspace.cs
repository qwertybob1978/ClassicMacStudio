using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using AvalonDock;
using AvalonDock.Layout;
using AvalonDock.Layout.Serialization;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>
/// The docking shell of the main window (AvalonDock). Each editor stays a <see cref="TabItem"/> as far as the
/// editor code is concerned: the item carries the title, the visibility (the editor layout of the project) and the
/// content, and this class turns it into a document of the right panel group. Tool panes (Project, Components,
/// Inspector, Output) are registered by id. The class also saves, loads and resets the arrangement.
/// </summary>
internal sealed class DockWorkspace
{
    private sealed class Entry(string id, string title, UIElement content, bool isDocument, TabItem? tab)
    {
        public string Id { get; } = id;
        public string Title { get; } = title;
        public UIElement Content { get; } = content;
        public bool IsDocument { get; } = isDocument;
        public TabItem? Tab { get; } = tab;
        public LayoutContent? Model { get; set; }
    }

    /// <summary>Editor titles used by the existing editors as tab headers, mapped to the stable editor ids.</summary>
    private static readonly Dictionary<string, string> TabIds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Designer"] = EditorIds.Designer,
        ["Code"] = DockIds.Code,
        ["Flow"] = EditorIds.Flow,
        ["Sprites"] = EditorIds.Sprites,
        ["Tiles"] = EditorIds.Tiles,
        ["Palette"] = EditorIds.Palette,
        ["Data"] = EditorIds.Data,
        ["Animation"] = EditorIds.Animation,
        ["Entities"] = EditorIds.Entities,
        ["Sound"] = EditorIds.Sound,
        ["Map strategy"] = EditorIds.Hex,
        ["Rules"] = EditorIds.Rules,
        ["Scenes"] = EditorIds.Scene,
        ["Level"] = EditorIds.Level,
        ["Tech"] = EditorIds.Tech,
        ["Unit"] = EditorIds.Unit,
        ["Terrain"] = EditorIds.Terrain,
        ["Split screen"] = EditorIds.Split,
        ["Manual"] = EditorIds.Manual,
        ["Track"] = EditorIds.Track,
        ["Charset"] = EditorIds.Charset,
        ["Mesh"] = EditorIds.Mesh,
        ["Generator"] = EditorIds.Generator,
        ["Config"] = EditorIds.Config,
    };

    /// <summary>The editor id of a tab header (the title an editor registers with), or null for an unknown title.</summary>
    public static string? EditorIdOf(string? header) => header is not null && TabIds.TryGetValue(header, out var id) ? id : null;

    private static readonly string[] CanonicalOrder =
        EditorPanels.Groups.SelectMany(EditorPanels.Editors).ToArray();

    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly List<Entry> _pending = [];
    private DockingManager? _dock;
    private TabItem? _selected;
    private bool _busy;

    // Tool panes the user opened although the front editor does not use them (they stay until closed), and panes the
    // user closed although it does (they stay closed until the layout is reset).
    private readonly HashSet<string> _manual = new(StringComparer.Ordinal);
    private readonly HashSet<string> _dismissed = new(StringComparer.Ordinal);
    private string? _relevantFor;

    public DockWorkspace()
    {
        Items = new TabCollection(this);
    }

    /// <summary>The editors in registration order; adding one docks it.</summary>
    public TabCollection Items { get; }

    /// <summary>Raised when another editor becomes the selected one.</summary>
    public event EventHandler? SelectionChanged;

    /// <summary>Raised when the arrangement changed (a pane was shown or hidden, a document moved).</summary>
    public event EventHandler? ToolVisibilityChanged;

    public bool IsAttached => _dock is not null;

    public TabItem? SelectedItem
    {
        get => _selected ?? Items.FirstOrDefault(tab => tab.Visibility == Visibility.Visible);
        set
        {
            var entry = _entries.Values.FirstOrDefault(candidate => ReferenceEquals(candidate.Tab, value));
            if (value is null || entry is null)
            {
                return;
            }

            Sync(entry);
            if (entry.Model is { Parent: not null } model)
            {
                model.IsSelected = true;
            }

            Select(value);
        }
    }

    /// <summary>The id of the editor in front, or null when none is shown.</summary>
    public string? SelectedId =>
        SelectedItem is { } item ? _entries.Values.FirstOrDefault(entry => ReferenceEquals(entry.Tab, item))?.Id : null;

    public int SelectedIndex
    {
        get => SelectedItem is { } item ? Items.IndexOf(item) : -1;
        set
        {
            if (value >= 0 && value < Items.Count)
            {
                SelectedItem = Items[value];
            }
        }
    }

    private void Select(TabItem tab)
    {
        if (ReferenceEquals(_selected, tab))
        {
            return;
        }

        _selected = tab;
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Connects the docking manager and docks everything registered so far.</summary>
    public void Attach(DockingManager dock)
    {
        _dock = dock;
        _dock.ActiveContentChanged += (_, _) =>
        {
            if (!_busy && _dock.ActiveContent is LayoutDocument { ContentId: { } id } &&
                _entries.TryGetValue(id, out var entry) && entry.Tab is not null)
            {
                Select(entry.Tab);
            }
        };
        _dock.Layout = new LayoutRoot();
        foreach (var entry in _pending.ToArray())
        {
            Register(entry);
        }

        _pending.Clear();
    }

    internal void SetDirty(string id, bool dirty)
    {
        if (_entries.TryGetValue(id, out var entry) && entry.Model is { } model)
            model.Title = entry.Title + (dirty ? " *" : "");
    }

    public void RegisterTool(string id, string title, UIElement content) =>
        AddEntry(new Entry(id, title, content, false, null));

    internal void AddTab(TabItem tab)
    {
        var header = tab.Header as string ?? "";
        var id = TabIds.TryGetValue(header, out var known) ? known : header.ToLowerInvariant();
        var content = tab.Content as UIElement ?? new Border();
        tab.Content = null; // the dock owns the content from here on
        AddEntry(new Entry(id, header, content, true, tab));
        // Editors set the tab's visibility when the platform or project changes; follow it.
        DependencyPropertyDescriptor.FromProperty(UIElement.VisibilityProperty, typeof(TabItem))
            .AddValueChanged(tab, (_, _) =>
            {
                if (_entries.TryGetValue(id, out var entry))
                {
                    Sync(entry);
                }
            });
    }

    private void AddEntry(Entry entry)
    {
        if (_dock is null)
        {
            _pending.Add(entry);
            _entries[entry.Id] = entry;
            return;
        }

        Register(entry);
    }

    private void Register(Entry entry)
    {
        _entries[entry.Id] = entry;
        entry.Model = NewModel(entry);
        Sync(entry);
    }

    private LayoutContent NewModel(Entry entry)
    {
        if (entry.IsDocument)
        {
            return new LayoutDocument
            {
                ContentId = entry.Id,
                Title = entry.Title,
                Content = entry.Content,
                CanClose = false,
                CanFloat = true,
            };
        }

        var tool = new LayoutAnchorable
        {
            ContentId = entry.Id,
            Title = entry.Title,
            Content = entry.Content,
            CanClose = false,
            CanHide = true,
            CanFloat = true,
            CanAutoHide = true,
            CanDockAsTabbedDocument = true,
        };
        HookTool(tool);
        return tool;
    }

    private void HookTool(LayoutAnchorable tool) =>
        tool.IsVisibleChanged += (_, _) =>
        {
            if (!_busy)
            {
                if (tool.ContentId is { } id)
                {
                    NoteUserChoice(id, tool.IsVisible);
                }

                ToolVisibilityChanged?.Invoke(this, EventArgs.Empty);
            }
        };

    /// <summary>Whether the user opened this pane by hand although the front editor does not use it.</summary>
    public bool IsPinned(string id) => _manual.Contains(id);

    private void NoteUserChoice(string id, bool visible)
    {
        if (PanelPlacement.AlwaysVisible.Contains(id))
        {
            return;
        }

        if (visible)
        {
            _dismissed.Remove(id);
            if (!PanelPlacement.Relevant(_relevantFor, id))
            {
                _manual.Add(id);
            }
        }
        else
        {
            _manual.Remove(id);
            _dismissed.Add(id);
        }
    }

    /// <summary>
    /// Shows the tool panes the editor in front uses and hides the others. A pane the user opened by hand (Window menu)
    /// stays, a pane the user closed stays closed, a floating pane is left alone; hidden panes keep their place and size.
    /// </summary>
    public void ApplyRelevance(string? editorId, bool reset)
    {
        _relevantFor = editorId;
        if (reset)
        {
            _manual.Clear();
            _dismissed.Clear();
        }

        foreach (var entry in _entries.Values.Where(entry => !entry.IsDocument && !PanelPlacement.AlwaysVisible.Contains(entry.Id)))
        {
            var show = PanelPlacement.Relevant(editorId, entry.Id) ? !_dismissed.Contains(entry.Id) : _manual.Contains(entry.Id);
            if (!show && entry.Model is LayoutAnchorable { IsVisible: true, IsFloating: true })
            {
                continue;
            }

            SetToolVisible(entry.Id, show);
        }
    }

    // --- visibility ---------------------------------------------------------------------------------------------

    /// <summary>The editor tab registered under a stable editor id.</summary>
    public TabItem? TabById(string id) =>
        _entries.TryGetValue(id, out var entry) ? entry.Tab : null;

    /// <summary>Whether the document or tool pane is currently part of the arrangement.</summary>
    public bool IsShown(string id) => _entries.TryGetValue(id, out var entry) && entry.Model switch
    {
        LayoutAnchorable anchorable => anchorable.IsVisible,
        { } model => model.Parent is not null,
        _ => false,
    };

    /// <summary>Shows or hides a tool pane.</summary>
    public void SetToolVisible(string id, bool visible, bool byUser = false)
    {
        if (byUser)
        {
            NoteUserChoice(id, visible);
        }

        if (_dock is null || !_entries.TryGetValue(id, out var entry) || entry.Model is not LayoutAnchorable model)
        {
            return;
        }

        if (visible == model.IsVisible)
        {
            return;
        }

        _busy = true;
        try
        {
            if (!visible)
            {
                model.Hide();
            }
            else
            {
                if (model.Parent is null && model.Root is null)
                {
                    PlaceTool(model, DockSide.Left);
                }
                else
                {
                    model.Show();
                }

                if (model.Parent is null)
                {
                    PlaceTool(model, DockSide.Left);
                }
            }
        }
        finally
        {
            _busy = false;
        }

        ToolVisibilityChanged?.Invoke(this, EventArgs.Empty);
    }

    private readonly Dictionary<string, GridLength> _emphasised = new(StringComparer.Ordinal);

    /// <summary>
    /// Gives the document pane of an editor most of the width while it is the active one (the Music designer wants room for
    /// the pattern grid); switching it off puts the width back.
    /// </summary>
    public void SetDocumentEmphasis(string id, bool on)
    {
        if (!_entries.TryGetValue(id, out var entry) || entry.Model?.Parent is not LayoutDocumentPane pane)
        {
            return;
        }

        if (on && !_emphasised.ContainsKey(id) && pane.Parent is ILayoutGroup { ChildrenCount: > 1 })
        {
            _emphasised[id] = pane.DockWidth;
            pane.DockWidth = new GridLength(6, GridUnitType.Star);
        }
        else if (!on && _emphasised.Remove(id, out var original))
        {
            pane.DockWidth = original;
        }
    }

    /// <summary>Brings a tool pane's tab to the front (shows it first).</summary>
    public void ActivateTool(string id, bool byUser = true)
    {
        SetToolVisible(id, true, byUser);
        if (_entries.TryGetValue(id, out var entry) && entry.Model is { } model)
        {
            model.IsSelected = true;
        }
    }

    /// <summary>Makes a document present or absent according to its editor tab's visibility.</summary>
    public void SyncAll()
    {
        foreach (var entry in _entries.Values.Where(entry => entry.IsDocument).ToArray())
        {
            Sync(entry);
        }
    }

    private void Sync(Entry entry)
    {
        if (_dock is null || !entry.IsDocument || entry.Model is not { } model)
        {
            return;
        }

        var want = entry.Tab!.Visibility == Visibility.Visible;
        var has = model.Parent is not null;
        if (want == has)
        {
            return;
        }

        _busy = true;
        try
        {
            if (!want)
            {
                model.Parent.RemoveChild(model);
                if (ReferenceEquals(_selected, entry.Tab))
                {
                    _selected = null;
                }
            }
            else
            {
                InsertDocument(entry, model);
            }
        }
        finally
        {
            _busy = false;
        }
    }

    private static int OrderOf(string id) => Array.IndexOf(CanonicalOrder, id) is var index and >= 0 ? index : int.MaxValue;

    private void InsertDocument(Entry entry, LayoutContent model)
    {
        var key = EditorPanels.PaneOf(EditorPanels.GroupOf(entry.Id));
        var pane = _entries.Values
            .Where(other => other.IsDocument && other != entry && other.Model is { Parent: LayoutDocumentPane })
            .Where(other => EditorPanels.PaneOf(EditorPanels.GroupOf(other.Id)) == key)
            .Select(other => (LayoutDocumentPane)other.Model!.Parent)
            .FirstOrDefault();
        pane ??= NewDocumentPane(key);
        var index = 0;
        foreach (var child in pane.Children)
        {
            if (OrderOf(child.ContentId) < OrderOf(entry.Id))
            {
                index++;
            }
        }

        pane.Children.Insert(Math.Min(index, pane.ChildrenCount), model);
    }

    private LayoutDocumentPane NewDocumentPane(PanelGroup key)
    {
        var existing = _dock!.Layout.Descendents().OfType<LayoutDocumentPane>().ToList();
        var weight = key == PanelGroup.Source ? 2.0 : 1.0;
        var pane = new LayoutDocumentPane { DockWidth = new GridLength(weight, GridUnitType.Star) };
        if (existing.Count == 0)
        {
            EnsureDocumentArea().Children.Add(pane);
            return pane;
        }

        var anchor = existing[^1];
        var parent = anchor.Parent;
        if (parent is LayoutPanel { Orientation: Orientation.Horizontal } or LayoutDocumentPaneGroup { Orientation: Orientation.Horizontal })
        {
            var group = (ILayoutGroup)parent;
            group.InsertChildAt(group.IndexOfChild(anchor) + 1, pane);
        }
        else
        {
            var wrapper = new LayoutPanel { Orientation = Orientation.Horizontal, DockWidth = anchor.DockWidth, DockHeight = anchor.DockHeight };
            ((ILayoutGroup)parent).ReplaceChild(anchor, wrapper);
            wrapper.Children.Add(anchor);
            wrapper.Children.Add(pane);
        }

        return pane;
    }

    private LayoutPanel EnsureDocumentArea()
    {
        var root = _dock!.Layout;
        var panel = root.RootPanel ??= new LayoutPanel { Orientation = Orientation.Horizontal };
        return panel;
    }

    private void PlaceTool(LayoutAnchorable model, DockSide side)
    {
        var pane = _dock!.Layout.Descendents().OfType<LayoutAnchorablePane>().FirstOrDefault();
        if (pane is null)
        {
            pane = new LayoutAnchorablePane { DockWidth = new GridLength(230) };
            var panel = EnsureDocumentArea();
            panel.Children.Insert(0, pane);
        }

        pane.Children.Add(model);
    }

    // --- default arrangement ------------------------------------------------------------------------------------

    /// <summary>Rebuilds the whole arrangement from a plan; hidden editors stay out until they are shown.</summary>
    public void Reset(DockPlan plan)
    {
        if (_dock is null)
        {
            return;
        }

        _busy = true;
        try
        {
            ReleaseModels();
            var left = new LayoutAnchorablePane { DockWidth = new GridLength(plan.Tool(DockIds.Project).Size) };
            var right = new LayoutAnchorablePane { DockWidth = new GridLength(plan.Tool(DockIds.Inspector).Size) };
            var bottom = new LayoutAnchorablePane { DockHeight = new GridLength(plan.Tool(DockIds.Output).Size) };
            var docs = new LayoutPanel { Orientation = Orientation.Horizontal };
            foreach (var spec in plan.Documents)
            {
                var pane = new LayoutDocumentPane { DockWidth = new GridLength(spec.Weight, GridUnitType.Star) };
                foreach (var id in spec.Editors)
                {
                    if (_entries.TryGetValue(id, out var entry) && entry.Tab is { Visibility: Visibility.Visible })
                    {
                        entry.Model = NewModel(entry);
                        pane.Children.Add(entry.Model);
                    }
                }

                if (pane.ChildrenCount > 0)
                {
                    docs.Children.Add(pane);
                }
            }

            var hidden = new List<LayoutAnchorable>();
            foreach (var tool in plan.Tools)
            {
                if (!_entries.TryGetValue(tool.Id, out var entry))
                {
                    continue;
                }

                var model = (LayoutAnchorable)NewModel(entry);
                entry.Model = model;
                var target = tool.Side switch { DockSide.Left => left, DockSide.Right => right, _ => bottom };
                target.Children.Add(model);
                if (!tool.Visible)
                {
                    hidden.Add(model);
                }
            }

            foreach (var entry in _entries.Values.Where(entry => entry.IsDocument && entry.Model?.Parent is null))
            {
                entry.Model = NewModel(entry);
            }

            var center = new LayoutPanel { Orientation = Orientation.Vertical };
            center.Children.Add(docs);
            center.Children.Add(bottom);
            var rootPanel = new LayoutPanel { Orientation = Orientation.Horizontal };
            rootPanel.Children.Add(left);
            rootPanel.Children.Add(center);
            rootPanel.Children.Add(right);
            var root = new LayoutRoot { RootPanel = rootPanel };
            _dock.Layout = root;
            foreach (var model in hidden)
            {
                model.Hide();
            }
        }
        finally
        {
            _busy = false;
        }

        ToolVisibilityChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ReleaseModels()
    {
        foreach (var entry in _entries.Values)
        {
            if (entry.Model is { } model)
            {
                model.Content = null;
                entry.Model = null;
            }
        }
    }

    // --- save and load ------------------------------------------------------------------------------------------

    public string Serialize()
    {
        if (_dock is null)
        {
            return "";
        }

        using var writer = new StringWriter();
        new XmlLayoutSerializer(_dock).Serialize(writer);
        // Focus bookkeeping changes with every click and is not part of an arrangement.
        return System.Text.RegularExpressions.Regex.Replace(
            writer.ToString(), "\\s(IsLastFocusedDocument|LastActivationTimeStamp)=\"[^\"]*\"", "");
    }

    /// <summary>The arrangement without the generated pane ids, to compare two layouts structurally.</summary>
    public static string Fingerprint(string xml) =>
        System.Text.RegularExpressions.Regex.Replace(xml, "\\s(Id|PreviousContainerId)=\"[^\"]*\"", "");

    /// <summary>Applies a saved arrangement; false when the XML cannot be used (the arrangement is then unchanged).</summary>
    public bool Deserialize(string xml)
    {
        if (_dock is null)
        {
            return false;
        }

        _busy = true;
        var backup = Serialize();
        try
        {
            ReleaseModels();
            var serializer = new XmlLayoutSerializer(_dock);
            serializer.LayoutSerializationCallback += (_, args) =>
            {
                if (args.Model.ContentId is { } id && _entries.TryGetValue(id, out var entry))
                {
                    args.Content = entry.Content;
                }
                else
                {
                    args.Cancel = true;
                }
            };
            using var reader = new StringReader(xml);
            serializer.Deserialize(reader);
            Rebind();
            return true;
        }
        catch (Exception error) when (error is System.Xml.XmlException or InvalidOperationException or ArgumentException or InvalidCastException)
        {
            try
            {
                var restore = new XmlLayoutSerializer(_dock);
                restore.LayoutSerializationCallback += (_, args) =>
                {
                    if (args.Model.ContentId is { } id && _entries.TryGetValue(id, out var entry))
                    {
                        args.Content = entry.Content;
                    }
                    else
                    {
                        args.Cancel = true;
                    }
                };
                using var reader = new StringReader(backup);
                restore.Deserialize(reader);
                Rebind();
            }
            catch (Exception)
            {
            }

            return false;
        }
        finally
        {
            _busy = false;
            ToolVisibilityChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>After a load: finds the new model of every id and creates detached ones for the ids the file lacks.</summary>
    private void Rebind()
    {
        var root = _dock!.Layout;
        var found = root.Descendents().OfType<LayoutContent>()
            .Concat(root.Hidden)
            .Where(model => model.ContentId is not null)
            .GroupBy(model => model.ContentId!)
            .ToDictionary(group => group.Key, group => group.First());
        foreach (var entry in _entries.Values)
        {
            if (found.TryGetValue(entry.Id, out var model))
            {
                entry.Model = model;
                if (model is LayoutAnchorable loadedTool)
                {
                    HookTool(loadedTool);
                }

                if (entry.IsDocument && entry.Tab!.Visibility != Visibility.Visible)
                {
                    model.Parent.RemoveChild(model);
                }
            }
            else
            {
                entry.Model = NewModel(entry);
                if (!entry.IsDocument)
                {
                    PlaceTool((LayoutAnchorable)entry.Model, DockSide.Left);
                }
            }
        }

        SyncAll();
    }

    /// <summary>The tab items (editors) in registration order.</summary>
    public sealed class TabCollection : Collection<TabItem>
    {
        private readonly DockWorkspace _owner;

        internal TabCollection(DockWorkspace owner) => _owner = owner;

        protected override void InsertItem(int index, TabItem item)
        {
            base.InsertItem(index, item);
            _owner.AddTab(item);
        }
    }
}
