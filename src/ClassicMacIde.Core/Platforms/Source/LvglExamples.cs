namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// Small LVGL applications offered on every platform with an "LVGL form": the controls are a normal designer form
/// (so they can be edited), the logic is one C file from <c>platforms/lvgl/examples</c> that finds the widgets by
/// their order in the form. Every layout fits 320 x 170, the smallest window (Atari ST).
/// </summary>
public static class LvglExamples
{
    /// <summary>The source file of the logic (on DOS it is part of <c>user_events.c</c>).</summary>
    public const string SourceFile = "app.c";

    private sealed record Spec(string Type, string Id, int X, int Y, int Width, int Height, string Text = "", string? Click = null);

    private sealed record Example(string Id, string Name, string Description, string File, Spec[] Controls);

    private static readonly Example[] Examples =
    [
        new("lvgl-calculator", "Calculator", "A button matrix and a display: integer arithmetic.", "calculator.c",
        [
            new("static-text", "Display", 8, 6, 240, 20, "0"),
            new("lvgl-button-matrix", "Keys", 8, 30, 240, 138),
        ]),
        new("lvgl-stopwatch", "Stopwatch", "An LVGL timer with start/stop, laps and reset.", "stopwatch.c",
        [
            new("static-text", "Time", 16, 8, 200, 22, "00:00.0"),
            new("button", "StartButton", 16, 36, 88, 30, "Start", "OnStartClick"),
            new("button", "LapButton", 112, 36, 88, 30, "Lap", "OnLapClick"),
            new("button", "ResetButton", 208, 36, 88, 30, "Reset", "OnResetClick"),
            new("static-text", "Lap1", 16, 82, 240, 20),
            new("static-text", "Lap2", 16, 106, 240, 20),
            new("static-text", "Lap3", 16, 130, 240, 20),
        ]),
        new("lvgl-mixer", "Colour mixer", "Three sliders mix the colour of a swatch.", "mixer.c",
        [
            new("static-text", "RedText", 8, 14, 56, 18, "Red"),
            new("static-text", "GreenText", 8, 52, 56, 18, "Green"),
            new("static-text", "BlueText", 8, 90, 56, 18, "Blue"),
            new("lvgl-slider", "Red", 78, 18, 140, 10, "0"),
            new("lvgl-slider", "Green", 78, 56, 140, 10, "0"),
            new("lvgl-slider", "Blue", 78, 94, 140, 10, "0"),
            new("button", "Swatch", 240, 12, 64, 96),
            new("static-text", "Value", 8, 132, 300, 20),
        ]),
        new("lvgl-tasks", "Task list", "Check boxes, a progress bar and a Clear button.", "tasks.c",
        [
            new("checkbox", "Task1", 12, 8, 200, 22, "Write the code"),
            new("checkbox", "Task2", 12, 36, 200, 22, "Draw the screens"),
            new("checkbox", "Task3", 12, 64, 200, 22, "Test on the machine"),
            new("checkbox", "Task4", 12, 92, 200, 22, "Write the manual"),
            new("lvgl-bar", "Progress", 12, 128, 200, 12, "0"),
            new("static-text", "Count", 12, 148, 160, 18),
            new("button", "ClearButton", 224, 124, 80, 30, "Clear", "OnClearClick"),
        ]),
        new("lvgl-temperature", "Temperature converter", "A slider and presets shown in C, F and K.", "temperature.c",
        [
            new("static-text", "Title", 16, 6, 240, 18, "Temperature"),
            new("lvgl-slider", "Celsius", 20, 36, 270, 10, "0"),
            new("static-text", "CelsiusText", 16, 60, 240, 18),
            new("static-text", "FahrenheitText", 16, 82, 240, 18),
            new("static-text", "KelvinText", 16, 104, 240, 18),
            new("button", "FreezingButton", 16, 134, 88, 30, "Freezing", "OnFreezingClick"),
            new("button", "BodyButton", 112, 134, 88, 30, "Body", "OnBodyClick"),
            new("button", "BoilingButton", 208, 134, 88, 30, "Boiling", "OnBoilingClick"),
        ]),
    ];

    public static IReadOnlyList<string> Ids { get; } = Examples.Select(item => item.Id).ToArray();

    public static bool Handles(string templateId) => Examples.Any(item => item.Id == templateId);

    public static IEnumerable<RetroProjectTemplate> Templates() => Examples.Select(item =>
        new RetroProjectTemplate(item.Id, "LVGL example: " + item.Name, item.Description, RetroSoftwareType.Desktop));

    public static IReadOnlyList<DesignerControl> Controls(string templateId, DesignerWidgetRegistry registry) =>
        Get(templateId).Controls.Select(spec =>
        {
            var control = registry.CreateControl(spec.Id, spec.Type, spec.X, spec.Y, spec.Text)
                .WithGeometry(spec.X, spec.Y, spec.Width, spec.Height);
            return spec.Click is null ? control : control.WithEvent("OnClick", spec.Click);
        }).ToArray();

    /// <summary>The logic of an example, as the text of <see cref="SourceFile"/>.</summary>
    public static string Source(string templateId)
    {
        var name = "ClassicMacIde.LvglExamples." + Get(templateId).File;
        using var stream = typeof(LvglExamples).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"The resource '{name}' is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }

    private static Example Get(string templateId) => Examples.Single(item => item.Id == templateId);
}
