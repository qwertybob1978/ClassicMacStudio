using ClassicMacIde.Core;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class MacBootDisksTests
{
    private const string Root = @"C:\images";

    private static Func<string, bool> Files(params string[] names)
    {
        var present = names.Select(name => Path.Combine(Root, name.Replace('/', Path.DirectorySeparatorChar))).ToHashSet();
        return present.Contains;
    }

    [Theory]
    [InlineData("mac-se-68k")]
    [InlineData("mac-plus-68k")]
    [InlineData("mac-color-classic-68k")]
    [InlineData("mac-powerbook-165c-68k")]
    public void EveryProfilePrefersTheFullSystem755(string profile)
    {
        var rom = MacBootDisks.DefaultRomRelativePath(profile)!;
        var setup = MacBootDisks.Select(profile, Root, Files(MacBootDisks.SystemSevenFiveFive, MacBootDisks.SystemSevenZeroOne, rom));

        Assert.True(setup.IsComplete);
        Assert.Equal(Path.Combine(Root, MacBootDisks.SystemSevenFiveFive), setup.DiskPath);
    }

    [Fact]
    public void MinimalSystem701IsMacPlusOnly()
    {
        Assert.True(MacBootDisks.IsKnownIncompatible("mac-se-68k", MacBootDisks.SystemSevenZeroOne));
        Assert.True(MacBootDisks.IsKnownIncompatible("mac-color-classic-68k", MacBootDisks.SystemSevenZeroOne));
        Assert.True(MacBootDisks.IsKnownIncompatible("mac-powerbook-165c-68k", MacBootDisks.SystemSevenZeroOne));
        Assert.False(MacBootDisks.IsKnownIncompatible("mac-plus-68k", MacBootDisks.SystemSevenZeroOne));
    }

    [Fact]
    public void MacPlusFallsBackToTheMinimalDisk()
    {
        var rom = MacBootDisks.DefaultRomRelativePath("mac-plus-68k")!;
        var setup = MacBootDisks.Select("mac-plus-68k", Root, Files(MacBootDisks.SystemSevenZeroOne, rom));

        Assert.True(setup.IsComplete);
        Assert.Equal(Path.Combine(Root, MacBootDisks.SystemSevenZeroOne), setup.DiskPath);
    }

    [Fact]
    public void MacSeNeverFallsBackToTheMinimalDiskAndNamesTheMissingFile()
    {
        var rom = MacBootDisks.DefaultRomRelativePath("mac-se-68k")!;
        var setup = MacBootDisks.Select("mac-se-68k", Root, Files(MacBootDisks.SystemSevenZeroOne, rom));

        Assert.False(setup.IsComplete);
        Assert.Null(setup.DiskPath);
        Assert.Contains(MacBootDisks.SystemSevenFiveFive, setup.Error);
        Assert.Contains(Root, setup.Error);
        Assert.Contains("Tools > Options", setup.Error);
        Assert.Contains(MacBootDisks.SystemSevenZeroOne, setup.Error);
        Assert.Contains("does not work on this model", setup.Error);
    }

    [Fact]
    public void MissingRomIsReportedWithItsPath()
    {
        var setup = MacBootDisks.Select("mac-color-classic-68k", Root, Files(MacBootDisks.SystemSevenFiveFive));

        Assert.False(setup.IsComplete);
        Assert.NotNull(setup.DiskPath);
        Assert.Contains("Color Classic.ROM", setup.Error);
    }

    [Fact]
    public void ImagesRootHonoursTheConfiguredFolderThenTheWorkspace()
    {
        var configured = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var withSetting = new ToolDirectoryResolver(
                new Dictionary<string, string> { ["mac-roms"] = configured }, _ => null);
            Assert.Equal(configured, MacBootDisks.ResolveImagesRoot(withSetting, @"C:\ws"));

            var without = new ToolDirectoryResolver(null, _ => null);
            Assert.Equal(Path.Combine(@"C:\ws", "images"), MacBootDisks.ResolveImagesRoot(without, @"C:\ws"));
        }
        finally
        {
            Directory.Delete(configured);
        }
    }

    [Fact]
    public void BuildRunCommandPassesTheChosenDiskAndRom()
    {
        var profile = MacTargetProfiles.All.Single(p => p.Id == "mac-se-68k");
        var arguments = MacBuildRunCommand.CreatePowerShellArguments(
            profile, "build.ps1", diskImagePath: @"C:\images\OS_755_2GB.dsk", romImagePath: @"C:\images\se.rom");

        Assert.Equal(@"C:\images\OS_755_2GB.dsk", arguments[arguments.ToList().IndexOf("-DiskImagePath") + 1]);
        Assert.Equal(@"C:\images\se.rom", arguments[arguments.ToList().IndexOf("-RomImagePath") + 1]);
    }
}
