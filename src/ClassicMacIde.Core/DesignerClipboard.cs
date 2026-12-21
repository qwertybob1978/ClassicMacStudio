using System.Text.Json;
using System.Text.RegularExpressions;

namespace ClassicMacIde.Core;

/// <summary>
/// Copy/paste of designer controls as a small JSON payload, plus unique ID
/// allocation. Pure logic: the WPF layer only moves the string to and from
/// the system clipboard.
/// </summary>
public static partial class DesignerClipboard
{
    /// <summary>Custom clipboard data format name.</summary>
    public const string Format = "ClassicMacStudio.Controls";

    private const int PayloadVersion = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    public static string Serialize(IEnumerable<DesignerControl> controls)
    {
        ArgumentNullException.ThrowIfNull(controls);
        var items = controls
            .Select(control => new Item
            {
                Id = control.Id,
                WidgetTypeId = control.WidgetTypeId,
                Text = control.Text,
                X = control.X,
                Y = control.Y,
                Width = control.Width,
                Height = control.Height,
                Properties = control.Properties.ToDictionary(p => p.Key, p => p.Value),
                Events = control.Events.ToDictionary(p => p.Key, p => p.Value),
            })
            .ToList();
        if (items.Count == 0)
        {
            throw new ArgumentException("Nothing to copy.", nameof(controls));
        }

        return JsonSerializer.Serialize(
            new Payload { Format = Format, Version = PayloadVersion, Controls = items },
            Options);
    }

    /// <summary>Returns whether text looks like a designer clipboard payload.</summary>
    public static bool IsPayload(string? text) =>
        !string.IsNullOrEmpty(text) &&
        text.Contains(Format, StringComparison.Ordinal) &&
        TryRead(text, out _);

    /// <summary>
    /// Builds new controls from a payload: fresh IDs, shifted by
    /// <paramref name="offset"/>, kept inside the form. Event handler names
    /// are preserved, so pasted controls share their original handlers.
    /// </summary>
    public static IReadOnlyList<DesignerControl> Paste(
        string payload,
        IEnumerable<string> existingIds,
        double offset,
        double formWidth,
        double formHeight,
        DesignerWidgetRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(existingIds);
        ArgumentNullException.ThrowIfNull(registry);
        if (!TryRead(payload, out var data))
        {
            throw new InvalidDataException("The clipboard does not contain designer controls.");
        }

        var minX = data.Controls.Min(item => item.X);
        var minY = data.Controls.Min(item => item.Y);
        var maxX = data.Controls.Max(item => item.X + item.Width);
        var maxY = data.Controls.Max(item => item.Y + item.Height);
        if (maxX - minX > formWidth || maxY - minY > formHeight)
        {
            throw new InvalidDataException("The copied controls are larger than the form.");
        }

        // Shift the group, then pull it back inside the form if it overflows.
        var dx = offset;
        var dy = offset;
        if (maxX + dx > formWidth)
        {
            dx = formWidth - maxX;
        }

        if (maxY + dy > formHeight)
        {
            dy = formHeight - maxY;
        }

        dx = Math.Max(dx, -minX);
        dy = Math.Max(dy, -minY);

        var used = new HashSet<string>(existingIds, StringComparer.OrdinalIgnoreCase);
        var result = new List<DesignerControl>();
        foreach (var item in data.Controls)
        {
            var id = NextId(item.Id, used);
            used.Add(id);
            var control = new DesignerControl(
                id,
                item.WidgetTypeId,
                item.Text ?? string.Empty,
                item.X + dx,
                item.Y + dy,
                item.Width,
                item.Height,
                item.Properties,
                item.Events);
            registry.ValidateControl(control);
            result.Add(control);
        }

        return result;
    }

    /// <summary>
    /// Returns an ID based on <paramref name="baseId"/> that is not in
    /// <paramref name="used"/>: <c>button-1</c> becomes <c>button-2</c>,
    /// <c>SendButton</c> becomes <c>SendButton2</c>. Comparison ignores case
    /// because generated C macro names are upper-cased.
    /// </summary>
    public static string NextId(string baseId, ISet<string> used)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseId);
        ArgumentNullException.ThrowIfNull(used);
        var match = TrailingNumber().Match(baseId);
        var prefix = match.Success ? match.Groups[1].Value : baseId;
        var next = match.Success ? long.Parse(match.Groups[2].Value) + 1 : 2;
        string candidate;
        do
        {
            candidate = prefix + next;
            next++;
        }
        while (used.Contains(candidate) ||
            used.Contains(candidate.ToUpperInvariant()) ||
            used.Contains(candidate.ToLowerInvariant()));
        return candidate;
    }

    /// <summary>Convenience overload that builds a case-insensitive set.</summary>
    public static string NextId(string baseId, IEnumerable<string> used) =>
        NextId(baseId, new HashSet<string>(used, StringComparer.OrdinalIgnoreCase));

    private static bool TryRead(string text, out Payload payload)
    {
        payload = null!;
        try
        {
            var parsed = JsonSerializer.Deserialize<Payload>(text, Options);
            if (parsed is { Format: Format, Version: PayloadVersion, Controls.Count: > 0 } &&
                parsed.Controls.All(item =>
                    !string.IsNullOrWhiteSpace(item.Id) &&
                    !string.IsNullOrWhiteSpace(item.WidgetTypeId) &&
                    item.Text is not null &&
                    double.IsFinite(item.X) && double.IsFinite(item.Y) &&
                    item.Width > 0 && item.Height > 0))
            {
                payload = parsed;
                return true;
            }
        }
        catch (JsonException)
        {
        }

        return false;
    }

    [GeneratedRegex(@"^(.*?)(\d{1,15})$")]
    private static partial Regex TrailingNumber();

    private sealed class Payload
    {
        public string? Format { get; set; }

        public int Version { get; set; }

        public List<Item> Controls { get; set; } = [];
    }

    private sealed class Item
    {
        public string Id { get; set; } = "";

        public string WidgetTypeId { get; set; } = "";

        public string? Text { get; set; }

        public double X { get; set; }

        public double Y { get; set; }

        public double Width { get; set; }

        public double Height { get; set; }

        public Dictionary<string, string> Properties { get; set; } = [];

        public Dictionary<string, string> Events { get; set; } = [];
    }
}

/// <summary>How to change a selection's stacking position.</summary>
public enum ZOrderMove
{
    BringToFront,
    SendToBack,
    Forward,
    Backward,
}

/// <summary>
/// Stacking order of designer controls. The list order is the z-order (last
/// is on top) and also the generated item order.
/// </summary>
public static class DesignerZOrder
{
    public static IReadOnlyList<DesignerControl> Move(
        IReadOnlyList<DesignerControl> controls,
        IEnumerable<string> selectedIds,
        ZOrderMove move)
    {
        ArgumentNullException.ThrowIfNull(controls);
        var selected = new HashSet<string>(selectedIds, StringComparer.Ordinal);
        var list = controls.ToList();
        switch (move)
        {
            case ZOrderMove.BringToFront:
                return list.Where(c => !selected.Contains(c.Id))
                    .Concat(list.Where(c => selected.Contains(c.Id)))
                    .ToArray();
            case ZOrderMove.SendToBack:
                return list.Where(c => selected.Contains(c.Id))
                    .Concat(list.Where(c => !selected.Contains(c.Id)))
                    .ToArray();
            case ZOrderMove.Forward:
                for (var i = list.Count - 2; i >= 0; i--)
                {
                    if (selected.Contains(list[i].Id) && !selected.Contains(list[i + 1].Id))
                    {
                        (list[i], list[i + 1]) = (list[i + 1], list[i]);
                    }
                }

                return list;
            case ZOrderMove.Backward:
                for (var i = 1; i < list.Count; i++)
                {
                    if (selected.Contains(list[i].Id) && !selected.Contains(list[i - 1].Id))
                    {
                        (list[i], list[i - 1]) = (list[i - 1], list[i]);
                    }
                }

                return list;
            default:
                throw new ArgumentOutOfRangeException(nameof(move));
        }
    }
}
