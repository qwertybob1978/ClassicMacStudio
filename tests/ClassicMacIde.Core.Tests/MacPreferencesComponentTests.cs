using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public class MacPreferencesComponentTests
{
    private readonly DesignerNonVisualComponentRegistry _components =
        ClassicMacNonVisualComponentCatalog.CreateRegistry();

    [Fact]
    public void SettingsParseWithTypesAndDefaults()
    {
        var settings = MacPreferencesComponentCodeGenerator.ParseSettings("volume:int:5; name:string:Guest ;sound:bool");

        Assert.Equal(
            [("volume", "int", "5"), ("name", "string", "Guest"), ("sound", "bool", "false")],
            settings.Select(s => (s.Name, s.Type, s.Default)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("1bad:int")]
    [InlineData("a:float")]
    [InlineData("a:int:x")]
    [InlineData("a:bool:maybe")]
    [InlineData("a:int;a:int")]
    [InlineData("a:string:with\"quote")]
    public void InvalidSettingsAreRejected(string text) =>
        Assert.Throws<ArgumentException>(() => MacPreferencesComponentCodeGenerator.ParseSettings(text));

    [Fact]
    public void GeneratesStructAndAccessors()
    {
        var component = _components.CreateComponent("Options", "preferences")
            .WithProperty("settings", "volume:int:5;name:string:Hi");
        var generated = MacFormCodeGenerator.Generate(
            MacTargetProfiles.All.Single(p => p.Id == "mac-se-68k"), "DesignerForm", "W", "MainForm",
            [ClassicMacWidgetCatalog.CreateRegistry().CreateControl("b", "button", 1, 1)],
            ClassicMacWidgetCatalog.CreateRegistry(), [component], _components);

        Assert.Contains("long volume;", generated.HeaderSource, StringComparison.Ordinal);
        Assert.Contains("char name[64];", generated.HeaderSource, StringComparison.Ordinal);
        Assert.Contains("short MacStudioPrefsSaveOptions(void);", generated.HeaderSource, StringComparison.Ordinal);
        Assert.Contains("strcpy(gMacStudioPrefsOptions.name, \"Hi\");", generated.CSource, StringComparison.Ordinal);
        Assert.Contains("(void)MacStudioPrefsLoadOptions();", generated.CSource, StringComparison.Ordinal);
    }
}
