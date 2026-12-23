using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class ParameterlessHandlerTests
{
    [Fact]
    public void AnExistingParameterlessHandlerIsKeptAndAMissingOneIsAdded()
    {
        const string source = "void OnDiskClick(void)\n{\n    gw_msgbox(\"Disk\", \"x\");\n}\n";
        Assert.Equal(source, DesignerEventCodeSynchronizer.EnsureVoidHandlerImplementation(source, "OnDiskClick"));

        var added = DesignerEventCodeSynchronizer.EnsureVoidHandlerImplementation(source, "OnNewClick");
        Assert.Contains("void OnNewClick(void)", added);
        Assert.Contains("void OnDiskClick(void)", added);
    }

    [Fact]
    public void TheMacSignatureStillRejectsAnIncompatibleHandler()
    {
        const string source = "void OnDiskClick(void)\n{\n}\n";
        Assert.Throws<InvalidDataException>(() => DesignerEventCodeSynchronizer.EnsureHandlerImplementation(source, "OnDiskClick", "GfxWinForm"));
    }
}
