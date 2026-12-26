using System.Diagnostics;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Dos;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Source.Apps;

namespace ClassicMacIde.Core.Tests.Dos;

/// <summary>The 640 x 480, 16 colour editions of the DOS games (VGA mode 12h, native 16 x 16 art).</summary>
public sealed class DosHiResTests
{
    private const string Profile = "dos-80386-vga-hires";
    private static readonly DosRetroPlatform Platform = new();

    private static MacTargetProfile Target => Platform.TargetProfiles.Single(item => item.Id == Profile);

    private static string[] Offered()
    {
        var version = Platform.Versions.Single(item => item.Hardware.Any(hardware => hardware.Id == Profile));
        var hardware = version.Hardware.Single(item => item.Id == Profile);
        return Platform.GetSoftwareTypes(hardware).SelectMany(type => Platform.GetTemplates(version, hardware, type))
            .Select(template => template.Id).ToArray();
    }

    public static TheoryData<string> Games =>
        [.. Offered().Where(id => id.EndsWith("+gfx", StringComparison.Ordinal))];

    public static TheoryData<string> Programs =>
        [.. Offered().Where(id => id.EndsWith("+gfx", StringComparison.Ordinal)), SpreadsheetApp.TemplateId, WordProcessorTemplate.TextTemplateId];

    [Fact]
    public void TheProfileOffersTheGamesWithNativeArtAndTheApplications()
    {
        var offered = Offered();
        Assert.Contains("depot-shift+gfx", offered);
        Assert.Contains("sunset-circuit+gfx", offered);
        Assert.Contains(SpreadsheetApp.TemplateId, offered);
        Assert.Contains(WordProcessorTemplate.TextTemplateId, offered);
        Assert.DoesNotContain("mars-conquest+gfx", offered);
        Assert.DoesNotContain("hcm+gfx", offered);
        Assert.DoesNotContain("blank", offered);
    }

    [Theory]
    [MemberData(nameof(Games))]
    public void EveryGameShipsTheHighResolutionBackendAndItsArt(string id)
    {
        var files = Platform.CreateProject(id, "Demo", Target).SourceFiles;
        Assert.Contains("#define RETRO_HIRES 1", files["retro_gfx.h"]);
        Assert.Contains("mode 12h", files["retro_gfx_dos.c"]);
        Assert.DoesNotContain(files.Keys, name => name.EndsWith("_herc.cmsprites", StringComparison.Ordinal));
        if (id[..^4] is "vector-arena" or "crypt-delve" or "pong-duel") return;   // lines and text only
        Assert.Contains("retro_gfx_native_picture(", files["hires_art.h"]);
        Assert.Contains(files.Keys, name => name.EndsWith("_hires.cmsprites", StringComparison.Ordinal));
    }

    [Fact]
    public void TheStandardVgaEditionIsUnchanged()
    {
        var files = Platform.CreateProject("depot-shift+gfx", "Demo",
            Platform.TargetProfiles.Single(item => item.Id == "dos-80386-vga")).SourceFiles;
        Assert.DoesNotContain("hires_art.h", files.Keys);
        Assert.DoesNotContain("#define RETRO_HIRES", files["retro_gfx.h"]);
        Assert.DoesNotContain("mode 12h", files["retro_gfx_dos.c"]);
    }

    [Fact]
    public void EditingTheArtRewritesTheHeader()
    {
        var directory = Path.Combine(Path.GetTempPath(), "cms-doshires-" + Guid.NewGuid().ToString("N"));
        try
        {
            var project = ExampleGames.Create("dos-x86", "depot-shift+gfx", directory, Profile);
            var art = Assert.Single(Directory.GetFiles(directory, "depot_hires.cmsprites", SearchOption.AllDirectories));
            var header = Path.Combine(directory, "src", "hires_art.h");
            var before = File.ReadAllText(header);
            var set = Core.Assets.SpriteDataset.FromJson(File.ReadAllText(art));
            var frame = set.Sprites[0].Frames[0];
            frame.Set(0, 0, frame.Get(0, 0) == 2 ? 3 : 2);
            File.WriteAllText(art, set.ToJson());
            Platform.WriteGeneratedSources(Core.ClassicMacProjectSerializer.Load(project, Platform.CreateWidgetRegistry()), directory);
            Assert.NotEqual(before, File.ReadAllText(header));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Theory]
    [MemberData(nameof(Programs))]
    public async Task EveryProgramBuildsWithOpenWatcom(string id)
    {
        var watcom = Environment.GetEnvironmentVariable("WATCOM") is { Length: > 0 } set ? set : @"C:\WATCOM";
        if (!OperatingSystem.IsWindows() || !Directory.Exists(watcom)) return;
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root!.FullName, "ClassicMacIde.slnx"))) root = root.Parent;
        var work = Path.Combine(root.FullName, ".local-tools", "compile-tests", "hires-" + id.Replace('+', '-'));
        if (Directory.Exists(work)) Directory.Delete(work, true);
        ExampleGames.Create("dos-x86", id, work, Profile);
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe")
        {
            WorkingDirectory = work, RedirectStandardOutput = true, RedirectStandardError = true,
            UseShellExecute = false, CreateNoWindow = true,
        };
        foreach (var argument in new[] { "/d", "/c", Path.Combine(root.FullName, "platforms", "dos", "runtime", "build.bat"), work })
            start.ArgumentList.Add(argument);
        start.Environment["WATCOM"] = watcom;
        start.Environment["FREERTOSX86_DISPLAY"] = PcemInstall.DisplayBackendFor(Target);
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        await process.WaitForExitAsync(timeout.Token);
        Assert.True(process.ExitCode == 0 && File.Exists(Path.Combine(work, "build", "FRTOSGUI.EXE")), await output + await errors);
    }
}
