namespace ClassicMacIde.Core;

/// <summary>A new project: its model plus the editable C files to create next to it.</summary>
public sealed record MacTemplateOutput(
    ClassicMacProject Project,
    IReadOnlyDictionary<string, string> SourceFiles)
{
    /// <summary>The template's files, each with the licence header (<see cref="LicenseHeader"/>) on top.</summary>
    public IReadOnlyDictionary<string, string> SourceFiles { get; init; } = LicenseHeader.ApplyAll(SourceFiles);
}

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
        // Graphical variants appear once retro_gfx_mac.c exists; until then the text templates are all there is.
        .. Platforms.Source.PortableGameTemplate.GraphicsTemplatesFor("mac").Select(graphics => new MacProjectTemplate(
            graphics.Id,
            graphics.DisplayName,
            graphics.Description,
            (name, profile) =>
            {
                var sources = Platforms.Source.PortableGameTemplate.ReadSourceFiles(
                    MacProjectSourceWriter.GraphicsGameBackend, graphics.Id, profile.Id);
                if (Platforms.Source.HiResEditions.IsHiResMac(profile.Id) &&
                    Platforms.Source.HiResEditions.OffersGame(graphics.Id))
                    Platforms.Source.HiResEditions.ConvertMacGame(sources, graphics.Id);
                return new MacTemplateOutput(new ClassicMacProject(name, profile.Id, name, []), sources);
            })),
        .. new[] { Platforms.Source.PortableGameTemplate.CryptDelve, Platforms.Source.PortableGameTemplate.PongDuel }
            .Concat(Platforms.Source.WorkshopGameAssets.TextTemplates)
            .Select(game => new MacProjectTemplate(game.Id, game.DisplayName, game.Description, (name, profile) =>
                new MacTemplateOutput(new ClassicMacProject(name, profile.Id, name, []),
                    Platforms.Source.PortableGameTemplate.ReadSourceFiles(MacProjectSourceWriter.StandaloneGameBackend, game.Id)))),
        new(
            Platforms.Source.PortableGameTemplate.HcmId,
            Platforms.Source.PortableGameTemplate.Hcm.DisplayName,
            Platforms.Source.PortableGameTemplate.Hcm.Description,
            (name, profile) => new MacTemplateOutput(
                new ClassicMacProject(name, profile.Id, "HCM", []),
                Platforms.Source.PortableGameTemplate.ReadSourceFiles(
                    MacProjectSourceWriter.StandaloneGameBackend, Platforms.Source.PortableGameTemplate.HcmId))),
        .. Platforms.Source.PortableGameTemplate.TableGames.Select(game => new MacProjectTemplate(
            game.Id,
            game.DisplayName,
            game.Description,
            (name, profile) => new MacTemplateOutput(
                new ClassicMacProject(name, profile.Id, game.DisplayName, []),
                Platforms.Source.PortableGameTemplate.ReadSourceFiles(
                    MacProjectSourceWriter.StandaloneGameBackend, game.Id)))),
        new(
            Platforms.Source.PortableGameTemplate.DepotId,
            "Depot Shift",
            "Push crates onto marked spaces in a warehouse puzzle.",
            (name, profile) => new MacTemplateOutput(
                new ClassicMacProject(name, profile.Id, "Depot Shift", []),
                Platforms.Source.PortableGameTemplate.ReadSourceFiles(
                    MacProjectSourceWriter.StandaloneGameBackend, Platforms.Source.PortableGameTemplate.DepotId))),
        new(
            Platforms.Source.PortableGameTemplate.TouchlineId,
            "Touchline Cup",
            "Play a short turn-based football match against a CPU club.",
            (name, profile) => new MacTemplateOutput(
                new ClassicMacProject(name, profile.Id, "Touchline Cup", []),
                Platforms.Source.PortableGameTemplate.ReadSourceFiles(
                    MacProjectSourceWriter.StandaloneGameBackend, Platforms.Source.PortableGameTemplate.TouchlineId))),
        new(
            Platforms.Source.PortableGameTemplate.WatershedId,
            "Watershed Councils",
            "Explore a river basin and build a realm in a turn-based strategy game.",
            (name, profile) => new MacTemplateOutput(
                new ClassicMacProject(name, profile.Id, "Watershed Councils", []),
                Platforms.Source.PortableGameTemplate.ReadSourceFiles(
                    MacProjectSourceWriter.StandaloneGameBackend, Platforms.Source.PortableGameTemplate.WatershedId))),
        new(
            Platforms.Source.PortableGameTemplate.HarborId,
            "Breakwater Ledger",
            "Trade cargo and run a coastal shipping business.",
            (name, profile) => new MacTemplateOutput(
                new ClassicMacProject(name, profile.Id, "Breakwater Ledger", []),
                Platforms.Source.PortableGameTemplate.ReadSourceFiles(
                    MacProjectSourceWriter.StandaloneGameBackend, Platforms.Source.PortableGameTemplate.HarborId))),
        new(
            "portable-puzzle",
            "Switchboard puzzle",
            "A turn-based grid puzzle in a QuickDraw window.",
            (name, profile) => new MacTemplateOutput(
                new ClassicMacProject(name, profile.Id, "Switchboard", []),
                Platforms.Source.PortableGameTemplate.ReadSourceFiles(MacProjectSourceWriter.StandaloneGameBackend))),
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
        new(
            "timer",
            "Stopwatch (timer demo)",
            "A label that counts seconds from a Timer component, with a button that pauses and resumes it. " +
            "Shows timer start/stop and the OnTimer event.",
            TimerDemo),
        new(
            "preferences",
            "Launch counter (preferences demo)",
            "Counts how often the application was started and keeps the number in a preferences file. " +
            "Shows the Preferences component: typed settings, load at start, save on demand.",
            PreferencesDemo),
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

    private static MacTemplateOutput TimerDemo(string name, MacTargetProfile profile)
    {
        var label = Widgets.CreateControl("SecondsLabel", "static-text", 24, 24).WithText("Seconds: 0");
        label = label.WithGeometry(label.X, label.Y, 220, 20);
        var button = Widgets.CreateControl("PauseButton", "button", 24, 64)
            .WithText("Pause")
            .WithEvent("OnClick", "PauseButtonClick");
        var timer = Components.CreateComponent("Ticker", "timer")
            .WithProperty("intervalMs", "1000")
            .WithProperty("enabled", "true")
            .WithEvent("OnTimer", "TickerTick");
        var project = new ClassicMacProject(
            name, profile.Id, "Stopwatch", [label, button], "MainForm", [timer]);
        return new(
            project,
            new Dictionary<string, string>
            {
                ["user_events.c"] =
                    """
                    #include <stdio.h>
                    #include <string.h>
                    #include "designer_form.h"

                    static int gSeconds = 0;
                    static int gRunning = 1;

                    void TickerTick(MainForm form, short item)
                    {
                        unsigned char text[64];
                        int length;

                        (void)item;
                        gSeconds++;
                        length = sprintf((char *)text + 1, "Seconds: %d", gSeconds);
                        text[0] = (unsigned char)length;
                        MacStudioSetControlSecondsLabelText(form, text);
                    }

                    void PauseButtonClick(MainForm form, short item)
                    {
                        (void)form;
                        (void)item;
                        if (gRunning)
                        {
                            MacStudioTimerStopTicker();
                            gRunning = 0;
                        }
                        else
                        {
                            MacStudioTimerStartTicker();
                            gRunning = 1;
                        }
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

    private static MacTemplateOutput PreferencesDemo(string name, MacTargetProfile profile)
    {
        var label = Widgets.CreateControl("LaunchLabel", "static-text", 24, 24).WithText("Launches: 0");
        label = label.WithGeometry(label.X, label.Y, 260, 20);
        var button = Widgets.CreateControl("ReloadButton", "button", 24, 64)
            .WithText("Reload")
            .WithEvent("OnClick", "ReloadButtonClick");
        var prefs = Components.CreateComponent("Settings", "preferences")
            .WithProperty("fileName", $"{name} Prefs")
            .WithProperty("settings", "launches:int:0;userName:string:Guest");
        var project = new ClassicMacProject(
            name, profile.Id, "Launch Counter", [label, button], "MainForm", [prefs]);
        return new(
            project,
            new Dictionary<string, string>
            {
                ["main.c"] =
                    """
                    #include <stdio.h>
                    #include <string.h>
                    #include "designer_form.h"

                    static void ShowLaunches(MainForm form)
                    {
                        unsigned char text[64];
                        int length = sprintf((char *)text + 1, "Launches: %ld", gMacStudioPrefsSettings.launches);

                        text[0] = (unsigned char)length;
                        MacStudioSetControlLaunchLabelText(form, text);
                    }

                    int main(void)
                    {
                        return MacStudioRunForm();
                    }

                    void MacStudioFormDidLoad(MainForm form)
                    {
                        /* The Preferences component has already loaded the saved settings. */
                        gMacStudioPrefsSettings.launches++;
                        (void)MacStudioPrefsSaveSettings();
                        ShowLaunches(form);
                    }
                    """,
                ["user_events.c"] =
                    """
                    #include <stdio.h>
                    #include <string.h>
                    #include "designer_form.h"

                    void ReloadButtonClick(MainForm form, short item)
                    {
                        unsigned char text[64];
                        int length;

                        (void)item;
                        /* Change the value without saving, then reload it from the preferences file. */
                        gMacStudioPrefsSettings.launches += 100;
                        (void)MacStudioPrefsLoadSettings();
                        length = sprintf((char *)text + 1, "Launches: %ld", gMacStudioPrefsSettings.launches);
                        text[0] = (unsigned char)length;
                        MacStudioSetControlLaunchLabelText(form, text);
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
    /// the project file path. Existing editable sources are preserved.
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
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.WriteAllText(target, content, new System.Text.UTF8Encoding(false));
            }
        }

        LicenseHeader.WriteNotice(directory);

        if (Platforms.Source.MacLvglForm.IsLvglProject(output.Project) ||
            MacProjectSourceWriter.FindStandaloneBackend(source) is not null)
        {
            Platforms.DesignerPlatforms.For(output.Project).WriteGeneratedSources(output.Project, directory);
        }
        else
        {
            MacProjectSourceWriter.EnsureUserSourceFiles(source);
        }

        ClassicMacProjectSerializer.Save(projectFilePath, output.Project);
        return projectFilePath;
    }
}
