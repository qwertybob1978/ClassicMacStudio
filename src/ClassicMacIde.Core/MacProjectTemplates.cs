namespace ClassicMacIde.Core;

/// <summary>A new project: its model plus the editable C files to create next to it.</summary>
public sealed record MacTemplateOutput(
    ClassicMacProject Project,
    IReadOnlyDictionary<string, string> SourceFiles);

/// <summary>A starting point offered by the New Project wizard.</summary>
public sealed record MacProjectTemplate(
    string Id,
    string DisplayName,
    string Description,
    Func<string, MacTargetProfile, MacTemplateOutput> Create);

/// <summary>Built-in project templates for the New Project wizard.</summary>
public static class MacProjectTemplates
{
    private static readonly DesignerWidgetRegistry Widgets = ClassicMacWidgetCatalog.CreateRegistry();
    private static readonly DesignerNonVisualComponentRegistry Components =
        ClassicMacNonVisualComponentCatalog.CreateRegistry();

    public static IReadOnlyList<MacProjectTemplate> All { get; } =
    [
        new(
            "blank",
            "Blank window",
            "An empty window with the standard main.c and user_events.c. Add widgets in the designer.",
            Blank),
        new(
            "counter",
            "Click counter",
            "A label and a button. Each click updates the label through a bound OnClick handler. " +
            "Shows the generated text accessors.",
            Counter),
        new(
            "alert",
            "Alert demo",
            "A button that shows a Note alert (an Alert component) and reacts to the answer. " +
            "Shows how alerts are generated and called.",
            AlertDemo),
    ];

    /// <summary>Finds a template by ID.</summary>
    public static MacProjectTemplate Get(string id) =>
        All.FirstOrDefault(template => template.Id == id) ??
        throw new ArgumentException($"Unknown template '{id}'.", nameof(id));

    private static MacTemplateOutput Blank(string name, MacTargetProfile profile) =>
        new(
            new ClassicMacProject(name, profile.Id, "Untitled Window", []),
            new Dictionary<string, string>());

    private static MacTemplateOutput Counter(string name, MacTargetProfile profile)
    {
        var label = Widgets.CreateControl("CounterLabel", "static-text", 24, 24).WithText("Clicked 0 times");
        label = label.WithGeometry(label.X, label.Y, 220, 20);
        var button = Widgets.CreateControl("CounterButton", "button", 24, 64)
            .WithText("Click me")
            .WithEvent("OnClick", "CounterButtonClick");
        var project = new ClassicMacProject(
            name, profile.Id, "Click Counter", [label, button], "MainForm");
        return new(
            project,
            new Dictionary<string, string>
            {
                ["user_events.c"] =
                    """
                    #include <stdio.h>
                    #include <string.h>
                    #include "designer_form.h"

                    static int gClicks = 0;

                    void CounterButtonClick(MainForm form, short item)
                    {
                        unsigned char text[64];
                        int length;

                        (void)item;
                        gClicks++;
                        length = sprintf((char *)text + 1, "Clicked %d time%s", gClicks, gClicks == 1 ? "" : "s");
                        text[0] = (unsigned char)length;
                        MacStudioSetControlCounterLabelText(form, text);
                    }

                    void MacStudioUserControlClicked(MainForm form, const char *controlId, short item)
                    {
                        (void)form;
                        (void)controlId;
                        (void)item;
                    }
                    """,
            });
    }

    private static MacTemplateOutput AlertDemo(string name, MacTargetProfile profile)
    {
        var intro = Widgets.CreateControl("Intro", "static-text", 24, 24).WithText("Press the button to see an alert.");
        intro = intro.WithGeometry(intro.X, intro.Y, 300, 20);
        var button = Widgets.CreateControl("ShowButton", "button", 24, 64)
            .WithText("Show alert")
            .WithEvent("OnClick", "ShowButtonClick");
        var alert = Components.CreateComponent("Greeting", "alert")
            .WithProperty("kind", "Note")
            .WithProperty("message", "Hello from a generated alert!");
        var project = new ClassicMacProject(
            name, profile.Id, "Alert Demo", [intro, button], "MainForm", [alert]);
        return new(
            project,
            new Dictionary<string, string>
            {
                ["user_events.c"] =
                    """
                    #include "designer_form.h"

                    void ShowButtonClick(MainForm form, short item)
                    {
                        (void)form;
                        (void)item;
                        /* Returns 1 for OK. Pass a string to override the designed message. */
                        (void)MacStudioAlertShowGreeting(NULL);
                    }

                    void MacStudioUserControlClicked(MainForm form, const char *controlId, short item)
                    {
                        (void)form;
                        (void)controlId;
                        (void)item;
                    }
                    """,
            });
    }

    /// <summary>
    /// Writes a template's project file and C sources into a folder and returns
    /// the project file path. Existing files are never overwritten.
    /// </summary>
    public static string WriteProject(
        MacTemplateOutput output,
        string projectFilePath)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentException.ThrowIfNullOrWhiteSpace(projectFilePath);
        var directory = Path.GetDirectoryName(Path.GetFullPath(projectFilePath))!;
        var source = Path.Combine(directory, "src");
        Directory.CreateDirectory(source);
        foreach (var (file, content) in output.SourceFiles)
        {
            var target = Path.Combine(source, file);
            if (!File.Exists(target))
            {
                File.WriteAllText(target, content, new System.Text.UTF8Encoding(false));
            }
        }

        MacProjectSourceWriter.EnsureUserSourceFiles(source);
        ClassicMacProjectSerializer.Save(projectFilePath, output.Project);
        return projectFilePath;
    }
}
