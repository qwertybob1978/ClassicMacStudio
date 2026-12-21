using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public class MacTimerComponentTests
{
    private readonly DesignerWidgetRegistry _widgets = ClassicMacWidgetCatalog.CreateRegistry();
    private readonly DesignerNonVisualComponentRegistry _components =
        ClassicMacNonVisualComponentCatalog.CreateRegistry();

    private static MacTargetProfile Se => MacTargetProfiles.All.Single(p => p.Id == "mac-se-68k");

    private DesignerNonVisualComponent Timer(string id, int ms = 500, bool enabled = true, string? handler = "Tick") =>
        (handler is null
            ? _components.CreateComponent(id, "timer")
            : _components.CreateComponent(id, "timer").WithEvent("OnTimer", handler))
            .WithProperty("intervalMs", ms.ToString())
            .WithProperty("enabled", enabled.ToString().ToLowerInvariant());

    private GeneratedMacForm Generate(params DesignerNonVisualComponent[] timers) =>
        MacFormCodeGenerator.Generate(
            Se, "DesignerForm", "Window", "MainForm",
            [_widgets.CreateControl("button-1", "button", 10, 10)],
            _widgets, timers, _components);

    [Theory]
    [InlineData(1000, 60)]
    [InlineData(500, 30)]
    [InlineData(17, 2)]
    [InlineData(1, 1)]
    [InlineData(16, 1)]
    public void MillisecondsAreRoundedUpToTicks(int ms, int ticks) =>
        Assert.Equal(ticks, MacTimerComponentCodeGenerator.MillisecondsToTicks(ms));

    [Fact]
    public void TimerGeneratesStateApiStartAndEventLoopCheck()
    {
        var generated = Generate(Timer("Blink", 500));

        Assert.Contains("void MacStudioTimerStartBlink(void);", generated.HeaderSource, StringComparison.Ordinal);
        Assert.Contains("void MacStudioTimerSetIntervalBlink(long milliseconds);", generated.HeaderSource, StringComparison.Ordinal);
        Assert.Contains("gMacStudioTimerInterval1 = 30;", generated.CSource, StringComparison.Ordinal);
        Assert.Contains("MacStudioTimerStartBlink();", generated.CSource, StringComparison.Ordinal);
        Assert.Contains("TickCount() >= gMacStudioTimerNext1", generated.CSource, StringComparison.Ordinal);
        Assert.Contains("void Tick(MainForm form, short item);", generated.HeaderSource, StringComparison.Ordinal);
    }

    [Fact]
    public void DisabledTimerIsNotStartedAtInitialization()
    {
        var generated = Generate(Timer("Blink", enabled: false));

        // The function definition exists, but no call starts it.
        Assert.DoesNotContain("    MacStudioTimerStartBlink();", generated.CSource, StringComparison.Ordinal);
    }

    [Fact]
    public void LoopSleepsOneTickWithTimersAndThirtyWithout()
    {
        Assert.Contains("WaitNextEvent(everyEvent, &event, 1, NULL);", Generate(Timer("T")).CSource, StringComparison.Ordinal);
        Assert.Contains("WaitNextEvent(everyEvent, &event, 30, NULL);", Generate().CSource, StringComparison.Ordinal);
    }

    [Fact]
    public void TimerIntervalIsRangeChecked()
    {
        Assert.Throws<ArgumentException>(() => _components.ValidateComponent(Timer("T", 5)));
        Assert.Throws<ArgumentException>(() => _components.ValidateComponent(Timer("T", 4_000_000)));
        _components.ValidateComponent(Timer("T", 17));
    }

    [RetroFact]
    public void TimersCompileAndLinkWithUserCodeThatControlsThem()
    {
        var userSource = Path.Combine(Path.GetTempPath(), "cms-timer-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(userSource);
        try
        {
            File.WriteAllText(
                Path.Combine(userSource, "user_events.c"),
                """
                #include "designer_form.h"

                static int gTicks = 0;

                void Tick(MainForm form, short item)
                {
                    (void)form; (void)item;
                    gTicks++;
                    if (gTicks == 10)
                        MacStudioTimerStopBlink();
                }

                void MacStudioUserControlClicked(DialogPtr dialog, const char *controlId, short item)
                {
                    MacStudioTimerSetIntervalBlink(250);
                    MacStudioTimerStartBlink();
                    (void)dialog; (void)controlId; (void)item;
                }
                """);
            var project = new ClassicMacProject(
                "TimerApp", "mac-se-68k", "Window",
                [_widgets.CreateControl("button-1", "button", 10, 10)],
                components: [Timer("Blink", 500)]);

            var (success, output) = RetroCompileTests.Compile(project, userSource, "timer");

            Assert.True(success, output);
        }
        finally
        {
            Directory.Delete(userSource, recursive: true);
        }
    }
}
