using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public class MacAlertComponentTests
{
    private readonly DesignerWidgetRegistry _widgets = ClassicMacWidgetCatalog.CreateRegistry();
    private readonly DesignerNonVisualComponentRegistry _components =
        ClassicMacNonVisualComponentCatalog.CreateRegistry();

    private static MacTargetProfile Se => MacTargetProfiles.All.Single(p => p.Id == "mac-se-68k");

    private DesignerNonVisualComponent Alert(string id, string kind, string buttons, string message) =>
        _components.CreateComponent(id, "alert")
            .WithProperty("kind", kind)
            .WithProperty("buttons", buttons)
            .WithProperty("message", message);

    private GeneratedMacForm Generate(params DesignerNonVisualComponent[] alerts) =>
        MacFormCodeGenerator.Generate(
            Se, "DesignerForm", "Window", "MainForm",
            [_widgets.CreateControl("button-1", "button", 10, 10)],
            _widgets, alerts, _components);

    [Fact]
    public void AlertIsInTheComponentPalette()
    {
        var definition = _components.GetRequired("alert");

        Assert.Equal(DesignerNonVisualComponentCategory.Dialogs, definition.Category);
        Assert.Equal(["kind", "message", "buttons"], definition.Properties.Select(p => p.Id));
    }

    [Fact]
    public void AlertGeneratesResourcesDeclarationAndFunction()
    {
        var generated = Generate(
            Alert("Confirm", "Caution", "OkCancel", "Discard changes?"),
            Alert("Done", "Note", "Ok", "All finished."));

        Assert.Contains("resource 'ALRT' (700)", generated.ResourceSource, StringComparison.Ordinal);
        Assert.Contains("resource 'ALRT' (701)", generated.ResourceSource, StringComparison.Ordinal);
        Assert.Contains("Button { enabled, \"Cancel\" }", generated.ResourceSource, StringComparison.Ordinal);
        Assert.Contains("Icon { disabled, 2 }", generated.ResourceSource, StringComparison.Ordinal);
        Assert.Contains("Icon { disabled, 1 }", generated.ResourceSource, StringComparison.Ordinal);
        Assert.Contains("short MacStudioAlertShowConfirm(const char *message);", generated.HeaderSource, StringComparison.Ordinal);
        Assert.Contains("Returns 1 for OK or 2 for Cancel", generated.HeaderSource, StringComparison.Ordinal);
        Assert.Contains("CautionAlert(700, NULL)", generated.CSource, StringComparison.Ordinal);
        Assert.Contains("NoteAlert(701, NULL)", generated.CSource, StringComparison.Ordinal);
        Assert.Contains("\"Discard changes?\"", generated.CSource, StringComparison.Ordinal);
    }

    [Fact]
    public void ProjectsWithoutAlertsGenerateNoAlertCode()
    {
        var generated = Generate();

        Assert.DoesNotContain("ALRT", generated.ResourceSource, StringComparison.Ordinal);
        Assert.DoesNotContain("MacStudioAlertShow", generated.HeaderSource, StringComparison.Ordinal);
        Assert.DoesNotContain("MacStudioAlertShow", generated.CSource, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("caf\u00e9")]
    public void InvalidMessagesAreRejected(string message) =>
        Assert.Throws<ArgumentException>(() =>
            Generate(Alert("Bad", "Note", "Ok", message)));

    [Fact]
    public void UnknownKindIsRejectedByTheRegistry() =>
        Assert.Throws<ArgumentException>(() =>
            _components.ValidateComponent(
                _components.CreateComponent("X", "alert").WithProperty("kind", "Fatal")));

    [RetroFact]
    public void AlertsCompileAndLinkWithUserCodeThatCallsThem()
    {
        var root = AppContext.BaseDirectory;
        var userSource = Path.Combine(Path.GetTempPath(), "cms-alert-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(userSource);
        try
        {
            File.WriteAllText(
                Path.Combine(userSource, "user_events.c"),
                """
                #include "designer_form.h"

                void MacStudioUserControlClicked(DialogPtr dialog, const char *controlId, short item)
                {
                    short answer = MacStudioAlertShowConfirm("Really quit?");
                    if (answer == 1)
                        (void)MacStudioAlertShowDone(NULL);
                    (void)dialog; (void)controlId; (void)item;
                }
                """);
            var project = new ClassicMacProject(
                "AlertApp", "mac-se-68k", "Window",
                [_widgets.CreateControl("button-1", "button", 10, 10)],
                components:
                [
                    Alert("Confirm", "Caution", "OkCancel", "Discard changes?"),
                    Alert("Done", "Note", "Ok", "All finished."),
                ]);

            var (success, output) = RetroCompileTests.Compile(project, userSource, "alerts");

            Assert.True(success, output);
        }
        finally
        {
            Directory.Delete(userSource, recursive: true);
        }
    }
}
