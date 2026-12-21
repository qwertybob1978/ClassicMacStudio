using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClassicMacIde.Core;

/// <summary>One step of a guest test scenario; exactly one member is set.</summary>
public sealed record MacScenarioStep
{
    /// <summary>Clicks a control as the user would (runs its handler).</summary>
    [JsonPropertyName("click")]
    public string? Click { get; init; }

    /// <summary>Lets the guest run its event loop (timers) for this many ticks (1/60 s).</summary>
    [JsonPropertyName("wait")]
    public int? Wait { get; init; }

    /// <summary>Chooses a menu item: <c>[menuResourceId, itemNumber]</c>.</summary>
    [JsonPropertyName("menu")]
    public int[]? Menu { get; init; }

    /// <summary>Reads a control's text and compares it with the expected value.</summary>
    [JsonPropertyName("expectText")]
    public MacScenarioTextExpectation? ExpectText { get; init; }
}

/// <summary>An expected control text.</summary>
public sealed record MacScenarioTextExpectation(
    [property: JsonPropertyName("control")] string Control,
    [property: JsonPropertyName("equals")] string Value);

/// <summary>A named, ordered list of steps run against the built application in an emulator.</summary>
public sealed record MacGuestScenario(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("steps")] IReadOnlyList<MacScenarioStep> Steps)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Reads a scenario from JSON.</summary>
    public static MacGuestScenario Parse(string json)
    {
        var scenario = JsonSerializer.Deserialize<MacGuestScenario>(json, Options) ??
            throw new FormatException("The scenario file is empty.");
        scenario.Validate();
        return scenario;
    }

    /// <summary>Writes the scenario as JSON.</summary>
    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <summary>
    /// Creates the default scenario for a form: one click per interactive control.
    /// It needs no expectations and is a quick check that every handler runs.
    /// </summary>
    public static MacGuestScenario CreateDefault(
        string name,
        IEnumerable<DesignerControl> controls,
        DesignerWidgetRegistry widgetRegistry)
    {
        ArgumentNullException.ThrowIfNull(controls);
        ArgumentNullException.ThrowIfNull(widgetRegistry);
        return new MacGuestScenario(
            name,
            controls
                .Where(control => widgetRegistry.GetRequired(control.WidgetTypeId).IsInteractive)
                .Select(control => new MacScenarioStep { Click = control.Id })
                .ToArray());
    }

    /// <summary>Checks the steps and throws <see cref="FormatException"/> for an invalid scenario.</summary>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            throw new FormatException("A scenario needs a name.");
        }

        if (Steps is null || Steps.Count == 0 || Steps.Count > 100)
        {
            throw new FormatException("A scenario needs 1 to 100 steps.");
        }

        for (var index = 0; index < Steps.Count; index++)
        {
            var step = Steps[index];
            var set = (step.Click is not null ? 1 : 0) + (step.Wait is not null ? 1 : 0) +
                (step.Menu is not null ? 1 : 0) + (step.ExpectText is not null ? 1 : 0);
            if (set != 1)
            {
                throw new FormatException($"Step {index + 1} must contain exactly one of click, wait, menu or expectText.");
            }

            if (step.Click is not null && !MacTestBridgeProtocol.IsValidControlId(step.Click))
            {
                throw new FormatException($"Step {index + 1}: '{step.Click}' is not a valid control ID.");
            }

            if (step.Wait is not null and (< 1 or > 3600))
            {
                throw new FormatException($"Step {index + 1}: wait must be 1 to 3600 ticks.");
            }

            if (step.Menu is not null && (step.Menu.Length != 2 || step.Menu[0] < 1 || step.Menu[1] < 1))
            {
                throw new FormatException($"Step {index + 1}: menu must be [menuId, itemNumber].");
            }

            if (step.ExpectText is not null &&
                (!MacTestBridgeProtocol.IsValidControlId(step.ExpectText.Control) || step.ExpectText.Value is null))
            {
                throw new FormatException($"Step {index + 1}: expectText needs a control ID and an expected value.");
            }
        }
    }

    /// <summary>Converts the scenario to bridge commands plus the texts it expects, in order.</summary>
    public (IReadOnlyList<MacTestCommand> Commands, IReadOnlyList<string> ExpectedTexts) ToCommands()
    {
        Validate();
        var commands = new List<MacTestCommand> { new(MacTestCommandKind.QueryForm) };
        var expected = new List<string>();
        foreach (var step in Steps)
        {
            if (step.Click is not null)
            {
                commands.Add(new MacTestCommand(MacTestCommandKind.ClickControl, step.Click));
            }
            else if (step.Wait is { } ticks)
            {
                commands.Add(new MacTestCommand(MacTestCommandKind.Wait, Ticks: ticks));
            }
            else if (step.Menu is { } menu)
            {
                commands.Add(new MacTestCommand(MacTestCommandKind.Menu, Ticks: menu[0], MenuItem: menu[1]));
            }
            else if (step.ExpectText is { } expectation)
            {
                commands.Add(new MacTestCommand(MacTestCommandKind.GetText, expectation.Control));
                expected.Add(expectation.Value);
            }
        }

        commands.Add(new MacTestCommand(MacTestCommandKind.Quit));
        return (commands, expected);
    }
}
