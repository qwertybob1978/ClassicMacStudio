namespace ClassicMacIde.Core;

/// <summary>
/// Immutable copy of every undoable piece of designer state: controls,
/// nonvisual components, form properties, title, and form type name.
/// Controls and components are already immutable records, so a snapshot
/// shares them instead of deep-copying.
/// </summary>
public sealed record DesignerSnapshot
{
    public DesignerSnapshot(
        string formTitle,
        string formTypeName,
        MacFormProperties formProperties,
        IEnumerable<DesignerControl> controls,
        IEnumerable<DesignerNonVisualComponent> components,
        MacApplicationInfo? applicationInfo = null)
    {
        ArgumentNullException.ThrowIfNull(formTitle);
        ArgumentNullException.ThrowIfNull(formTypeName);
        ArgumentNullException.ThrowIfNull(formProperties);
        ArgumentNullException.ThrowIfNull(controls);
        ArgumentNullException.ThrowIfNull(components);
        FormTitle = formTitle;
        FormTypeName = formTypeName;
        FormProperties = formProperties;
        Controls = controls.ToArray();
        Components = components.ToArray();
        ApplicationInfo = applicationInfo;
    }

    /// <summary>Finder identity settings, or null for the defaults.</summary>
    public MacApplicationInfo? ApplicationInfo { get; }

    public string FormTitle { get; }

    public string FormTypeName { get; }

    public MacFormProperties FormProperties { get; }

    public IReadOnlyList<DesignerControl> Controls { get; }

    public IReadOnlyList<DesignerNonVisualComponent> Components { get; }

    /// <summary>Returns whether two snapshots describe the same design.</summary>
    public bool IsEquivalentTo(DesignerSnapshot other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return FormTitle == other.FormTitle &&
            FormTypeName == other.FormTypeName &&
            FormProperties == other.FormProperties &&
            ApplicationInfo == other.ApplicationInfo &&
            Controls.SequenceEqual(other.Controls, ControlComparer.Instance) &&
            Components.SequenceEqual(other.Components, ComponentComparer.Instance);
    }

    private sealed class ControlComparer : IEqualityComparer<DesignerControl>
    {
        public static readonly ControlComparer Instance = new();

        public bool Equals(DesignerControl? x, DesignerControl? y) =>
            ReferenceEquals(x, y) ||
            (x is not null && y is not null &&
                x.Id == y.Id &&
                x.WidgetTypeId == y.WidgetTypeId &&
                x.Text == y.Text &&
                x.X == y.X &&
                x.Y == y.Y &&
                x.Width == y.Width &&
                x.Height == y.Height &&
                DictionaryEquals(x.Properties, y.Properties) &&
                DictionaryEquals(x.Events, y.Events));

        public int GetHashCode(DesignerControl obj) => obj.Id.GetHashCode();
    }

    private sealed class ComponentComparer : IEqualityComparer<DesignerNonVisualComponent>
    {
        public static readonly ComponentComparer Instance = new();

        public bool Equals(DesignerNonVisualComponent? x, DesignerNonVisualComponent? y) =>
            ReferenceEquals(x, y) ||
            (x is not null && y is not null &&
                x.Id == y.Id &&
                x.ComponentTypeId == y.ComponentTypeId &&
                DictionaryEquals(x.Properties, y.Properties) &&
                DictionaryEquals(x.Events, y.Events));

        public int GetHashCode(DesignerNonVisualComponent obj) => obj.Id.GetHashCode();
    }

    private static bool DictionaryEquals(
        IReadOnlyDictionary<string, string> left,
        IReadOnlyDictionary<string, string> right) =>
        left.Count == right.Count &&
        left.All(pair => right.TryGetValue(pair.Key, out var value) &&
            string.Equals(value, pair.Value, StringComparison.Ordinal));
}

/// <summary>
/// Bounded undo/redo history over <see cref="DesignerSnapshot"/> values.
/// Call <see cref="Record"/> after each user edit with the resulting state.
/// Edits sharing a coalescing key and arriving within the window (a drag, or
/// typing in one field) replace the previous entry instead of stacking.
/// </summary>
public sealed class DesignerHistory
{
    private readonly List<DesignerSnapshot> _states = [];
    private readonly Func<DateTime> _clock;
    private readonly TimeSpan _coalesceWindow;
    private readonly int _capacity;
    private int _index = -1;
    private string? _lastKey;
    private DateTime _lastAt;

    public DesignerHistory(
        DesignerSnapshot initial,
        int capacity = 200,
        TimeSpan? coalesceWindow = null,
        Func<DateTime>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(initial);
        if (capacity < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        _capacity = capacity;
        _coalesceWindow = coalesceWindow ?? TimeSpan.FromMilliseconds(750);
        _clock = clock ?? (() => DateTime.UtcNow);
        _states.Add(initial);
        _index = 0;
    }

    public DesignerSnapshot Current => _states[_index];

    public bool CanUndo => _index > 0;

    public bool CanRedo => _index < _states.Count - 1;

    /// <summary>Records the state after an edit. Returns false if nothing changed.</summary>
    public bool Record(DesignerSnapshot state, string? coalesceKey = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.IsEquivalentTo(Current))
        {
            return false;
        }

        var now = _clock();
        var canCoalesce = coalesceKey is not null &&
            coalesceKey == _lastKey &&
            now - _lastAt <= _coalesceWindow &&
            _index > 0 &&
            _index == _states.Count - 1;

        if (canCoalesce)
        {
            _states[_index] = state;
        }
        else
        {
            if (_index < _states.Count - 1)
            {
                _states.RemoveRange(_index + 1, _states.Count - _index - 1);
            }

            _states.Add(state);
            _index++;
            if (_states.Count > _capacity)
            {
                _states.RemoveAt(0);
                _index--;
            }
        }

        _lastKey = coalesceKey;
        _lastAt = now;
        return true;
    }

    public DesignerSnapshot Undo()
    {
        if (!CanUndo)
        {
            throw new InvalidOperationException("Nothing to undo.");
        }

        _index--;
        _lastKey = null;
        return Current;
    }

    public DesignerSnapshot Redo()
    {
        if (!CanRedo)
        {
            throw new InvalidOperationException("Nothing to redo.");
        }

        _index++;
        _lastKey = null;
        return Current;
    }

    /// <summary>Starts a fresh history, for example after opening a project.</summary>
    public void Reset(DesignerSnapshot initial)
    {
        ArgumentNullException.ThrowIfNull(initial);
        _states.Clear();
        _states.Add(initial);
        _index = 0;
        _lastKey = null;
    }
}
