using System.Diagnostics;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests;

/// <summary>The Acorn Archimedes and Risc PC platforms.</summary>
public sealed class AcornTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("cms-acorn-");

    public void Dispose() => _root.Delete(recursive: true);

    private static MacTargetProfile Profile(string id) => TargetProfileCatalog.Find(id)!;

    public static IEnumerable<string> Templates(string platformId, string profileId)
    {
        var platform = RetroPlatformCatalog.CreateDefault().Get(platformId);
        var version = platform.Versions[0];
        var hardware = version.Hardware.First(item => item.Id == profileId);
        var designer = DesignerPlatforms.For(platformId);
        return platform.GetSoftwareTypes(hardware)
            .SelectMany(type => designer.GetTemplates(version, hardware, type)).Select(template => template.Id);
    }

    [Fact]
    public void TheCatalogOffersBothPlatformsWithTheirProfilesAndTemplates()
    {
        var catalog = RetroPlatformCatalog.CreateDefault();
        Assert.Equal(["arc-a3000", "arc-a440", "arc-a440-vga"], catalog.Get("archimedes").Versions[0].Hardware.Select(item => item.Id));
        Assert.Equal(["riscpc-610", "riscpc-sa", "a7000", "riscpc-hires"], catalog.Get("riscpc").Versions[0].Hardware.Select(item => item.Id));
        foreach (var (platform, profile) in new[] { ("archimedes", "arc-a3000"), ("riscpc", "riscpc-610") })
        {
            var templates = Templates(platform, profile).ToArray();
            foreach (var id in new[] { "hello-window", "text-screen", "spreadsheet", "word-processor", "portable-puzzle", "depot-shift", "depot-shift+gfx", "cellar-chase+gfx", "hcm+gfx" })
                Assert.Contains(id, templates);
            Assert.DoesNotContain("mars-conquest+gfx", templates);
        }
    }

    [Fact]
    public void TheHighResolutionRiscPcShipsNativeArtAndALargerSlot()
    {
        var offered = Templates("riscpc", AcornComputers.RiscPcHires).ToArray();
        Assert.Contains("depot-shift+gfx", offered);
        Assert.DoesNotContain("hcm+gfx", offered);
        Assert.DoesNotContain("depot-shift", offered);
        Assert.Contains("vector-arena+gfx", offered);
        Assert.All(offered, id => Assert.True(id.EndsWith("+gfx", StringComparison.Ordinal) || id.EndsWith("+win", StringComparison.Ordinal), id));

        var path = Path.Combine(_root.FullName, "Game.cmideproj");
        GameWorkspace.CreateProject(DesignerPlatforms.For("riscpc"), "depot-shift+gfx", Profile(AcornComputers.RiscPcHires), path);
        var source = Path.Combine(_root.FullName, "src");
        foreach (var name in new[] { "retro_gfx.h", "riscos_screen.c" })
            Assert.Contains("#define RETRO_HIRES 1", File.ReadAllText(Path.Combine(source, name)));
        Assert.Contains("retro_gfx_native_picture", File.ReadAllText(Path.Combine(source, "hires_art.h")));

        var plan = SourceBuildPlan.Create("riscpc", AcornComputers.RiscPcHires, "Game", _root.FullName, _root.FullName, _ => null);
        if (!plan.CanBuild) return; // no compiler on this machine
        Assert.EndsWith("game.adf", plan.RunPath);
    }

    [Theory]
    [InlineData("archimedes", "arc-a3000", "-mcpu=arm2 -mapcs-26", "26")]
    [InlineData("archimedes", "arc-a440", "-mcpu=arm3 -mapcs-26", "26")]
    [InlineData("riscpc", "riscpc-sa", "-mcpu=arm610 -mapcs-32", "32")]
    public void TheBuildUsesTheCallingStandardOfTheMachine(string platformId, string profileId, string flags, string mode)
    {
        var path = Path.Combine(_root.FullName, "Game.cmideproj");
        GameWorkspace.CreateProject(DesignerPlatforms.For(platformId), "depot-shift+gfx", Profile(profileId), path);

        var plan = SourceBuildPlan.Create(platformId, profileId, "Game", _root.FullName, _root.FullName, _ => null);

        if (!plan.CanBuild) return; // no WSL on this machine
        var script = plan.Steps.Single().Arguments[^1];
        Assert.Contains(flags, script);
        Assert.Contains("-DRETRO_GRAPHICS=1", script);
        Assert.Contains("DCD\t" + mode, plan.Files.Single().Content);
        Assert.EndsWith("game.adf", plan.RunPath);
        Assert.EndsWith(Path.Combine("!Game", "!RunImage,ff8"), plan.ProgramPath);
        Assert.Equal(platformId, plan.RunnerPlatformId);
    }

    [Fact]
    public void ThePackageIsAnApplicationFolderAndABootableAdfsDisc()
    {
        var image = Path.Combine(_root.FullName, "RunImage");
        File.WriteAllBytes(image, Enumerable.Range(0, 5000).Select(i => (byte)i).ToArray());
        var disc = Path.Combine(_root.FullName, "game.adf");

        AcornPackage.Write(image, _root.FullName, disc, "Depot Shift Game", desktop: false, new DateTime(2026, 1, 2));

        var folder = Path.Combine(_root.FullName, "!DepotShif");
        Assert.True(File.Exists(Path.Combine(folder, "!Run,feb")));
        Assert.True(File.Exists(Path.Combine(folder, "!RunImage,ff8")));
        var data = File.ReadAllBytes(disc);
        Assert.Equal(819_200, data.Length);
        var root = AdfsImage.Read(data);
        Assert.Equal(["!Boot", "!DepotShif"], root.Select(entry => entry.Name));
        var application = root[1];
        Assert.Equal(File.ReadAllBytes(image), application.Children!.Single(entry => entry.Name == "!RunImage").Data);
        Assert.Equal(0xFF8, application.Children!.Single(entry => entry.Name == "!RunImage").FileType);
        Assert.Contains("Obey ADFS::0.$.!DepotShif.!Run", System.Text.Encoding.ASCII.GetString(root[0].Data!));
        Assert.Equal(AdfsImage.MapCheck(data.AsSpan(0, 256)), data[255]);
        Assert.Equal(AdfsImage.MapCheck(data.AsSpan(256, 256)), data[511]);
    }

    [Theory]
    [InlineData("archimedes")]
    [InlineData("riscpc")]
    public void TheDiscImageIsTheExportAndPhysicalMediumOfTheBuild(string platformId)
    {
        var medium = ProjectDiskImage.ForPlatform(platformId)!;
        Assert.Equal("acorn.adfs.800", medium.FluxFormat);
        var disc = Path.Combine(_root.FullName, "game.adf");
        var bytes = AdfsImage.Create("Game", [new AdfsEntry("!Boot", [1, 2, 3], 0xFEB)]);
        File.WriteAllBytes(disc, bytes);

        var image = ProjectDiskImage.Create(platformId, disc);

        Assert.Equal(bytes, image.Data);
        Assert.Equal(".adf", image.Medium.Extension);
    }

    [Fact]
    public void TheEmulatorCmosMemoriesAreSetUpToBootAndKeepTheirCheckByte()
    {
        var cmos = string.Concat(Enumerable.Range(0, 240).Select(i => (i == 0x87 ? "08" : "00") + "\n"));
        var patched = Platforms.Emulators.ArcEmRunner.PatchCmos(cmos).Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => Convert.ToByte(line, 16)).ToArray();
        Assert.Equal(0x10, patched[0x10]);
        Assert.Equal(0x01, patched[0x87]);
        Assert.Equal((byte)(patched.Take(239).Sum(value => value) + 1), patched[239]);

        var rpc = Platforms.Emulators.RpcEmuRunner.BootFromHostFs(new byte[256]);
        Assert.Equal(153, rpc[0x45]);
        Assert.Equal(0x10, rpc[0x50]);
        Assert.Equal((byte)(153 + 0x10 + 1), rpc[239 - 0xB0]);
    }

    [Theory]
    [InlineData("archimedes", "arc-a3000")]
    [InlineData("riscpc", "riscpc-610")]
    public void GamesOpenInTheEditorsTheyNeedAndApplicationsInTheCodeEditor(string platformId, string profileId)
    {
        var capable = EditorLayouts.Capabilities(platformId, profileId);
        Assert.Equal(EditorLayouts.Capabilities("archimedes").Ids.Where(id => id != EditorIds.Designer),
            capable.Ids.Where(id => id != EditorIds.Designer));
        Assert.True(capable.Sprites && capable.Tiles && capable.Level && capable.Data && capable.Sound && capable.Mesh);
        Assert.Equal(profileId != "arc-a3000", capable.Designer);   // LVGL forms need more than the A3000's 1 MB
        Assert.False(capable.Palette || capable.Charset);

        foreach (var template in new[] { "hello-window", "text-screen", "spreadsheet", "word-processor" })
        {
            var folder = _root.CreateSubdirectory(template).FullName;
            GameWorkspace.CreateProject(DesignerPlatforms.For(platformId), template, Profile(profileId), Path.Combine(folder, "App.cmideproj"));
            Assert.Equal(ProjectKind.SourceApplication, EditorLayouts.KindOf(folder, "src", platformId));
        }

        var game = _root.CreateSubdirectory("game").FullName;
        GameWorkspace.CreateProject(DesignerPlatforms.For(platformId), "depot-shift+gfx", Profile(profileId), Path.Combine(game, "Game.cmideproj"));
        Assert.Equal(ProjectKind.Game, EditorLayouts.KindOf(game, "src", platformId));
        var layout = EditorLayouts.Resolve(platformId, ProjectKind.Game, GameProfile.Detect(game, "src"), new EditorPrefs([], []), profileId);
        Assert.True(layout.Sprites && layout.Level && layout.Sound && layout.Tests);
    }

    /// <summary>
    /// Builds every template with the real compiler when CMS_RISCOS_BUILD is set (to a folder that keeps the results);
    /// RISCOS_GCC names the compiler.
    /// </summary>
    [Theory]
    [InlineData("archimedes", "arc-a3000")]
    [InlineData("archimedes", "arc-a440-vga")]
    [InlineData("riscpc", "riscpc-610")]
    [InlineData("riscpc", "riscpc-hires")]
    public void EveryTemplateCompilesAndLinksWhenACompilerIsNamed(string platformId, string profileId)
    {
        var keep = Environment.GetEnvironmentVariable("CMS_RISCOS_BUILD");
        if (string.IsNullOrEmpty(keep)) return;
        var only = Environment.GetEnvironmentVariable("CMS_RISCOS_ONLY");
        var failures = new List<string>();
        foreach (var template in Templates(platformId, profileId))
        {
            // CMS_RISCOS_ONLY lists template ids; "*+win" stands for every id with that ending.
            if (!string.IsNullOrEmpty(only) && !only.Split(',').Any(o => o.StartsWith('*') ? template.EndsWith(o[1..], StringComparison.Ordinal) : o == template)) continue;
            var folder = Path.Combine(keep, platformId, template.Replace('+', '-'));
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
            Directory.CreateDirectory(folder);
            try
            {
                var name = new string(template.Where(char.IsAsciiLetterOrDigit).ToArray());
                GameWorkspace.CreateProject(DesignerPlatforms.For(platformId), template, Profile(profileId),
                    Path.Combine(folder, name + ".cmideproj"));
                var plan = SourceBuildPlan.Create(platformId, profileId, name, folder, RepositoryRoot());
                Assert.True(plan.CanBuild, string.Join("; ", plan.Missing));
                foreach (var file in plan.Files)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(file.Path)!);
                    File.WriteAllText(file.Path, file.Content);
                }

                foreach (var step in plan.Steps)
                {
                    var start = new ProcessStartInfo(step.FileName) { RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = step.WorkingDirectory };
                    foreach (var argument in step.Arguments) start.ArgumentList.Add(argument);
                    using var process = Process.Start(start)!;
                    var output = process.StandardOutput.ReadToEndAsync();
                    var errors = process.StandardError.ReadToEnd();
                    process.WaitForExit();
                    File.WriteAllText(Path.Combine(folder, "build.log"), output.Result + errors);
                    Assert.True(process.ExitCode == 0, errors.Length > 1500 ? errors[..1500] : errors);
                }

                foreach (var post in plan.PostSteps ?? []) post();
                Assert.True(File.Exists(plan.RunPath));
            }
            catch (Exception exception)
            {
                failures.Add(template + ": " + exception.Message);
            }
        }

        Assert.True(failures.Count == 0, string.Join("\n\n", failures));
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx"))) directory = directory.Parent;
        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }
}
