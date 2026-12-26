using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Tests;

/// <summary>The 512 x 384 editions of the portable games on colour Macs with a 640 x 480 screen or larger.</summary>
public sealed class MacHiResTests
{
    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx"))) directory = directory.Parent;
        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }

    private static MacTargetProfile Profile(string id) => MacTargetProfiles.All.Single(profile => profile.Id == id);

    private static IEnumerable<MacProjectTemplate> HiResGames() =>
        MacProjectTemplates.All.Where(template => HiResEditions.OffersGame(template.Id));

    [Theory]
    [InlineData("mac-ii-68k")]
    [InlineData("mac-ii-16in-68k")]
    [InlineData("mac-lc-iii-68k")]
    public void AColourMacGameGetsNativeArt(string profileId)
    {
        var sources = HiResGames().Single(template => template.Id == PortableGameTemplate.DepotId + PortableGameTemplate.GraphicsSuffix)
            .Create("Depot", Profile(profileId)).SourceFiles;
        Assert.Contains("#define RETRO_HIRES 1", sources["retro_gfx.h"]);
        Assert.Contains("hires_art.h", sources.Keys);
        Assert.Contains(sources.Keys, name => name.EndsWith("_hires.cmsprites", StringComparison.Ordinal));
        Assert.DoesNotContain(sources.Keys, name => name.EndsWith("_mac.cmsprites", StringComparison.Ordinal));
    }

    [Fact]
    public void ACompactMacKeepsItsOwnArt()
    {
        var sources = HiResGames().Single(template => template.Id == PortableGameTemplate.DepotId + PortableGameTemplate.GraphicsSuffix)
            .Create("Depot", Profile("mac-plus-68k")).SourceFiles;
        Assert.DoesNotContain("#define RETRO_HIRES 1", sources["retro_gfx.h"]);
        Assert.Contains(sources.Keys, name => name.EndsWith("_mac.cmsprites", StringComparison.Ordinal));
    }

    /// <summary>Builds every high-resolution game with Retro68 when CMS_MACHIRES_BUILD names a folder for the results.</summary>
    [RetroFact]
    public void EveryHighResolutionGameCompilesWithRetro68()
    {
        var keep = Environment.GetEnvironmentVariable("CMS_MACHIRES_BUILD");
        if (string.IsNullOrEmpty(keep)) return;
        var only = Environment.GetEnvironmentVariable("CMS_MACHIRES_ONLY");
        var failures = new List<string>();
        var script = new System.Text.StringBuilder("set -u; ");
        var names = new List<string>();
        foreach (var template in HiResGames())
        {
            if (!string.IsNullOrEmpty(only) && !only.Split(',').Contains(template.Id)) continue;
            var name = new string(template.Id.Where(char.IsAsciiLetterOrDigit).ToArray());
            var folder = Path.Combine(keep, name);
            var source = Path.Combine(folder, "src");
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
            Directory.CreateDirectory(source);
            foreach (var (file, text) in template.Create(name, Profile("mac-lc-iii-68k")).SourceFiles)
                File.WriteAllText(Path.Combine(source, file), text);
            MacProjectSourceWriter.WriteStandaloneGameBuild(source, name);
            var (code, output) = RetroToolchain.Bash(
                "bash '" + RetroToolchain.ToWslPath(Path.Combine(RepositoryRoot(), "scripts", "wsl", "build-hello-mac.sh")) +
                "' '" + RetroToolchain.ToWslPath(source) + "' '" + RetroToolchain.ToWslPath(Path.Combine(folder, "build")) + "' " + name);
            File.WriteAllText(Path.Combine(folder, "build.log"), output);
            if (code != 0) failures.Add(name + ": " + output[Math.Max(0, output.Length - 1500)..]);
        }

        Assert.True(failures.Count == 0, string.Join("\n\n", failures));
    }
}
