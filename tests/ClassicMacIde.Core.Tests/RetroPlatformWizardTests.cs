using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.Core.Tests;

public class RetroPlatformWizardTests
{
    /// <summary>A second, fake platform: proves the wizard needs nothing Mac-specific.</summary>
    private sealed class FakeDosPlatform : IRetroPlatform
    {
        private static readonly RetroHardwareSpec Pc = new(
            "pc-386", "386 PC, 4 MB", "Intel 80386", 4096, "VGA 320x200, 8-bit",
            new GraphicsProfile(320, 200, 8, PaletteModel.Clut, HardwareSprites: false), CanBuildAndRun: true);

        public string Id => "dos";
        public string DisplayName => "MS-DOS";
        public string Description => "Test platform.";
        public string? KernelLayer => "FreeRTOS";
        public IReadOnlyList<RetroPlatformVersion> Versions { get; } = [new("dos-622", "MS-DOS 6.22", [Pc])];
        public IReadOnlyList<string> SupportedEditors { get; } =
            [RetroEditorIds.Palette, RetroEditorIds.Sprite, RetroEditorIds.Tile];

        public IReadOnlyList<RetroSoftwareType> GetSoftwareTypes(RetroHardwareSpec hardware) =>
            [RetroSoftwareType.Desktop, RetroSoftwareType.Game];

        public IReadOnlyList<RetroProjectTemplate> GetTemplates(
            RetroPlatformVersion version, RetroHardwareSpec hardware, RetroSoftwareType softwareType) =>
            [new("hello-" + softwareType, "Hello " + softwareType, "x", softwareType)];
    }

    private static RetroPlatformCatalog TwoPlatforms()
    {
        var catalog = RetroPlatformCatalog.CreateDefault();
        catalog.Register(new FakeDosPlatform());
        return catalog;
    }

    [Fact]
    public void DefaultCatalogContainsTheMacModuleFirst()
    {
        var catalog = RetroPlatformCatalog.CreateDefault();

        var mac = catalog.All[0];
        Assert.Equal("mac", mac.Id);
        Assert.Contains(RetroEditorIds.Designer, mac.SupportedEditors);
    }

    [Fact]
    public void MacHardwareComesFromTheTargetProfileTable()
    {
        var mac = RetroPlatformCatalog.CreateDefault().Get("mac");

        var system7 = mac.Versions.Single(version => version.Id == "system-7");
        var plus = system7.Hardware.Single(hardware => hardware.Id == "mac-plus-68k");
        Assert.True(plus.CanBuildAndRun);
        Assert.Equal(new GraphicsProfile(512, 342, 1, PaletteModel.Fixed), plus.Graphics);
        Assert.False(system7.Hardware.Single(hardware => hardware.Id == "mac-ii-68k").CanBuildAndRun);
        Assert.DoesNotContain(
            mac.Versions.Single(version => version.Id == "system-6").Hardware,
            hardware => hardware.Id == "mac-ii-68k");
    }

    [Fact]
    public void DuplicatePlatformIdsAreRejected()
    {
        var catalog = RetroPlatformCatalog.CreateDefault();

        Assert.Throws<ArgumentException>(() => catalog.Register(new MacRetroPlatform()));
    }

    [Fact]
    public void WizardNarrowsFromPlatformToTemplate()
    {
        var wizard = new NewProjectWizardModel(TwoPlatforms());
        Assert.Equal(WizardStep.Platform, wizard.CurrentStep);

        wizard.SelectPlatform("mac");
        Assert.Equal(WizardStep.Version, wizard.CurrentStep);
        wizard.SelectVersion("system-7");
        Assert.Equal(WizardStep.Hardware, wizard.CurrentStep);
        wizard.SelectHardware("mac-plus-68k");
        // The Mac offers desktop applications and games.
        Assert.Equal(WizardStep.SoftwareType, wizard.CurrentStep);
        wizard.SelectSoftwareType(RetroSoftwareType.Desktop);
        Assert.Equal(WizardStep.Template, wizard.CurrentStep);
        Assert.Contains(wizard.TemplateOptions, template => template.Id == "counter");
        wizard.SelectTemplate("counter");

        var selection = wizard.GetSelection();
        Assert.Equal("mac", selection.Platform.Id);
        Assert.Equal(RetroSoftwareType.Desktop, selection.SoftwareType);
        Assert.Equal("counter", selection.Template.Id);
    }

    [Fact]
    public void ChangingAnEarlierChoiceClearsLaterOnes()
    {
        var wizard = new NewProjectWizardModel(TwoPlatforms());
        wizard.SelectPlatform("mac");
        wizard.SelectVersion("system-7");
        wizard.SelectHardware("mac-plus-68k");
        wizard.SelectSoftwareType(RetroSoftwareType.Desktop);
        wizard.SelectTemplate("blank");

        wizard.SelectVersion("system-6");

        Assert.Null(wizard.Hardware);
        Assert.Null(wizard.Template);
        Assert.Equal(WizardStep.Hardware, wizard.CurrentStep);
        Assert.Throws<InvalidOperationException>(wizard.GetSelection);
    }

    [Fact]
    public void SecondPlatformUsesTheSameWizardWithAGameType()
    {
        var wizard = new NewProjectWizardModel(TwoPlatforms());

        wizard.SelectPlatform("dos");
        Assert.Equal(WizardStep.SoftwareType, wizard.CurrentStep); // one version, one machine: skipped
        Assert.Equal([RetroSoftwareType.Desktop, RetroSoftwareType.Game], wizard.SoftwareTypeOptions);
        wizard.SelectSoftwareType(RetroSoftwareType.Game);
        wizard.SelectTemplate("hello-Game");

        Assert.Equal("FreeRTOS", wizard.GetSelection().Platform.KernelLayer);
        Assert.Contains(RetroEditorIds.Sprite, wizard.GetSelection().Platform.SupportedEditors);
    }

    [Fact]
    public void InvalidChoicesAreRejected()
    {
        var wizard = new NewProjectWizardModel(TwoPlatforms());

        Assert.Throws<ArgumentException>(() => wizard.SelectPlatform("no-such-platform"));
        wizard.SelectPlatform("mac");
        Assert.Throws<ArgumentException>(() => wizard.SelectVersion("system-9"));
        wizard.SelectVersion("system-6");
        Assert.Throws<ArgumentException>(() => wizard.SelectHardware("mac-ii-68k"));
        wizard.SelectHardware("mac-se-68k");
        wizard.SelectSoftwareType(RetroSoftwareType.Desktop);
        Assert.Throws<ArgumentException>(() => wizard.SelectTemplate("no-such-template"));
    }

    [Fact]
    public void CandidateHardwareOffersNoTemplates()
    {
        var wizard = new NewProjectWizardModel(RetroPlatformCatalog.CreateDefault());
        wizard.SelectPlatform("mac");
        wizard.SelectVersion("system-7");
        wizard.SelectHardware("mac-ii-68k");

        Assert.Empty(wizard.TemplateOptions);
    }
}
