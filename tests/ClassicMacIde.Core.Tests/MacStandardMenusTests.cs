using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public class MacStandardMenusTests
{
    private readonly DesignerWidgetRegistry _widgets = ClassicMacWidgetCatalog.CreateRegistry();
    private readonly DesignerNonVisualComponentRegistry _components =
        ClassicMacNonVisualComponentCatalog.CreateRegistry();

    private static MacTargetProfile Se => MacTargetProfiles.All.Single(p => p.Id == "mac-se-68k");

    private DesignerNonVisualComponent Standard(bool file = true, bool edit = true) =>
        _components.CreateComponent("Menus", "standard-menus")
            .WithProperty("fileMenu", file.ToString().ToLowerInvariant())
            .WithProperty("editMenu", edit.ToString().ToLowerInvariant())
            .WithProperty("aboutName", "Demo")
            .WithProperty("aboutMessage", "Demo 1.0");

    private GeneratedMacForm Generate(params DesignerNonVisualComponent[] components) =>
        MacFormCodeGenerator.Generate(
            Se, "DesignerForm", "Window", "MainForm",
            [_widgets.CreateControl("button-1", "button", 10, 10)],
            _widgets, components, _components);

    [Fact]
    public void ComponentIsInTheMenuCategoryWithoutEvents()
    {
        var definition = _components.GetRequired("standard-menus");

        Assert.Equal(DesignerNonVisualComponentCategory.Menu, definition.Category);
        Assert.Empty(definition.Events);
    }

    [Fact]
    public void GeneratesAppleFileAndEditMenuResources()
    {
        var generated = Generate(Standard());

        Assert.Contains("resource 'MENU' (128)", generated.ResourceSource, StringComparison.Ordinal);
        Assert.Contains("\"About Demo\\0xC9\"", generated.ResourceSource, StringComparison.Ordinal);
        Assert.Contains("resource 'MENU' (129)", generated.ResourceSource, StringComparison.Ordinal);
        Assert.Contains("\"Quit\", noIcon, \"Q\"", generated.ResourceSource, StringComparison.Ordinal);
        Assert.Contains("resource 'MENU' (130)", generated.ResourceSource, StringComparison.Ordinal);
        foreach (var key in new[] { "Z", "X", "C", "V" })
        {
            Assert.Contains($"noIcon, \"{key}\"", generated.ResourceSource, StringComparison.Ordinal);
        }

        Assert.Contains("resource 'ALRT' (650)", generated.ResourceSource, StringComparison.Ordinal);
    }

    [Fact]
    public void FileAndEditMenusCanBeLeftOut()
    {
        var generated = Generate(Standard(file: false, edit: false));

        Assert.Contains("resource 'MENU' (128)", generated.ResourceSource, StringComparison.Ordinal);
        Assert.DoesNotContain("resource 'MENU' (129)", generated.ResourceSource, StringComparison.Ordinal);
        Assert.DoesNotContain("resource 'MENU' (130)", generated.ResourceSource, StringComparison.Ordinal);
        Assert.DoesNotContain("MacStudioDialogEdit", generated.CSource, StringComparison.Ordinal);
    }

    [Fact]
    public void EventLoopHandlesMenuBarClicksAndCommandKeys()
    {
        var generated = Generate(Standard());

        Assert.Contains("MenuKey((char)(event.message & charCodeMask))", generated.CSource, StringComparison.Ordinal);
        Assert.Contains("MenuSelect(event.where)", generated.CSource, StringComparison.Ordinal);
        Assert.Contains("MacStudioDialogEdit(dialog, 5);", generated.CSource, StringComparison.Ordinal);
        Assert.Contains("*formRunning = 0;", generated.CSource, StringComparison.Ordinal);
        Assert.Contains("AppendResMenu(standardApple, 'DRVR');", generated.CSource, StringComparison.Ordinal);
    }

    [Fact]
    public void AppleMenuIsInsertedBeforeUserMenus()
    {
        var item = _components.CreateComponent("Extra", "menu-item")
            .WithProperty("menuTitle", "Tools")
            .WithProperty("caption", "Run")
            .WithEvent("OnClick", "RunTool");

        var generated = Generate(Standard(), item);

        var apple = generated.CSource.IndexOf("InsertMenu(standardApple, 0)", StringComparison.Ordinal);
        var user = generated.CSource.IndexOf("InsertMenu(designerMenu600, 0)", StringComparison.Ordinal);
        Assert.True(apple >= 0 && user > apple);
        Assert.Contains("DispatchNonVisualComponentEvent(dialog, 2, 1);", generated.CSource, StringComparison.Ordinal);
    }

    [Fact]
    public void FormsWithoutMenusStillGetAnEmptyMenuHandler()
    {
        var generated = Generate();

        Assert.Contains("static int HandleDesignerMenuChoice", generated.CSource, StringComparison.Ordinal);
        Assert.DoesNotContain("MenuKey", generated.CSource, StringComparison.Ordinal);
    }

    [Fact]
    public void TwoStandardMenuComponentsAreRejected()
    {
        var second = _components.CreateComponent("Menus2", "standard-menus");

        Assert.Throws<ArgumentException>(() => Generate(Standard(), second));
    }

    [Fact]
    public void MenuTestCommandsSerialize()
    {
        var request = MacTestBridgeProtocol.SerializeRequest(
        [
            new MacTestCommand(MacTestCommandKind.Menu, Ticks: 130, MenuItem: 4),
            new MacTestCommand(MacTestCommandKind.Quit),
        ]);

        Assert.Contains("MENU|130|4\r", request, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => MacTestBridgeProtocol.SerializeRequest(
            [new MacTestCommand(MacTestCommandKind.Menu, Ticks: 130), new MacTestCommand(MacTestCommandKind.Quit)]));
    }

    [RetroFact]
    public void StandardMenusCompileWithRetro68()
    {
        var project = new ClassicMacProject(
            "Menus", "mac-se-68k", "Menus",
            [_widgets.CreateControl("button-1", "button", 10, 10)],
            "MainForm", [Standard()]);

        var (success, output) = RetroCompileTests.Compile(project, "no-sample-dir", "standard-menus");

        Assert.True(success, output);
    }
}
