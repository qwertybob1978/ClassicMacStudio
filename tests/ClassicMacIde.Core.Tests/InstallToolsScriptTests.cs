using System.Text.RegularExpressions;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class InstallToolsScriptTests
{
    private static string Script()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "scripts", "windows", "install-tools.ps1")))
        {
            directory = directory.Parent;
        }

        return File.ReadAllText(Path.Combine(directory!.FullName, "scripts", "windows", "install-tools.ps1"));
    }

    [Fact]
    public void EverySettingIdIsInTheToolDirectoryCatalog()
    {
        var ids = Regex.Matches(Script(), @"Setting = '([^']+)'").Select(m => m.Groups[1].Value).ToArray();
        Assert.True(ids.Length >= 12);
        Assert.All(ids, id => Assert.NotNull(ToolDirectoryCatalog.Find(id)));
    }

    [Theory]
    [InlineData("vice")]
    [InlineData("applewin")]
    [InlineData("dosbox-x")]
    [InlineData("pcem")]
    [InlineData("winuae")]
    [InlineData("minivmac")]
    [InlineData("basilisk")]
    [InlineData("altirra")]
    [InlineData("fuse")]
    [InlineData("hatari")]
    [InlineData("b-em")]
    [InlineData("caprice32")]
    public void InstallsEverySupportedEmulatorByDefault(string component) =>
        Assert.Matches(@"(?m)^\$core\['" + component + @"'\] = @\{", Script());

    [Fact]
    public void TheDisclaimerComesFirstAndNeedsTheTypedAgreement()
    {
        var script = Script();
        Assert.Contains("-cne 'I AGREE'", script, StringComparison.Ordinal);
        Assert.Contains("NO LIABILITY WHATSOEVER", script, StringComparison.Ordinal);
        Assert.True(script.IndexOf("Confirm-Disclaimer\r\n", StringComparison.Ordinal) is var at && (at > 0 || script.IndexOf("Confirm-Disclaimer\n", StringComparison.Ordinal) > 0));
        Assert.True(script.LastIndexOf("Confirm-Disclaimer", StringComparison.Ordinal) < script.IndexOf("Invoke-WebRequest", StringComparison.Ordinal) ||
                    script.IndexOf("Confirm-Disclaimer", StringComparison.Ordinal) < script.IndexOf("function Get-Json", StringComparison.Ordinal));
    }

    [Fact]
    public void TheScriptDownloadsNoRomsAndPointsToTheLegalSources()
    {
        var script = Script();
        Assert.Contains("amigaforever.com", script, StringComparison.Ordinal);
        Assert.Contains("c64forever.com", script, StringComparison.Ordinal);
        Assert.DoesNotContain("kick34", script, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("basilisk", "basilisk")]
    [InlineData("altirra", "altirra")]
    [InlineData("fuse", "fuse")]
    [InlineData("hatari", "hatari")]
    [InlineData("b-em", "b-em")]
    [InlineData("caprice32", "caprice32")]
    [InlineData("greaseweazle", "greaseweazle")]
    [InlineData("xum1541", "opencbm")]
    public void AddsVerifiedDownloadsWithTheMatchingIdeToolIds(string component, string setting)
    {
        var entry = Regex.Match(Script(), @"(?ms)^\$(?:core|optional)\['" + component + @"'\] = @\{(.*?)^\}");
        Assert.True(entry.Success, $"Missing {component}.");
        Assert.Contains($"Setting = '{setting}'", entry.Groups[1].Value, StringComparison.Ordinal);
        Assert.Contains("Install-VerifiedZip", entry.Groups[1].Value, StringComparison.Ordinal);
        Assert.Matches(@"sha256 = '[0-9A-F]{64}'", entry.Groups[1].Value);
    }
}
