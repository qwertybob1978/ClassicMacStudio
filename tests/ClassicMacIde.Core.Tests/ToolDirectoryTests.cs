using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests;

public sealed class ToolDirectoryTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "cms-tooldirs-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) { Directory.Delete(_root, recursive: true); }
    }

    private string Make(params string[] parts)
    {
        var path = Path.Combine([_root, .. parts]);
        Directory.CreateDirectory(path);
        return path;
    }

    private string MakeFile(params string[] parts)
    {
        var path = Path.Combine([_root, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "x");
        return path;
    }

    private static Func<string, string?> Env(Dictionary<string, string> values) => name => values.GetValueOrDefault(name);

    [Fact]
    public void SettingBeatsEnvironmentBeatsDefault()
    {
        var fromSetting = Make("a", "cc65"); MakeFile("a", "cc65", "bin", "cl65.exe");
        var fromEnvironment = Make("b", "cc65"); MakeFile("b", "cc65", "bin", "cl65.exe");
        var repo = Make("repo"); MakeFile("repo", ".local-tools", "cc65", "bin", "cl65.exe");
        var env = Env(new() { ["CC65_HOME"] = fromEnvironment });

        var all = new ToolDirectoryResolver(new Dictionary<string, string> { ["cc65"] = fromSetting }, env, repo).Resolve("cc65");
        Assert.Equal(ToolDirectorySource.Setting, all.Source);
        Assert.Equal(fromSetting, all.Path);
        Assert.True(all.IsValid);

        var envOnly = new ToolDirectoryResolver(null, env, repo).Resolve("cc65");
        Assert.Equal(ToolDirectorySource.Environment, envOnly.Source);
        Assert.Equal(fromEnvironment, envOnly.Path);

        var defaultOnly = new ToolDirectoryResolver(null, Env([]), repo).Resolve("cc65");
        Assert.Equal(ToolDirectorySource.Default, defaultOnly.Source);
        Assert.Equal(Path.Combine(repo, ".local-tools", "cc65"), defaultOnly.Path);
        Assert.True(defaultOnly.IsValid);
    }

    [Fact]
    public void NothingFoundAndInvalidSettingsAreReported()
    {
        var missing = new ToolDirectoryResolver(null, Env([]), Make("empty")).Resolve("cc65");
        Assert.Equal(ToolDirectorySource.None, missing.Source);
        Assert.Null(missing.Path);
        Assert.False(missing.IsValid);

        var wrong = Make("wrong");
        var invalid = new ToolDirectoryResolver(new Dictionary<string, string> { ["cc65"] = wrong }, Env([])).Resolve("cc65");
        Assert.Equal(ToolDirectorySource.Setting, invalid.Source);
        Assert.False(invalid.IsValid);

        var blank = new ToolDirectoryResolver(new Dictionary<string, string> { ["cc65"] = "  " }, Env([])).Resolve("cc65");
        Assert.NotEqual(ToolDirectorySource.Setting, blank.Source);
    }

    [Fact]
    public void ExecutableToolsMapTheirFolderToTheVariableTheLocatorsRead()
    {
        var dosbox = Make("dosbox"); var exe = MakeFile("dosbox", "dosbox-x.exe");
        var resolver = new ToolDirectoryResolver(new Dictionary<string, string> { ["dosbox-x"] = dosbox }, Env(new() { ["DOSBOX_X"] = @"C:\other\dosbox-x.exe" }));

        Assert.Equal(exe, resolver.Environment("DOSBOX_X"));
        Assert.Equal(Path.GetDirectoryName(exe), new ToolDirectoryResolver(null, Env(new() { ["DOSBOX_X"] = exe })).Resolve("dosbox-x").Path);
        Assert.Equal("untouched", new ToolDirectoryResolver(null, Env(new() { ["OTHER"] = "untouched" })).Environment("OTHER"));
        Assert.True(resolver.Resolve("dosbox-x").IsValid);
    }

    [Fact]
    public void ToolchainLocatorsUseTheSettingBeforeTheEnvironmentVariable()
    {
        var setting = Make("s", "cc65"); MakeFile("s", "cc65", "bin", "cl65.exe");
        var env = Make("e", "cc65"); MakeFile("e", "cc65", "bin", "cl65.exe");
        var resolver = new ToolDirectoryResolver(new Dictionary<string, string> { ["cc65"] = setting }, Env(new() { ["CC65_HOME"] = env }));

        Assert.Equal(setting, Cc65Toolchain.Locate(_root, resolver.Environment)!.Home);
        var fallback = new ToolDirectoryResolver(new Dictionary<string, string> { ["cc65"] = Path.Combine(_root, "nowhere") }, Env(new() { ["CC65_HOME"] = env }));
        Assert.Equal(env, Cc65Toolchain.Locate(_root, fallback.Environment)!.Home);
    }

    [Fact]
    public void EmulatorRunnersUseTheSetting()
    {
        var folder = Make("vice");
        var exe = MakeFile("vice", "x64sc.exe");
        var resolver = new ToolDirectoryResolver(new Dictionary<string, string> { ["vice"] = folder }, Env([]));

        Assert.Equal(exe, new Core.Platforms.Emulators.ViceRunner("c64").Locate(_root, resolver.Environment));
        var applewin = MakeFile("aw", "AppleWin.exe");
        var awResolver = new ToolDirectoryResolver(new Dictionary<string, string> { ["applewin"] = Path.GetDirectoryName(applewin)! }, Env([]));
        Assert.Equal(applewin, new Core.Platforms.Emulators.AppleWinRunner().Locate(_root, awResolver.Environment));
    }

    [Fact]
    public void WslEntriesAreTextAndDefaultToTheBuiltInValues()
    {
        var resolver = new ToolDirectoryResolver(null, Env([]));
        Assert.Equal("Ubuntu", resolver.Resolve("wsl-distro").Path);
        Assert.Equal("$HOME/retro68-build/toolchain", resolver.Resolve("retro68").Path);
        var custom = new ToolDirectoryResolver(new Dictionary<string, string> { ["wsl-distro"] = "Debian" }, Env(new() { ["WSL_DISTRO"] = "Other" }));
        Assert.Equal("Debian", custom.Resolve("wsl-distro").Path);
        Assert.Equal("Other", new ToolDirectoryResolver(null, Env(new() { ["WSL_DISTRO"] = "Other" })).Resolve("wsl-distro").Path);
    }

    [Fact]
    public void CatalogCoversEveryThirdPartyToolWithUniqueIds()
    {
        var ids = ToolDirectoryCatalog.All.Select(d => d.Id).ToArray();
        Assert.Equal(ids.Length, ids.Distinct().Count());
        foreach (var required in new[] { "retro68", "wsl-distro", "watcom", "dosbox-x", "pcem", "pcem-roms", "vice", "cc65", "applecommander", "applewin", "z88dk", "winuae", "amiga-files", "minivmac", "basilisk", "mac-roms" })
        {
            Assert.Contains(required, ids);
        }
    }

    [Fact]
    public void SettingsPersistInThePerUserFileAndNotInTheProject()
    {
        var store = new ClassicMacIdeSettingsStore(Path.Combine(_root, "user", "settings.json"));
        store.Save(new ClassicMacIdeSettings { ToolPaths = new Dictionary<string, string> { ["cc65"] = @"D:\tools\cc65" } });

        var loaded = store.Load();

        Assert.Equal(@"D:\tools\cc65", loaded.ToolPaths["cc65"]);
        Assert.Equal(@"D:\tools\cc65", new ToolDirectoryResolver(loaded.ToolPaths, Env([])).Resolve("cc65").Path);
    }

    [Fact]
    public void MacScriptEnvironmentCarriesTheConfiguredFolders()
    {
        var folder = Make("mini");
        ToolDirectories.Configure(new Dictionary<string, string> { ["minivmac"] = folder });
        try
        {
            Assert.Equal(folder, ToolDirectories.MacScriptEnvironment()["MINIVMAC_DIR"]);
        }
        finally
        {
            ToolDirectories.Configure(null);
        }
    }
}
