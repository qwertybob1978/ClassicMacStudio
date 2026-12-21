namespace ClassicMacIde.Core;

/// <summary>
/// Compares the telemetry a running Mac application reported (Build &amp; Test)
/// with the form the designer generated it from.
/// </summary>
public static class MacGuestTestVerifier
{
    /// <summary>Returns the commands a Build &amp; Test run sends: query, click every interactive control, quit.</summary>
    public static IReadOnlyList<MacTestCommand> CreateCommands(
        IEnumerable<DesignerControl> controls,
        DesignerWidgetRegistry widgetRegistry)
    {
        ArgumentNullException.ThrowIfNull(controls);
        ArgumentNullException.ThrowIfNull(widgetRegistry);
        var commands = new List<MacTestCommand> { new(MacTestCommandKind.QueryForm) };
        commands.AddRange(controls
            .Where(control => widgetRegistry.GetRequired(control.WidgetTypeId).IsInteractive)
            .Select(control => new MacTestCommand(MacTestCommandKind.ClickControl, control.Id)));
        commands.Add(new MacTestCommand(MacTestCommandKind.Quit));
        return commands;
    }

    /// <summary>Returns every mismatch between the guest telemetry and the designed form; empty means it passed.</summary>
    public static IReadOnlyList<string> Verify(
        MacTestTelemetry telemetry,
        string expectedFormTitle,
        IReadOnlyList<DesignerControl> controls,
        DesignerWidgetRegistry widgetRegistry,
        bool requireEveryClick = true)
    {
        ArgumentNullException.ThrowIfNull(telemetry);
        ArgumentNullException.ThrowIfNull(controls);
        ArgumentNullException.ThrowIfNull(widgetRegistry);
        var errors = new List<string>(telemetry.Errors);
        if (!string.Equals(telemetry.FormTitle, expectedFormTitle, StringComparison.Ordinal))
        {
            errors.Add(
                $"Form title mismatch: expected '{expectedFormTitle}', received '{telemetry.FormTitle}'.");
        }

        if (telemetry.Controls.Count != controls.Count)
        {
            errors.Add(
                $"Control count mismatch: expected {controls.Count}, received {telemetry.Controls.Count}.");
        }

        foreach (var model in controls)
        {
            var actual = telemetry.Controls.SingleOrDefault(control => control.Id == model.Id);
            if (actual is null ||
                actual.WidgetTypeId != model.WidgetTypeId ||
                actual.Text != model.Text ||
                actual.X != (int)Math.Round(model.X, MidpointRounding.AwayFromZero) ||
                actual.Y != (int)Math.Round(model.Y, MidpointRounding.AwayFromZero) ||
                actual.Width != (int)Math.Round(model.Width, MidpointRounding.AwayFromZero) ||
                actual.Height != (int)Math.Round(model.Height, MidpointRounding.AwayFromZero))
            {
                errors.Add($"Control metadata mismatch for '{model.Id}'.");
            }

            if (requireEveryClick &&
                widgetRegistry.GetRequired(model.WidgetTypeId).IsInteractive &&
                !telemetry.Events.Any(testEvent =>
                    testEvent.Action == "CLICK" &&
                    testEvent.ControlId == model.Id &&
                    testEvent.Outcome == "HANDLED"))
            {
                errors.Add($"Guest did not report a handled click for '{model.Id}'.");
            }
        }

        foreach (var failed in telemetry.Events.Where(testEvent => testEvent.Outcome != "HANDLED"))
        {
            errors.Add($"Guest reported {failed.Outcome} for {failed.Action} {failed.ControlId}.");
        }

        return errors;
    }
}
