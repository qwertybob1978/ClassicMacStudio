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
    [InlineData("openmsx")]
    [InlineData("caprice32")]
    [InlineData("mesen")]
    [InlineData("mame")]
    [InlineData("gbdk")]
    [InlineData("sameboy")]
    [InlineData("retroarch")]
    [InlineData("sgdk")]
    [InlineData("java")]
    [InlineData("blastem")]
    public void InstallsEverySupportedEmulatorByDefault(string component) =>
        Assert.Matches(@"(?m)^\$core\['" + component + @"'\] = @\{", Script());

    [Fact]
    public void BEmIsOptionalBecauseItsDownloadCarriesAcornRoms() =>
        Assert.Matches(@"(?m)^\$optional\['b-em'\] = @\{", Script());

    [Fact]
    public void Trs80gpIsOptionalBecauseItCarriesTrs80Roms() =>
        Assert.Matches(@"(?m)^\$optional\['trs80gp'\] = @\{", Script());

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

    [Fact]
    public void TheAcornCompilerIsBuiltFromAPinnedCommitInWsl()
    {
        var script = Script();
        Assert.Contains("Setting = 'riscos-gcc'", script, StringComparison.Ordinal);
        Assert.Contains("build-riscos-gcc.sh", script, StringComparison.Ordinal);
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory!.FullName, "scripts", "wsl", "build-riscos-gcc.sh"))) directory = directory.Parent;
        Assert.Matches("commit=\"[0-9a-f]{40}\"", File.ReadAllText(Path.Combine(directory.FullName, "scripts", "wsl", "build-riscos-gcc.sh")));
    }

    [Theory]
    [InlineData("basilisk", "basilisk")]
    [InlineData("altirra", "altirra")]
    [InlineData("fuse", "fuse")]
    [InlineData("hatari", "hatari")]
    [InlineData("arcem", "arcem")]
    [InlineData("rpcemu", "rpcemu")]
    [InlineData("openmsx", "openmsx")]
    [InlineData("b-em", "b-em")]
    [InlineData("caprice32", "caprice32")]
    [InlineData("trs80gp", "trs80gp")]
    [InlineData("mesen", "mesen")]
    [InlineData("blastem", "blastem")]
    [InlineData("greaseweazle", "greaseweazle")]
    [InlineData("xum1541", "opencbm")]
    [InlineData("ffmpeg", "ffmpeg")]
    public void AddsVerifiedDownloadsWithTheMatchingIdeToolIds(string component, string setting)
    {
        var entry = Regex.Match(Script(), @"(?ms)^\$(?:core|optional)\['" + component + @"'\] = @\{(.*?)^\}");
        Assert.True(entry.Success, $"Missing {component}.");
        Assert.Contains($"Setting = '{setting}'", entry.Groups[1].Value, StringComparison.Ordinal);
        Assert.Contains("Install-VerifiedZip", entry.Groups[1].Value, StringComparison.Ordinal);
        Assert.Matches(@"sha256 = '[0-9A-F]{64}'", entry.Groups[1].Value);
    }

    [Fact]
    public void RetroArchPinsBothArchivesByChecksumAndKeepsOnlyTheHandyCore()
    {
        var entry = Regex.Match(Script(), @"(?ms)^\$core\['retroarch'\] = @\{(.*?)^\}").Groups[1].Value;

        Assert.Contains("Setting = 'retroarch'", entry, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Matches(entry, @"-ne '[0-9A-F]{64}'").Count);
        Assert.Contains("'RetroArch-Win64/cores/handy_libretro.dll'", entry, StringComparison.Ordinal);
    }
}
